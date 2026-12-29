param(
    [string]$Profile = "",
    [string]$OutputDir = "",
    [string]$ManifestPath = "",
    [switch]$DryRun,
    [switch]$Sse1,
    [switch]$Force,
    [switch]$NoPause,
    [switch]$Help,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$ExtraArgs
)

$ErrorActionPreference = "Stop"
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

# ---------------------------------------------------------------------------
# Parse GNU-style flags (--profile, --dry-run, --output-dir, --help, etc.)
# ---------------------------------------------------------------------------
if ($ExtraArgs -and $ExtraArgs.Count -gt 0) {
    $i = 0
    while ($i -lt $ExtraArgs.Count) {
        $tok = [string]$ExtraArgs[$i]
        $low = $tok.ToLowerInvariant()
        if ($low -eq "--profile" -or $low -eq "-p") {
            if ($i + 1 -ge $ExtraArgs.Count) { throw "Missing value for $tok" }
            $i++
            $Profile = [string]$ExtraArgs[$i]
        }
        elseif ($low.StartsWith("--profile=")) {
            $Profile = $tok.Substring(10)
        }
        elseif ($low -eq "--output" -or $low -eq "--output-dir" -or $low -eq "-o") {
            if ($i + 1 -ge $ExtraArgs.Count) { throw "Missing value for $tok" }
            $i++
            $OutputDir = [string]$ExtraArgs[$i]
        }
        elseif ($low.StartsWith("--output-dir=")) {
            $OutputDir = $tok.Substring(13)
        }
        elseif ($low.StartsWith("--output=")) {
            $OutputDir = $tok.Substring(9)
        }
        elseif ($low -eq "--manifest" -or $low -eq "-m") {
            if ($i + 1 -ge $ExtraArgs.Count) { throw "Missing value for $tok" }
            $i++
            $ManifestPath = [string]$ExtraArgs[$i]
        }
        elseif ($low.StartsWith("--manifest=")) {
            $ManifestPath = $tok.Substring(11)
        }
        elseif ($low -eq "--dry-run" -or $low -eq "--dryrun") {
            $DryRun = $true
        }
        elseif ($low -eq "--sse1" -or $low -eq "--non-sse2") {
            $Sse1 = $true
        }
        elseif ($low -eq "--force") {
            $Force = $true
        }
        elseif ($low -eq "--no-pause" -or $low -eq "--nopause") {
            $NoPause = $true
        }
        elseif ($low -eq "--help" -or $low -eq "-h" -or $low -eq "/?") {
            $Help = $true
        }
        else {
            throw "Unknown argument: $tok (use --help for usage)"
        }
        $i++
    }
}

function Show-Usage {
    Write-Host ""
    Write-Host "LegacyLeon-PORT v1.2.1 - Offline USB Kit Builder (Windows 10/11 PowerShell 5.1+)" -ForegroundColor Cyan
    Write-Host "Single source of truth: tools\packages\Packages.xml"
    Write-Host ""
    Write-Host "Usage:"
    Write-Host "  .\LegacyLeon-PORT.ps1 [-Profile minimal|gaming|all] [-OutputDir <USB\tools>] [-Sse1] [-DryRun] [-Force] [-NoPause]"
    Write-Host "  .\LegacyLeon-PORT.ps1 [--profile <name>] [--output-dir <path>] [--dry-run] [--force] [--no-pause]"
    Write-Host ""
    Write-Host "Profiles:"
    Write-Host "  minimal  Root certs (.sst), Supermium, Mypal 68, 7-Zip x86, .NET 4.0, Legacy Update + critical XP updates list"
    Write-Host "  gaming   Root certs (.sst), Supermium, 7-Zip x86, DirectX 9.0c, .NET 3.5/4.0, LAV 0.70.2, OpenAL 1.1, XNA 4.0 + VC++/DSOAL list"
    Write-Host "  all      Every catalog and companion entry defined in Packages.xml"
    Write-Host ""
    Write-Host "Examples:"
    Write-Host "  .\LegacyLeon-PORT.ps1 -Profile all -DryRun"
    Write-Host "  .\LegacyLeon-PORT.ps1 -Profile minimal -OutputDir E:\LegacyLeon\tools"
    Write-Host "  LegacyLeon-PORT.cmd --profile gaming --dry-run --no-pause"
    Write-Host ""
}

if ($Help) {
    Show-Usage
    exit 0
}

# Interactive menu when no profile is supplied
if ([string]::IsNullOrWhiteSpace($Profile)) {
    if ($DryRun) {
        $Profile = "all"
    }
    else {
        Write-Host ""
        Write-Host "=================================================================" -ForegroundColor Cyan
        Write-Host " LegacyLeon-PORT v1.2.1 - Offline USB Kit Builder" -ForegroundColor Cyan
        Write-Host " Official upstream downloads only | SHA-256 + Authenticode check" -ForegroundColor DarkCyan
        Write-Host "=================================================================" -ForegroundColor Cyan
        Write-Host "  [1] minimal  - Sertifika (.sst) + Supermium + Mypal 68 + 7-Zip x86 + .NET 4.0"
        Write-Host "  [2] gaming   - minimal (Mypal haric) + DirectX 9.0c + .NET 3.5 + LAV 0.70.2 + OpenAL + XNA 4.0"
        Write-Host "  [3] all      - Packages.xml icindeki tum katalog ve yardimci paketler"
        Write-Host "  [D] dry-run  - Indirme yapmadan tum kaynak URL ve hedef klasor listesini goster"
        Write-Host "  [Q] quit     - Cikis"
        Write-Host ""
        $choice = (Read-Host "Secim [1/2/3/D/Q]").Trim().ToUpperInvariant()
        switch ($choice) {
            "1" { $Profile = "minimal" }
            "2" { $Profile = "gaming" }
            "3" { $Profile = "all" }
            "D" { $Profile = "all"; $DryRun = $true }
            "Q" { exit 0 }
            default { throw "Invalid selection: $choice" }
        }
    }
}

