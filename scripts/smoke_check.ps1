param(
    [string]$ExePath = "",
    [string]$ManifestPath = "",
    [string]$PortScriptPath = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $ExePath = Join-Path $repoRoot "LegacyLeon\bin\Release\LegacyLeon.exe"
}
if ([string]::IsNullOrWhiteSpace($ManifestPath)) {
    $ManifestPath = Join-Path $repoRoot "LegacyLeon\tools\packages\Packages.xml"
}
if ([string]::IsNullOrWhiteSpace($PortScriptPath)) {
    $PortScriptPath = Join-Path $repoRoot "LegacyLeon-PORT.ps1"
}

foreach ($required in @($ExePath, $ManifestPath, $PortScriptPath)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Required file not found: $required"
    }
}

$exeFull = (Resolve-Path -LiteralPath $ExePath).Path
$manifestFull = (Resolve-Path -LiteralPath $ManifestPath).Path
$portFull = (Resolve-Path -LiteralPath $PortScriptPath).Path
$toolsDir = Join-Path $repoRoot "LegacyLeon\tools"

Write-Host "=== LegacyLeon CI Smoke Checks ==="
Write-Host "EXE      : $exeFull"
Write-Host "Manifest : $manifestFull"
Write-Host "PORT     : $portFull"
Write-Host ""

# ---------------------------------------------------------------------------
# 1. XML Manifest & PackageCatalog (18 packages, valid XML, non-empty unique IDs)
# ---------------------------------------------------------------------------
Write-Host "[CHECK 1/4] Packages.xml & PackageCatalog"
try {
    $xmlText = [System.IO.File]::ReadAllText($manifestFull, [System.Text.Encoding]::UTF8)
    $xml = New-Object System.Xml.XmlDocument
    $xml.LoadXml($xmlText)
}
catch {
    throw "Malformed XML in $manifestFull : $($_.Exception.Message)"
}

$root = $xml.SelectSingleNode("/Packages")
if ($null -eq $root) {
    throw "Missing <Packages> root node in $manifestFull"
}

$pkgNodes = $xml.SelectNodes("/Packages/Package")
$companionNodes = $xml.SelectNodes("/Packages/CompanionTools/CompanionTool")
if ($pkgNodes.Count -ne 18) {
    throw "Expected 18 <Package> nodes in Packages.xml, got $($pkgNodes.Count)"
}

$seenIds = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach ($node in @($pkgNodes) + @($companionNodes)) {
    $idAttr = $node.Attributes["Id"]
    $id = if ($null -ne $idAttr) { [string]$idAttr.Value } else { "" }
    $id = $id.Trim()
    if ([string]::IsNullOrEmpty($id)) {
        throw "Found empty Id attribute on <$($node.Name)> in $manifestFull"
    }
    if (-not $seenIds.Add($id)) {
        throw "Duplicate Id '$id' found in $manifestFull"
    }
}

$asm = [System.Reflection.Assembly]::LoadFrom($exeFull)
$catType = $asm.GetType("LegacyLeon.Modules.PackageCatalog", $true)
$catType.GetMethod("ReloadCatalog", [System.Reflection.BindingFlags]"Public,Static").Invoke($null, $null) | Out-Null
$catalogPackages = $catType.GetMethod("GetAllPackages", [System.Reflection.BindingFlags]"Public,Static").Invoke($null, $null)
if ($catalogPackages.Count -ne 18) {
    throw "Expected PackageCatalog.GetAllPackages() to return 18 packages, got $($catalogPackages.Count)"
}
foreach ($entry in $catalogPackages) {
    if ([string]::IsNullOrWhiteSpace([string]$entry.Id)) {
        throw "PackageCatalog returned an entry with an empty Id"
    }
}
Write-Host "[PASS] Check 1: Packages.xml valid (18 <Package>, $($companionNodes.Count) <CompanionTool>, all IDs unique & non-empty) and PackageCatalog.GetAllPackages() == 18"