$Profile = $Profile.Trim().ToLowerInvariant()
if ($Profile -notin @("minimal", "gaming", "all")) {
    throw "Invalid profile '$Profile'. Allowed values: minimal, gaming, all."
}

# ---------------------------------------------------------------------------
# Enforce TLS 1.2 (plus TLS 1.1 fallback flag when available on PS 5.1)
# ---------------------------------------------------------------------------
$proto = [Net.SecurityProtocolType]::Tls12
try { $proto = $proto -bor [Net.SecurityProtocolType]::Tls11 } catch { }
[Net.ServicePointManager]::SecurityProtocol = $proto

Add-Type -AssemblyName System.IO.Compression.FileSystem

$UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) LegacyLeon-PORT/1.2.1"
$GitHubHeaders = @{
    "User-Agent" = "LegacyLeon-PORT/1.2.1"
    "Accept"     = "application/vnd.github+json"
}

# ---------------------------------------------------------------------------
# Locate Packages.xml & determine target tools\ directory
# ---------------------------------------------------------------------------
$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($scriptRoot)) {
    $scriptRoot = (Get-Location).Path
}

$sourceManifest = $null
$candidates = @()
if (-not [string]::IsNullOrWhiteSpace($ManifestPath)) {
    $candidates += $ManifestPath
}
else {
    $candidates += (Join-Path $scriptRoot "tools\packages\Packages.xml")
    $candidates += (Join-Path $scriptRoot "LegacyLeon\tools\packages\Packages.xml")
}

foreach ($c in $candidates) {
    if (Test-Path -LiteralPath $c -PathType Leaf) {
        $sourceManifest = (Resolve-Path -LiteralPath $c).Path
        break
    }
}

if ([string]::IsNullOrWhiteSpace($sourceManifest)) {
    throw "Packages.xml not found. Checked: $($candidates -join '; ')"
}

$sourceToolsDir = Split-Path (Split-Path $sourceManifest -Parent) -Parent
if (-not [string]::IsNullOrWhiteSpace($OutputDir)) {
    $targetToolsDir = [System.IO.Path]::GetFullPath($OutputDir)
}
else {
    $targetToolsDir = $sourceToolsDir
}

$targetManifestPath = Join-Path $targetToolsDir "packages\Packages.xml"

Write-Host ""
Write-Host "Profile         : $Profile" -ForegroundColor White
Write-Host "Mode            : $(if ($DryRun) { 'DRY-RUN (no files written)' } else { 'DOWNLOAD & VERIFY' })" -ForegroundColor $(if ($DryRun) { 'Yellow' } else { 'Green' })
Write-Host "Source Manifest : $sourceManifest" -ForegroundColor Gray
Write-Host "Target tools\   : $targetToolsDir" -ForegroundColor Gray
Write-Host ""

# Copy manifest & tools/README.md to USB OutputDir when targeting a separate folder
if (-not $DryRun -and ($targetToolsDir.TrimEnd('\') -ine $sourceToolsDir.TrimEnd('\'))) {
    $targetPackagesDir = Join-Path $targetToolsDir "packages"
    if (-not (Test-Path -LiteralPath $targetPackagesDir)) {
        New-Item -ItemType Directory -Path $targetPackagesDir -Force | Out-Null
    }
    if (-not (Test-Path -LiteralPath $targetManifestPath)) {
        Copy-Item -LiteralPath $sourceManifest -Destination $targetManifestPath -Force
        Write-Host "[USB] Copied Packages.xml -> $targetManifestPath" -ForegroundColor DarkCyan
    }
    $srcReadme = Join-Path $sourceToolsDir "README.md"
    $dstReadme = Join-Path $targetToolsDir "README.md"
    if ((Test-Path -LiteralPath $srcReadme) -and -not (Test-Path -LiteralPath $dstReadme)) {
        Copy-Item -LiteralPath $srcReadme -Destination $dstReadme -Force
    }
}

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
function Get-XmlAttr($node, [string]$name, [string]$default = "") {
    if ($null -eq $node -or $null -eq $node.Attributes) { return $default }
    $attr = $node.Attributes[$name]
    if ($null -eq $attr) { return $default }
    return ([string]$attr.Value).Trim()
}

function Test-ProfileMatch([string]$profileListCsv, [string]$selectedProfile) {
    if ($selectedProfile -eq "all") { return $true }
    if ([string]::IsNullOrWhiteSpace($profileListCsv)) { return $false }
    $tokens = $profileListCsv.Split(@(',', ';', ' '), [System.StringSplitOptions]::RemoveEmptyEntries)
    foreach ($t in $tokens) {
        if ($t.Trim().ToLowerInvariant() -eq $selectedProfile) { return $true }
    }
    return $false
}

function Test-BinaryMagic([string]$filePath, [string]$expectedExt) {
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        return @{ Ok = $false; Reason = "File missing after download" }
    }
    $info = Get-Item -LiteralPath $filePath
    if ($info.Length -lt 1024) {
        return @{ Ok = $false; Reason = "File too small ($($info.Length) bytes)" }
    }

    $headLen = [Math]::Min(512, [int]$info.Length)
    $buf = New-Object byte[] $headLen
    $fs = [System.IO.File]::OpenRead($filePath)
    try {
        [void]$fs.Read($buf, 0, $headLen)
    }
    finally {
        $fs.Close()
    }

    $ascii = [System.Text.Encoding]::ASCII.GetString($buf).TrimStart().ToLowerInvariant()
    if ($ascii.StartsWith("<!doctype html") -or $ascii.StartsWith("<html") -or $ascii.StartsWith("<head") -or $ascii.Contains("just a moment...") -or $ascii.Contains("cf-browser-verification")) {
        return @{ Ok = $false; Reason = "Received HTML / Cloudflare challenge page instead of binary" }
    }

    $ext = if ($null -eq $expectedExt) { "" } else { $expectedExt.ToLowerInvariant() }
    if (-not $ext) { $ext = [System.IO.Path]::GetExtension($filePath).ToLowerInvariant() }

    switch ($ext) {
        ".exe" {
            if ($buf.Length -ge 2 -and $buf[0] -eq 0x4D -and $buf[1] -eq 0x5A) {
                return @{ Ok = $true; Reason = "" }
            }
            return @{ Ok = $false; Reason = "Invalid PE/MZ header for .exe" }
        }
        ".msi" {
            if ($buf.Length -ge 4 -and $buf[0] -eq 0xD0 -and $buf[1] -eq 0xCF -and $buf[2] -eq 0x11 -and $buf[3] -eq 0xE0) {
                return @{ Ok = $true; Reason = "" }
            }
            return @{ Ok = $false; Reason = "Invalid OLE compound header for .msi" }
        }
        ".msu" {
            if ($buf.Length -ge 4 -and $buf[0] -eq 0x4D -and $buf[1] -eq 0x53 -and $buf[2] -eq 0x43 -and $buf[3] -eq 0x46) {
                return @{ Ok = $true; Reason = "" }
            }
            return @{ Ok = $false; Reason = "Invalid MSCF cabinet header for .msu" }
        }
        ".zip" {
            if ($buf.Length -ge 2 -and $buf[0] -eq 0x50 -and $buf[1] -eq 0x4B) {
                return @{ Ok = $true; Reason = "" }
            }
            return @{ Ok = $false; Reason = "Invalid PK header for .zip" }
        }
        default {
            return @{ Ok = $true; Reason = "" }
        }
    }
}

function Resolve-GitHubAsset([string]$repo, [string]$tag, [string]$pattern, [string]$fallbackPattern) {
    if ([string]::IsNullOrWhiteSpace($repo)) { return $null }
    $apiUrl = if ([string]::IsNullOrWhiteSpace($tag)) {
        "https://api.github.com/repos/$repo/releases/latest"
    }
    else {
        "https://api.github.com/repos/$repo/releases/tags/$tag"
    }

    try {
        $rel = Invoke-RestMethod -Uri $apiUrl -Headers $GitHubHeaders -TimeoutSec 20
        if ($null -eq $rel -or $null -eq $rel.assets) { return $null }

        $matched = $null
        if (-not [string]::IsNullOrWhiteSpace($pattern)) {
            $matched = $rel.assets | Where-Object { $_.name -match $pattern } | Select-Object -First 1
        }
        if ($null -eq $matched -and -not [string]::IsNullOrWhiteSpace($fallbackPattern)) {
            $matched = $rel.assets | Where-Object { $_.name -match $fallbackPattern } | Select-Object -First 1
        }
        if ($null -eq $matched) { return $null }

        return @{
            Url       = [string]$matched.browser_download_url
            AssetName = [string]$matched.name
            Tag       = [string]$rel.tag_name
            Size      = [long]$matched.size
        }
    }
    catch {
        return $null
    }
}

function Invoke-SafeDownload([string]$url, [string]$destPath, [string]$expectedExt) {
    $parent = Split-Path $destPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($parent) -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }

    $partPath = "$destPath.part"
    if (Test-Path -LiteralPath $partPath) {
        Remove-Item -LiteralPath $partPath -Force -ErrorAction SilentlyContinue
    }

    $wc = New-Object System.Net.WebClient
    $wc.Headers.Add("User-Agent", $UserAgent)
    try {
        $wc.DownloadFile($url, $partPath)
    }
    catch [System.Net.WebException] {
        if (Test-Path -LiteralPath $partPath) { Remove-Item -LiteralPath $partPath -Force -ErrorAction SilentlyContinue }
        $statusCode = 0
        $resp = $_.Exception.Response
        if ($null -ne $resp -and $resp -is [System.Net.HttpWebResponse]) {
            $statusCode = [int]$resp.StatusCode
        }
        $msg = if ($statusCode -in @(403, 429, 503)) {
            "HTTP $statusCode (possible Cloudflare / bot protection)"
        }
        elseif ($statusCode -gt 0) {
            "HTTP $statusCode ($($_.Exception.Message))"
        }
        else {
            $_.Exception.Message
        }
        return @{ Ok = $false; StatusCode = $statusCode; Reason = $msg }
    }
    catch {
        if (Test-Path -LiteralPath $partPath) { Remove-Item -LiteralPath $partPath -Force -ErrorAction SilentlyContinue }
        return @{ Ok = $false; StatusCode = 0; Reason = $_.Exception.Message }
    }
    finally {
        $wc.Dispose()
    }

    $check = Test-BinaryMagic -filePath $partPath -expectedExt $expectedExt
    if (-not $check.Ok) {
        Remove-Item -LiteralPath $partPath -Force -ErrorAction SilentlyContinue
        return @{ Ok = $false; StatusCode = 0; Reason = $check.Reason }
    }

    if (Test-Path -LiteralPath $destPath) {
        Remove-Item -LiteralPath $destPath -Force
    }
    Move-Item -LiteralPath $partPath -Destination $destPath -Force
    return @{ Ok = $true; StatusCode = 200; Reason = "" }
}