# ---------------------------------------------------------------------------
# 2. Embedded Root Certificates (ISRG Root X1, DigiCert G2, Sectigo USERTrust RSA)
# ---------------------------------------------------------------------------
Write-Host "[CHECK 2/4] Embedded root certificates (CertManager)"
$certType = $asm.GetType("LegacyLeon.Modules.CertManager", $true)
$staticFlags = [System.Reflection.BindingFlags]::Static -bor [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Public

$expectedCerts = @(
    @{ Field = "ISRG_ROOT_X1_B64"; Thumbprint = "CABD2A79A1076A31F21D253635CB039D4329A5E8"; Label = "ISRG Root X1" },
    @{ Field = "DIGICERT_GLOBAL_ROOT_G2_B64"; Thumbprint = "DF3C24F9BFD666761B268073FE06D1CC8D4F82A4"; Label = "DigiCert Global Root G2" },
    @{ Field = "SECTIGO_USERTRUST_RSA_B64"; Thumbprint = "2B8F1B57330DBBA2D07A6C51F70EE90DDAB9AD8E"; Label = "Sectigo USERTrust RSA" }
)

foreach ($spec in $expectedCerts) {
    $field = $certType.GetField($spec.Field, $staticFlags)
    if ($null -eq $field) {
        throw "Embedded certificate field not found: $($spec.Field)"
    }
    $b64 = if ($field.IsLiteral) { [string]$field.GetRawConstantValue() } else { [string]$field.GetValue($null) }
    if ([string]::IsNullOrWhiteSpace($b64)) {
        throw "Embedded certificate field is empty: $($spec.Field)"
    }
    $raw = [Convert]::FromBase64String($b64)
    $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(,$raw)
    if ($cert.Thumbprint -ne $spec.Thumbprint) {
        throw "$($spec.Label) thumbprint mismatch: expected $($spec.Thumbprint), got $($cert.Thumbprint)"
    }
    if ([string]::IsNullOrWhiteSpace($cert.Issuer)) {
        throw "$($spec.Label) Issuer is empty"
    }
    Write-Host "  OK: $($spec.Label) -> $($cert.Thumbprint) | Issuer: $($cert.Issuer)"
}
Write-Host "[PASS] Check 2: All 3 embedded root certificates verified"

# ---------------------------------------------------------------------------
# 3. Report Redaction (SystemReportExporter.GenerateReport(true, true))
# ---------------------------------------------------------------------------
Write-Host "[CHECK 3/4] SystemReportExporter redaction"
$reportType = $asm.GetType("LegacyLeon.Modules.SystemReportExporter", $true)
$genMethod = $reportType.GetMethod("GenerateReport", [System.Reflection.BindingFlags]"Public,Static", $null, [Type[]]@([bool], [bool]), $null)
if ($null -eq $genMethod) {
    throw "SystemReportExporter.GenerateReport(bool, bool) not found"
}
$report = [string]$genMethod.Invoke($null, @($true, $true))
if ([string]::IsNullOrWhiteSpace($report)) {
    throw "Generated report is empty"
}
if (-not $report.Contains('- **Host:** `<REDACTED-HOST>`')) {
    throw "Sanitized report missing '<REDACTED-HOST>' marker"
}
if (-not $report.Contains('- **User:** `<REDACTED-USER>`')) {
    throw "Sanitized report missing '<REDACTED-USER>' marker"
}

$genericNames = @("user", "host", "system", "admin", "root", "local", "test", "guest", "none", "report")
$machineName = [string][Environment]::MachineName
$userName = [string][Environment]::UserName

if ($machineName.Length -gt 3 -and ($genericNames -notcontains $machineName.ToLowerInvariant())) {
    if ($report.IndexOf($machineName, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
        throw "Sanitized report leaked Environment.MachineName!"
    }
}
if ($userName.Length -gt 3 -and ($genericNames -notcontains $userName.ToLowerInvariant())) {
    if ($report.IndexOf($userName, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
        throw "Sanitized report leaked Environment.UserName!"
    }
}
Write-Host "[PASS] Check 3: Report redaction markers present and host/user names not leaked (length=$($report.Length))"

# ---------------------------------------------------------------------------
# 4. LegacyLeon-PORT.ps1 Dry-Run Profiles
# ---------------------------------------------------------------------------
Write-Host "[CHECK 4/4] LegacyLeon-PORT.ps1 dry-run profiles"
$beforeToolCount = (Get-ChildItem -LiteralPath $toolsDir -Recurse -File | Measure-Object).Count

$portRuns = @(
    @{ Name = "minimal"; Args = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $portFull, "-Profile", "minimal", "-DryRun", "-NoPause"); Expect = "" },
    @{ Name = "gaming";  Args = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $portFull, "-Profile", "gaming",  "-DryRun", "-NoPause"); Expect = "" },
    @{ Name = "all";     Args = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $portFull, "-Profile", "all",     "-DryRun", "-NoPause"); Expect = "" },
    @{ Name = "minimal+Sse1"; Args = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $portFull, "-Profile", "minimal", "-Sse1", "-DryRun", "-NoPause"); Expect = "MYPAL78_SSE" }
)

foreach ($run in $portRuns) {
    $runOut = & powershell.exe @($run.Args) 2>&1 | Out-String
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        Write-Host $runOut
        throw "LegacyLeon-PORT.ps1 dry-run '$($run.Name)' exited with code $code"
    }
    if (-not [string]::IsNullOrEmpty($run.Expect) -and -not $runOut.Contains($run.Expect)) {
        Write-Host $runOut
        throw "LegacyLeon-PORT.ps1 dry-run '$($run.Name)' did not contain expected entry '$($run.Expect)'"
    }
    Write-Host "  OK: profile='$($run.Name)' exit=0$(if ($run.Expect) { " contains=$($run.Expect)" })"
}

$afterToolCount = (Get-ChildItem -LiteralPath $toolsDir -Recurse -File | Measure-Object).Count
if ($beforeToolCount -ne $afterToolCount) {
    throw "Dry-run modified tools directory file count ($beforeToolCount -> $afterToolCount)"
}
Write-Host "[PASS] Check 4: All 4 PORT dry-run profiles succeeded without modifying tools/ ($beforeToolCount files)"

Write-Host ""
Write-Host "ALL SMOKE CHECKS PASSED."