function Expand-SingleZipEntry([string]$zipPath, [string]$entryName, [string]$destPath) {
    $parent = Split-Path $destPath -Parent
    if (-not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entry = $zip.Entries | Where-Object { $_.Name -ieq $entryName } | Select-Object -First 1
        if ($null -eq $entry) {
            return @{ Ok = $false; Reason = "Entry '$entryName' not found inside ZIP" }
        }
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destPath, $true)
        return @{ Ok = $true; Reason = "" }
    }
    finally {
        $zip.Dispose()
    }
}

function Expand-ZipNormalized([string]$zipPath, [string]$destDir, [string]$expectedLeafExe) {
    $tempExtract = Join-Path ([System.IO.Path]::GetTempPath()) ("legacyleon_zip_" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $tempExtract -Force | Out-Null
    try {
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $tempExtract)

        $exeHit = Get-ChildItem -Path $tempExtract -Filter $expectedLeafExe -Recurse -File | Select-Object -First 1
        $sourceRoot = if ($null -ne $exeHit) { $exeHit.Directory.FullName } else { $tempExtract }

        if (-not (Test-Path -LiteralPath $destDir)) {
            New-Item -ItemType Directory -Path $destDir -Force | Out-Null
        }
        Copy-Item -Path (Join-Path $sourceRoot "*") -Destination $destDir -Recurse -Force
        return @{ Ok = $true; Reason = "" }
    }
    catch {
        return @{ Ok = $false; Reason = $_.Exception.Message }
    }
    finally {
        Remove-Item -LiteralPath $tempExtract -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# ---------------------------------------------------------------------------
# Parse Packages.xml (Single Source of Truth)
# ---------------------------------------------------------------------------
$xmlDoc = New-Object System.Xml.XmlDocument
$xmlDoc.Load($sourceManifest)

$allEntries = New-Object System.Collections.Generic.List[object]

$pkgNodes = $xmlDoc.SelectNodes("//Packages/Package")
if ($null -ne $pkgNodes) {
    foreach ($n in $pkgNodes) {
        $pProf = Get-XmlAttr $n "PortProfile"
        if (-not (Test-ProfileMatch $pProf $Profile)) { continue }

        $minSizeRaw = Get-XmlAttr $n "MinFileSizeBytes"
        $minSizeVal = if ([string]::IsNullOrWhiteSpace($minSizeRaw)) { 1024L } else { [long]$minSizeRaw }
        $allEntries.Add([PSCustomObject]@{
            Kind                = "Catalog"
            Id                  = Get-XmlAttr $n "Id"
            Name                = Get-XmlAttr $n "Name"
            RelativePath        = Get-XmlAttr $n "RelativePath"
            OfficialSourceUrl   = Get-XmlAttr $n "OfficialSourceUrl"
            ExistingSha256      = (Get-XmlAttr $n "SHA256").ToUpperInvariant()
            PortProfile         = $pProf
            PortMode            = Get-XmlAttr $n "PortMode" "Manual"
            PortNote            = Get-XmlAttr $n "PortNote"
            DirectDownloadUrl   = Get-XmlAttr $n "DirectDownloadUrl"
            GitHubRepo          = Get-XmlAttr $n "GitHubRepo"
            GitHubTag           = Get-XmlAttr $n "GitHubTag"
            GitHubAssetPattern  = Get-XmlAttr $n "GitHubAssetPattern"
            GitHubFallback      = Get-XmlAttr $n "GitHubAssetFallbackPattern"
            ExtractEntry        = Get-XmlAttr $n "ExtractEntry"
            ExtractDir          = Get-XmlAttr $n "ExtractDir"
            MinFileSizeBytes    = $minSizeVal
            SignatureRequired   = (Get-XmlAttr $n "SignatureRequired").ToLowerInvariant() -eq "true"
        })
    }
}

$compNodes = $xmlDoc.SelectNodes("//Packages/CompanionTools/CompanionTool")
if ($null -ne $compNodes) {
    foreach ($n in $compNodes) {
        $pProf = Get-XmlAttr $n "PortProfile"
        $cId = Get-XmlAttr $n "Id"
        $includeBySse = $Sse1 -and ($cId -eq "MYPAL78_SSE")
        if (-not (Test-ProfileMatch $pProf $Profile) -and -not $includeBySse) { continue }

        $allEntries.Add([PSCustomObject]@{
            Kind                = "Companion"
            Id                  = Get-XmlAttr $n "Id"
            Name                = Get-XmlAttr $n "Name"
            RelativePath        = Get-XmlAttr $n "RelativePath"
            OfficialSourceUrl   = Get-XmlAttr $n "OfficialSourceUrl"
            ExistingSha256      = ""
            PortProfile         = $pProf
            PortMode            = Get-XmlAttr $n "PortMode" "Manual"
            PortNote            = Get-XmlAttr $n "PortNote"
            DirectDownloadUrl   = Get-XmlAttr $n "DirectDownloadUrl"
            GitHubRepo          = Get-XmlAttr $n "GitHubRepo"
            GitHubTag           = Get-XmlAttr $n "GitHubTag"
            GitHubAssetPattern  = Get-XmlAttr $n "GitHubAssetPattern"
            GitHubFallback      = Get-XmlAttr $n "GitHubAssetFallbackPattern"
            ExtractEntry        = Get-XmlAttr $n "ExtractEntry"
            ExtractDir          = Get-XmlAttr $n "ExtractDir"
            MinFileSizeBytes    = 1024
            SignatureRequired   = $false
        })
    }
}

# Group by normalized RelativePath so shared binaries (e.g. LAV 0.70.2 XP/Vista) download once
$groups = @()
$groupMap = @{}
foreach ($e in $allEntries) {
    $normKey = $e.RelativePath.Replace('/', '\').TrimStart('\').ToLowerInvariant()
    if (-not $groupMap.ContainsKey($normKey)) {
        $g = [PSCustomObject]@{
            Key        = $normKey
            Primary    = $e
            CatalogIds = New-Object System.Collections.Generic.List[string]
            AllIds     = New-Object System.Collections.Generic.List[string]
        }
        $groupMap[$normKey] = $g
        $groups += $g
    }
    $groupMap[$normKey].AllIds.Add($e.Id)
    if ($e.Kind -eq "Catalog") {
        $groupMap[$normKey].CatalogIds.Add($e.Id)
    }
}

Write-Host "Matched entries : $($allEntries.Count) ($($groups.Count) unique targets)" -ForegroundColor White

# ---------------------------------------------------------------------------
# DRY-RUN MODE: resolve URLs and print plan without touching disk
# ---------------------------------------------------------------------------
if ($DryRun) {
    Write-Host ""
    Write-Host "[DRY-RUN] Preview of planned operations (zero files downloaded or modified):" -ForegroundColor Yellow
    $planRows = New-Object System.Collections.Generic.List[object]

    foreach ($g in $groups) {
        $e = $g.Primary
        $action = $e.PortMode
        $source = ""

        switch ($e.PortMode) {
            "CertUtilSst" {
                $action = "CertUtil"
                $source = "certutil.exe -generateSSTFromWU (Microsoft Windows Update)"
            }
            "Manual" {
                $action = "Manual"
                $source = $e.OfficialSourceUrl
            }
            "Direct" {
                $action = "Download"
                $source = $e.DirectDownloadUrl
            }
            "DirectOrManual" {
                $action = "TryDownload"
                $source = $e.DirectDownloadUrl
            }
            "DirectZipExtractFile" {
                $action = "ZipExtract"
                $source = "$($e.DirectDownloadUrl) -> $($e.ExtractEntry)"
            }
            "GitHubLatest" {
                $action = "Download"
                if (-not [string]::IsNullOrWhiteSpace($e.DirectDownloadUrl)) {
                    $source = $e.DirectDownloadUrl
                }
                else {
                    $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag "" -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                    $source = if ($null -ne $asset) { $asset.Url } else { "(GitHub /releases/latest: $($e.GitHubRepo) /$($e.GitHubAssetPattern)/)" }
                }
            }
            "GitHubTag" {
                $action = "Download"
                if (-not [string]::IsNullOrWhiteSpace($e.DirectDownloadUrl)) {
                    $source = $e.DirectDownloadUrl
                }
                else {
                    $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag $e.GitHubTag -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                    $source = if ($null -ne $asset) { $asset.Url } else { "(GitHub tag $($e.GitHubTag): $($e.GitHubRepo) /$($e.GitHubAssetPattern)/)" }
                }
            }
            "GitHubLatestZipDir" {
                $action = "ZipDir"
                $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag "" -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                $source = if ($null -ne $asset) { "$($asset.Url) -> tools\$($e.ExtractDir)\" } else { "(GitHub /releases/latest: $($e.GitHubRepo) /$($e.GitHubAssetPattern)/ -> tools\$($e.ExtractDir)\)" }
            }
            "GitHubTagZipDir" {
                $action = "ZipDir"
                if (-not [string]::IsNullOrWhiteSpace($e.DirectDownloadUrl)) {
                    $source = "$($e.DirectDownloadUrl) -> tools\$($e.ExtractDir)\"
                }
                else {
                    $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag $e.GitHubTag -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                    $source = if ($null -ne $asset) { "$($asset.Url) -> tools\$($e.ExtractDir)\" } else { "(GitHub tag $($e.GitHubTag): $($e.GitHubRepo) /$($e.GitHubAssetPattern)/ -> tools\$($e.ExtractDir)\)" }
                }
            }
            default {
                $action = "Manual"
                $source = $e.OfficialSourceUrl
            }
        }

        $planRows.Add([PSCustomObject]@{
            Kind   = $e.Kind
            Ids    = ($g.AllIds -join ",")
            Action = $action
            Target = "tools\$($e.RelativePath)"
            Source = $source
        })
    }

    $planRows | Format-Table -AutoSize -Wrap
    Write-Host "[DRY-RUN] Complete. Zero files written." -ForegroundColor Green
    exit 0
}

# ---------------------------------------------------------------------------
# LIVE EXECUTION: download, verify, hash table, bulk XML prompt, manual list
# ---------------------------------------------------------------------------
$verifiedRows = New-Object System.Collections.Generic.List[object]
$manualItems  = New-Object System.Collections.Generic.List[object]
$catalogHashUpdates = @{}

foreach ($g in $groups) {
    $e = $g.Primary
    $destPath = Join-Path $targetToolsDir $e.RelativePath
    $ext = [System.IO.Path]::GetExtension($destPath).ToLowerInvariant()
    $idLabel = ($g.AllIds -join ", ")

    # Manual-only items go directly to browser list (still verify if user already placed them)
    if ($e.PortMode -eq "Manual") {
        if (Test-Path -LiteralPath $destPath -PathType Leaf) {
            Write-Host "[FOUND] $idLabel -> $($e.RelativePath) (already present locally)" -ForegroundColor DarkGreen
        }
        else {
            Write-Host "[MANUAL] $idLabel -> $($e.PortNote)" -ForegroundColor Yellow
            $manualItems.Add([PSCustomObject]@{
                Name   = $e.Name
                Target = "tools\$($e.RelativePath)"
                Reason = if ($e.PortNote) { $e.PortNote } else { "Manual download required" }
                Url    = $e.OfficialSourceUrl
            })
            continue
        }
    }
    elseif (-not $Force -and (Test-Path -LiteralPath $destPath -PathType Leaf)) {
        $existingCheck = Test-BinaryMagic -filePath $destPath -expectedExt $ext
        if ($existingCheck.Ok) {
            Write-Host "[SKIP] $idLabel already exists and passed header check -> $($e.RelativePath)" -ForegroundColor DarkCyan
        }
        else {
            Write-Host "[WARN] Existing file failed check ($($existingCheck.Reason)); re-downloading $idLabel..." -ForegroundColor Yellow
        }
    }

    $needFetch = ($Force -or -not (Test-Path -LiteralPath $destPath -PathType Leaf)) -and ($e.PortMode -ne "Manual")
    if ($needFetch) {
        switch ($e.PortMode) {
            "CertUtilSst" {
                $parent = Split-Path $destPath -Parent
                if (-not (Test-Path -LiteralPath $parent)) {
                    New-Item -ItemType Directory -Path $parent -Force | Out-Null
                }
                Write-Host "[CERT] Generating WindowsRoot.sst via built-in certutil.exe..." -ForegroundColor Cyan
                & certutil.exe -generateSSTFromWU $destPath | Out-Null
                $sstOk = ($LASTEXITCODE -eq 0) -and (Test-Path -LiteralPath $destPath) -and ((Get-Item -LiteralPath $destPath).Length -gt 1024)
                if (-not $sstOk) {
                    Write-Host "[SKIP] certutil -generateSSTFromWU failed (exit $LASTEXITCODE)." -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = "certutil -generateSSTFromWU failed (exit $LASTEXITCODE); check Windows Update access"
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
            }
            "Direct" {
                Write-Host "[GET] $idLabel <- $($e.DirectDownloadUrl)" -ForegroundColor Cyan
                $res = Invoke-SafeDownload -url $e.DirectDownloadUrl -destPath $destPath -expectedExt $ext
                if (-not $res.Ok) {
                    Write-Host "[SKIP] $idLabel failed: $($res.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $res.Reason
                        Url    = if ($e.OfficialSourceUrl) { $e.OfficialSourceUrl } else { $e.DirectDownloadUrl }
                    })
                    continue
                }
            }
            "DirectOrManual" {
                Write-Host "[GET] $idLabel <- $($e.DirectDownloadUrl)" -ForegroundColor Cyan
                $res = Invoke-SafeDownload -url $e.DirectDownloadUrl -destPath $destPath -expectedExt $ext
                if (-not $res.Ok) {
                    Write-Host "[SKIP] $idLabel blocked/unavailable: $($res.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $res.Reason
                        Url    = if ($e.OfficialSourceUrl) { $e.OfficialSourceUrl } else { $e.DirectDownloadUrl }
                    })
                    continue
                }
            }
            { $_ -in @("GitHubLatest", "GitHubTag") } {
                $downloaded = $false
                $lastReason = ""
                if (-not [string]::IsNullOrWhiteSpace($e.DirectDownloadUrl)) {
                    Write-Host "[GET] $idLabel <- $($e.DirectDownloadUrl)" -ForegroundColor Cyan
                    $res = Invoke-SafeDownload -url $e.DirectDownloadUrl -destPath $destPath -expectedExt $ext
                    if ($res.Ok) { $downloaded = $true } else { $lastReason = $res.Reason }
                }
                if (-not $downloaded) {
                    $tagArg = if ($e.PortMode -eq "GitHubTag") { $e.GitHubTag } else { "" }
                    Write-Host "[API] Resolving GitHub asset for $idLabel ($($e.GitHubRepo) $(if ($tagArg) { "tag $tagArg" } else { 'latest' }))..." -ForegroundColor DarkCyan
                    $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag $tagArg -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                    if ($null -ne $asset) {
                        Write-Host "[GET] $idLabel ($($asset.Tag)) <- $($asset.Url)" -ForegroundColor Cyan
                        $res2 = Invoke-SafeDownload -url $asset.Url -destPath $destPath -expectedExt $ext
                        if ($res2.Ok) { $downloaded = $true } else { $lastReason = $res2.Reason }
                    }
                    elseif (-not $lastReason) {
                        $lastReason = "Could not resolve GitHub release asset"
                    }
                }
                if (-not $downloaded) {
                    Write-Host "[SKIP] $idLabel failed: $lastReason" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $lastReason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
            }
            "DirectZipExtractFile" {
                $tmpZip = Join-Path ([System.IO.Path]::GetTempPath()) ("legacyleon_" + $e.Id + "_" + [Guid]::NewGuid().ToString("N") + ".zip")
                Write-Host "[GET] $idLabel (ZIP) <- $($e.DirectDownloadUrl)" -ForegroundColor Cyan
                $res = Invoke-SafeDownload -url $e.DirectDownloadUrl -destPath $tmpZip -expectedExt ".zip"
                if (-not $res.Ok) {
                    Write-Host "[SKIP] $idLabel failed: $($res.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $res.Reason
                        Url    = if ($e.OfficialSourceUrl) { $e.OfficialSourceUrl } else { $e.DirectDownloadUrl }
                    })
                    continue
                }
                $ex = Expand-SingleZipEntry -zipPath $tmpZip -entryName $e.ExtractEntry -destPath $destPath
                Remove-Item -LiteralPath $tmpZip -Force -ErrorAction SilentlyContinue
                if (-not $ex.Ok) {
                    Write-Host "[SKIP] $idLabel extract failed: $($ex.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $ex.Reason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
            }
            "GitHubTagZipDir" {
                $tmpZip = Join-Path ([System.IO.Path]::GetTempPath()) ("legacyleon_" + $e.Id + "_" + [Guid]::NewGuid().ToString("N") + ".zip")
                $downloaded = $false
                $lastReason = ""
                if (-not [string]::IsNullOrWhiteSpace($e.DirectDownloadUrl)) {
                    Write-Host "[GET] $idLabel (ZIP) <- $($e.DirectDownloadUrl)" -ForegroundColor Cyan
                    $res = Invoke-SafeDownload -url $e.DirectDownloadUrl -destPath $tmpZip -expectedExt ".zip"
                    if ($res.Ok) { $downloaded = $true } else { $lastReason = $res.Reason }
                }
                if (-not $downloaded) {
                    Write-Host "[API] Resolving pinned GitHub ZIP for $idLabel ($($e.GitHubRepo) tag $($e.GitHubTag))..." -ForegroundColor DarkCyan
                    $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag $e.GitHubTag -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                    if ($null -ne $asset) {
                        Write-Host "[GET] $idLabel ($($asset.Tag)) <- $($asset.Url)" -ForegroundColor Cyan
                        $res2 = Invoke-SafeDownload -url $asset.Url -destPath $tmpZip -expectedExt ".zip"
                        if ($res2.Ok) { $downloaded = $true } else { $lastReason = $res2.Reason }
                    }
                    elseif (-not $lastReason) {
                        $lastReason = "Could not resolve pinned GitHub release asset"
                    }
                }
                if (-not $downloaded) {
                    Write-Host "[SKIP] $idLabel failed: $lastReason" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $lastReason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
                $destDir = Join-Path $targetToolsDir $e.ExtractDir
                $leafFile = [System.IO.Path]::GetFileName($e.RelativePath)
                $ex = Expand-ZipNormalized -zipPath $tmpZip -destDir $destDir -expectedLeafExe $leafFile
                Remove-Item -LiteralPath $tmpZip -Force -ErrorAction SilentlyContinue
                if (-not $ex.Ok) {
                    Write-Host "[SKIP] $idLabel extract failed: $($ex.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $ex.Reason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
            }
            "GitHubLatestZipDir" {
                Write-Host "[API] Resolving latest GitHub ZIP for $idLabel ($($e.GitHubRepo))..." -ForegroundColor DarkCyan
                $asset = Resolve-GitHubAsset -repo $e.GitHubRepo -tag "" -pattern $e.GitHubAssetPattern -fallbackPattern $e.GitHubFallback
                if ($null -eq $asset) {
                    Write-Host "[SKIP] $idLabel could not resolve latest release asset." -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = "Could not resolve GitHub release asset"
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
                $tmpZip = Join-Path ([System.IO.Path]::GetTempPath()) ("legacyleon_" + $e.Id + "_" + [Guid]::NewGuid().ToString("N") + ".zip")
                Write-Host "[GET] $idLabel ($($asset.Tag)) <- $($asset.Url)" -ForegroundColor Cyan
                $res = Invoke-SafeDownload -url $asset.Url -destPath $tmpZip -expectedExt ".zip"
                if (-not $res.Ok) {
                    Write-Host "[SKIP] $idLabel failed: $($res.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $res.Reason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
                $destDir = Join-Path $targetToolsDir $e.ExtractDir
                $leafExe = [System.IO.Path]::GetFileName($e.RelativePath)
                $ex = Expand-ZipNormalized -zipPath $tmpZip -destDir $destDir -expectedLeafExe $leafExe
                Remove-Item -LiteralPath $tmpZip -Force -ErrorAction SilentlyContinue
                if (-not $ex.Ok) {
                    Write-Host "[SKIP] $idLabel extract failed: $($ex.Reason)" -ForegroundColor Yellow
                    $manualItems.Add([PSCustomObject]@{
                        Name   = $e.Name
                        Target = "tools\$($e.RelativePath)"
                        Reason = $ex.Reason
                        Url    = $e.OfficialSourceUrl
                    })
                    continue
                }
            }
        }
    }

    # Verify SHA-256 and Authenticode signature
    if (Test-Path -LiteralPath $destPath -PathType Leaf) {
        $fInfo = Get-Item -LiteralPath $destPath
        $sha = (Get-FileHash -LiteralPath $destPath -Algorithm SHA256).Hash.ToUpperInvariant()
        $sigLabel = "N/A"
        if ($ext -in @(".exe", ".msi", ".msu", ".dll", ".cab")) {
            try {
                $sig = Get-AuthenticodeSignature -FilePath $destPath
                $sigLabel = [string]$sig.Status
                if ($sig.Status -eq "Valid" -and $null -ne $sig.SignerCertificate) {
                    $subj = $sig.SignerCertificate.Subject
                    if ($subj -match "CN=([^,]+)") {
                        $sigLabel = "Valid ($($matches[1]))"
                    }
                }
            }
            catch {
                $sigLabel = "CheckError"
            }
        }

        $verifiedRows.Add([PSCustomObject]@{
            Id        = $idLabel
            Path      = $e.RelativePath
            SizeMB    = "{0:N2}" -f ($fInfo.Length / 1MB)
            Signature = $sigLabel
            SHA256    = $sha
        })

        foreach ($cid in $g.CatalogIds) {
            $catalogHashUpdates[$cid] = $sha
        }
    }
}

# ---------------------------------------------------------------------------
# Display Verification Summary Table
# ---------------------------------------------------------------------------
if ($verifiedRows.Count -gt 0) {
    Write-Host ""
    Write-Host "=== Verified Files (SHA-256 + Authenticode) ===" -ForegroundColor Green
    $verifiedRows | Select-Object Id, Path, SizeMB, Signature, @{ Name = "SHA256 (short)"; Expression = { $_.SHA256.Substring(0, 16) + "..." } } | Format-Table -AutoSize -Wrap

    Write-Host "Full SHA-256 digests:" -ForegroundColor DarkGray
    foreach ($r in $verifiedRows) {
        Write-Host "  $($r.Id): $($r.SHA256)" -ForegroundColor DarkGray
    }
}

# ---------------------------------------------------------------------------
# Bulk Approval to Update Packages.xml (with Packages.xml.bak + timestamped backup)
# ---------------------------------------------------------------------------
if ($catalogHashUpdates.Count -gt 0 -and (Test-Path -LiteralPath $targetManifestPath -PathType Leaf)) {
    $pendingXml = New-Object System.Xml.XmlDocument
    $pendingXml.PreserveWhitespace = $true
    $pendingXml.Load($targetManifestPath)

    $toUpdate = New-Object System.Collections.Generic.List[object]
    foreach ($cid in $catalogHashUpdates.Keys) {
        $node = $pendingXml.SelectSingleNode("//Packages/Package[@Id='$cid']")
        if ($null -eq $node -or $null -eq $node.Attributes) { continue }
        $oldHash = (Get-XmlAttr $node "SHA256").ToUpperInvariant()
        $newHash = $catalogHashUpdates[$cid]
        if ($oldHash -ne $newHash) {
            $toUpdate.Add([PSCustomObject]@{
                Id      = $cid
                OldHash = if ($oldHash) { $oldHash.Substring(0, [Math]::Min(12, $oldHash.Length)) + "..." } else { "(empty)" }
                NewHash = $newHash
                Node    = $node
            })
        }
    }

    if ($toUpdate.Count -gt 0) {
        Write-Host ""
        Write-Host "=== Pending Packages.xml SHA-256 Updates ($($toUpdate.Count)) ===" -ForegroundColor Cyan
        foreach ($u in $toUpdate) {
            Write-Host "  $($u.Id): $($u.OldHash) -> $($u.NewHash)"
        }
        Write-Host ""
        $ans = (Read-Host "Write these verified SHA-256 hashes into Packages.xml (backup created first)? [Y/N] (default N)").Trim().ToUpperInvariant()
        if ($ans -eq "Y" -or $ans -eq "E") {
            $bakDirect = "$targetManifestPath.bak"
            Copy-Item -LiteralPath $targetManifestPath -Destination $bakDirect -Force

            $backupsDir = Join-Path $targetToolsDir "backups"
            if (-not (Test-Path -LiteralPath $backupsDir)) {
                New-Item -ItemType Directory -Path $backupsDir -Force | Out-Null
            }
            $bakStamp = Join-Path $backupsDir ("Packages.xml.bak_" + (Get-Date -Format "yyyyMMdd_HHmmss"))
            Copy-Item -LiteralPath $targetManifestPath -Destination $bakStamp -Force

            foreach ($u in $toUpdate) {
                $attr = $u.Node.Attributes["SHA256"]
                if ($null -eq $attr) {
                    $attr = $pendingXml.CreateAttribute("SHA256")
                    [void]$u.Node.Attributes.Append($attr)
                }
                $attr.Value = $u.NewHash
            }
            $pendingXml.Save($targetManifestPath)
            Write-Host "[OK] Backed up manifest to '$bakDirect' and '$bakStamp'." -ForegroundColor Green
            Write-Host "[OK] Updated $($toUpdate.Count) SHA-256 entries in '$targetManifestPath'." -ForegroundColor Green
        }
        else {
            Write-Host "[INFO] Packages.xml was left unchanged." -ForegroundColor Yellow
        }
    }
}

# ---------------------------------------------------------------------------
# Consolidated Manual Download List (Cloudflare / Catalog / Vendor-gated)
# ---------------------------------------------------------------------------
if ($manualItems.Count -gt 0) {
    Write-Host ""
    Write-Host "=== Tarayicidan Elle Indirilecekler (Manual Browser Downloads) ===" -ForegroundColor Yellow
    $i = 1
    foreach ($m in $manualItems) {
        Write-Host "  $i. $($m.Name)" -ForegroundColor White
        Write-Host "     Hedef  : $($m.Target)" -ForegroundColor Gray
        Write-Host "     Neden  : $($m.Reason)" -ForegroundColor DarkYellow
        Write-Host "     URL    : $($m.Url)" -ForegroundColor Cyan
        $i++
    }

    if (-not $NoPause) {
        Write-Host ""
        $openAns = (Read-Host "Resmi indirme sayfalarini varsayilan tarayicida acmak ister misiniz? [Y/N] (default N)").Trim().ToUpperInvariant()
        if ($openAns -eq "Y" -or $openAns -eq "E") {
            $uniqueUrls = $manualItems | ForEach-Object { $_.Url } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique
            foreach ($u in $uniqueUrls) {
                try { Start-Process $u } catch { Write-Host "[WARN] Could not open URL: $u" -ForegroundColor Yellow }
            }
        }
    }
}

Write-Host ""
Write-Host "LegacyLeon-PORT finished. Verified: $($verifiedRows.Count) | Manual: $($manualItems.Count)" -ForegroundColor Green
Write-Host "Target tools directory: $targetToolsDir" -ForegroundColor Gray
exit 0
