using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class ExFatSupportInfo
    {
        public PackageStatus Status { get; set; }
        public bool IsInstalled { get; set; }
        public bool IsBuiltInToOs { get; set; }
        public bool IsMuiSystem { get; set; }
        public string SystemLanguageCode { get; set; }
        public string SystemLcidHex { get; set; }
        public string ExFatDriverVersion { get; set; }
        public string ExpectedPackageFileName { get; set; }
        public string SummaryText { get; set; }
        public PackageManifestEntry MatchedManifestEntry { get; set; }
        public PackageValidationResult Validation { get; set; }
    }

    /// <summary>
    /// Manages exFAT filesystem driver support (KB955704) on Windows XP SP3 x86,
    /// including detection of built-in Vista SP2 support and Windows XP Multilingual User Interface (MUI) safeguards.
    /// </summary>
    public static class FileSystemManager
    {
        /// <summary>
        /// Evaluates the current operating system's exFAT support, language, MUI state, and local package availability.
        /// </summary>
        public static ExFatSupportInfo EvaluateExFatStatus()
        {
            var specs = BrowserInstaller.InspectSystem();
            string langCode = PackageInstaller.GetSystemThreeLetterLanguageCode();
            string lcidHex = GetSystemInstallLcidHex();
            bool isMui = DetectWindowsXpMui();

            var info = new ExFatSupportInfo
            {
                IsMuiSystem = isMui,
                SystemLanguageCode = langCode,
                SystemLcidHex = lcidHex
            };

            string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string exfatSysPath = Path.Combine(sysRoot, @"System32\drivers\exfat.sys");
            string uexfatDllPath = Path.Combine(sysRoot, @"System32\uexfat.dll");

            bool driverExists = File.Exists(exfatSysPath);
            if (driverExists)
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exfatSysPath);
                    info.ExFatDriverVersion = fvi.FileVersion;
                }
                catch { }
            }

            // Windows Vista SP1/SP2 and newer include native exFAT support out of the box
            if (specs.IsWindowsVista || specs.OsVersion.Major >= 6)
            {
                info.IsInstalled = driverExists;
                info.IsBuiltInToOs = true;
                info.Status = PackageStatus.AlreadyInstalled;
                info.ExpectedPackageFileName = "Yerleşik (Windows Vista SP2+)";
                info.SummaryText =
                    $"[KURULU] Bu işletim sisteminde ({specs.OsName}) yerel exFAT dosya sistemi desteği yerleşik olarak mevcuttur " +
                    $"(exfat.sys: {(info.ExFatDriverVersion ?? "Mevcut")}). Ek kurulum gerekmez.";
                return info;
            }

            // Only 32-bit Windows XP SP2/SP3 is supported by KB955704-v3-x86
            if (!specs.IsWindowsXP || specs.Is64Bit || specs.ServicePackMajor < 2)
            {
                info.Status = PackageStatus.UnsupportedOperatingSystem;
                info.ExpectedPackageFileName = $"WindowsXP-KB955704-v3-x86-{langCode}.exe";
                info.SummaryText =
                    $"[DESTEKLENMEYEN OS] KB955704 paketi yalnızca 32-bit Windows XP SP2/SP3 için tasarlanmıştır (Mevcut: {specs.OsName} {specs.ServicePack}).";
                return info;
            }

            // Determine language-specific package entry
            string expectedFile = $"WindowsXP-KB955704-v3-x86-{langCode}.exe";
            info.ExpectedPackageFileName = expectedFile;

            string catalogId = langCode.Equals("TRK", StringComparison.OrdinalIgnoreCase)
                ? "XP_EXFAT_KB955704_TRK"
                : "XP_EXFAT_KB955704_ENU";

            PackageManifestEntry entry = PackageCatalog.GetPackage(catalogId);
            if (entry == null || !entry.Language.Equals(langCode, StringComparison.OrdinalIgnoreCase))
            {
                // Construct dynamic manifest entry for other XP languages if not explicitly in XML
                entry = new PackageManifestEntry
                {
                    Id = "XP_EXFAT_KB955704_" + langCode,
                    Name = $"Windows XP exFAT File System Update (KB955704 - {langCode})",
                    Version = "KB955704-v3",
                    Description = "Windows XP SP3 exFAT dosya sistemi sürücüsü (exfat.sys / uexfat.dll) güncellemesi.",
                    SupportedOs = "WindowsXP",
                    MinServicePack = 3,
                    MaxServicePack = 3,
                    Architecture = "x86",
                    Language = langCode,
                    InstallerType = PackageInstallerType.Exe,
                    FileName = expectedFile,
                    RelativePath = @"updates\XP\" + expectedFile,
                    Arguments = "/passive /norestart",
                    ExpectedExitCodes = new[] { 0, 3010 },
                    RequiresReboot = true,
                    MinFileSizeBytes = 500000,
                    OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB955704",
                    Sha256 = string.Empty,
                    SignatureRequired = true,
                    LicenseInfo = "Microsoft Software Supplemental Update License"
                };
            }

            info.MatchedManifestEntry = entry;

            bool isAlreadyInstalled = driverExists && File.Exists(uexfatDllPath) && IsExFatServiceRegistered();
            info.IsInstalled = isAlreadyInstalled;

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isAlreadyInstalled);
            info.Validation = val;
            info.Status = val.Status;

            string muiNotice = isMui
                ? $" [MUI Aktif: Kurulum Dili 0x{lcidHex}, UI Dili {langCode} — SP3QFE/MUI korumalı kurulum uygulanacak]"
                : $" [Sistem Dili: {langCode}]";

            info.SummaryText =
                $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}{muiNotice}\r\n" +
                "Not: Bu güncelleme yalnızca exFAT dosya sistemi sürücüsünü (exfat.sys) ekler; donanımsal USB denetleyici sorunlarını tek başına çözmez.";

            return info;
        }

        /// <summary>
        /// Validates and installs Windows XP exFAT support (KB955704), handling MUI installations safely.
        /// Never formats any storage device.
        /// </summary>
        public static PackageStatus InstallExFatSupport(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Windows XP exFAT Desteği (KB955704)", logger))
                return PackageStatus.InstallationFailed;

            ExFatSupportInfo statusInfo = EvaluateExFatStatus();
            if (statusInfo.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] exFAT dosya sistemi desteği sistemde zaten mevcut (exfat.sys: {statusInfo.ExFatDriverVersion ?? "Yüklü"}).", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (statusInfo.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] exFAT kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(statusInfo.Status)}): {statusInfo.Validation?.Message ?? statusInfo.SummaryText}", LogLevel.Warning);
                return statusInfo.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirmInfo = new PackageConfirmationInfo
            {
                PackageName = statusInfo.MatchedManifestEntry.Name,
                Version = statusInfo.MatchedManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "x86 (32-bit)",
                ChangeSummary =
                    "Bu işlem Windows XP sistemine exFAT dosya sistemi sürücüsünü (exfat.sys ve uexfat.dll) ekleyecektir. " +
                    (statusInfo.IsMuiSystem
                        ? "Sistemde Çok Dilli Kullanıcı Arayüzü (MUI) algılandığından mevcut dosyalar yedeklenecek ve SP3QFE/MUI uyumlu yordam izlenecektir. "
                        : "Paket mimarisi, dijital imzası ve dil uyumluluğu doğrulandı. ") +
                    "Bağlı hiçbir USB bellek biçimlendirilmeyecektir.",
                RequiresRestart = true,
                BackupAvailable = true,
                IsReversible = false
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirmInfo))
            {
                logger("[İPTAL] Kullanıcı exFAT (KB955704) kurulumunu iptal etti.", LogLevel.Info);
                return statusInfo.Status;
            }

            // Back up existing exfat registry or files if any exist
            BackupExFatComponents(statusInfo, logger);

            PackageStatus execStatus = PackageInstaller.ExecuteValidatedPackage(
                statusInfo.MatchedManifestEntry,
                statusInfo.Validation,
                null,
                logger,
                progressCallback);

            // Stage/verify MUI fallback resources AFTER the main installer so they are not overwritten
            if (statusInfo.IsMuiSystem)
            {
                logger($"[MUI] Windows XP MUI ortamı doğrulandı (InstallLanguage: 0x{statusInfo.SystemLcidHex}, Base Lang: {statusInfo.SystemLanguageCode}). Kurulum sonrası MUI kaynakları kontrol ediliyor...", LogLevel.Info);
                StageMuiFilesIfPresent(statusInfo, logger);
            }

            // Post-install verification of exfat.sys
            string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string exfatSysPath = Path.Combine(sysRoot, @"System32\drivers\exfat.sys");
            if (File.Exists(exfatSysPath))
            {
                try
                {
                    string ver = FileVersionInfo.GetVersionInfo(exfatSysPath).FileVersion;
                    logger($"[DOĞRULANDI] '%SystemRoot%\\System32\\drivers\\exfat.sys' sürücüsü doğrulandı (Sürüm: {ver}).", LogLevel.Success);
                }
                catch
                {
                    logger("[DOĞRULANDI] '%SystemRoot%\\System32\\drivers\\exfat.sys' sürücü dosyası mevcut.", LogLevel.Success);
                }

                logger("[YENİDEN BAŞLATMA] exFAT dosya sistemi sürücüsünün etkinleşmesi için lütfen bilgisayarınızı yeniden başlatın.", LogLevel.Warning);
                return PackageStatus.RebootRequired;
            }

            if (execStatus == PackageStatus.InstallationSucceeded || execStatus == PackageStatus.RebootRequired)
            {
                logger("[UYARI] Paket kurulumu tamamlandı ancak 'exfat.sys' dosyası henüz doğrulanamadı. Yeniden başlatma sonrasında tekrar kontrol edin.", LogLevel.Warning);
                return PackageStatus.RebootRequired;
            }

            return PackageStatus.InstallationFailed;
        }

        private static bool IsExFatServiceRegistered()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\exfat", false))
                {
                    return key != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool DetectWindowsXpMui()
        {
            try
            {
                using (var muiKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Nls\MUILanguages", false))
                {
                    if (muiKey != null && muiKey.GetValueNames().Length > 0)
                        return true;
                }

                string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                string muiFallbackDir = Path.Combine(sysRoot, @"mui\FALLBACK");
                if (Directory.Exists(muiFallbackDir))
                {
                    string[] subDirs = Directory.GetDirectories(muiFallbackDir);
                    if (subDirs != null && subDirs.Length > 0)
                        return true;
                }
            }
            catch { }

            return false;
        }

        private static string GetSystemInstallLcidHex()
        {
            try
            {
                using (var langKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Nls\Language", false))
                {
                    if (langKey != null)
                    {
                        string installLang = langKey.GetValue("InstallLanguage") as string;
                        if (!string.IsNullOrEmpty(installLang))
                            return installLang.Trim().ToUpperInvariant();
                    }
                }
            }
            catch { }

            try
            {
                return CultureInfo.InstalledUICulture.LCID.ToString("X4");
            }
            catch
            {
                return "0409";
            }
        }

        private static void BackupExFatComponents(ExFatSupportInfo info, Action<string, LogLevel> logger)
        {
            try
            {
                string backupDir = Path.Combine(ProcessRunner.BackupsDirectory, $"kb955704_backup_{DateTime.Now:yyyyMMdd_HHmmss}");
                string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";

                string[] candidateFiles =
                {
                    Path.Combine(sysRoot, @"System32\drivers\exfat.sys"),
                    Path.Combine(sysRoot, @"System32\uexfat.dll"),
                    Path.Combine(sysRoot, $@"mui\FALLBACK\{info.SystemLcidHex}\shlwapi.dll.mui")
                };

                bool createdDir = false;
                foreach (string file in candidateFiles)
                {
                    if (File.Exists(file))
                    {
                        if (!createdDir)
                        {
                            Directory.CreateDirectory(backupDir);
                            createdDir = true;
                        }
                        string dest = Path.Combine(backupDir, Path.GetFileName(file));
                        File.Copy(file, dest, true);
                        logger($"[YEDEK] Dosya yedeklendi: '{file}' -> '{dest}'", LogLevel.Info);
                    }
                }

                ProcessRunner.BackupRegistryKey(@"HKLM\SYSTEM\CurrentControlSet\Services\exfat", "exfat_service", logger);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] exFAT ön yedekleme sırasında uyarı: {ex.Message}", LogLevel.Warning);
            }
        }

        /// <summary>
        /// Follows Microsoft KB955704 MUI guidance: extracts SP3QFE files to a temporary directory and backs up/copies
        /// matching language .mui resources into %SystemRoot%\mui\FALLBACK\<LCID> if present in the verified package.
        /// </summary>
        private static void StageMuiFilesIfPresent(ExFatSupportInfo info, Action<string, LogLevel> logger)
        {
            string tempExtractDir = Path.Combine(Path.GetTempPath(), "LegacyLeon_KB955704_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(tempExtractDir);
                logger($"[MUI] KB955704 paketi SP3QFE/MUI kontrolü için geçici dizine açılıyor: '{tempExtractDir}'...", LogLevel.Info);

                var psi = new ProcessStartInfo
                {
                    FileName = info.Validation.ResolvedFilePath,
                    Arguments = $"/x:\"{tempExtractDir}\" /q",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc != null)
                    {
                        proc.WaitForExit(30000);
                    }
                }

                string sp3qfeDir = Path.Combine(tempExtractDir, "SP3QFE");
                if (Directory.Exists(sp3qfeDir))
                {
                    string[] muiFiles = Directory.GetFiles(sp3qfeDir, "*.mui", SearchOption.AllDirectories);
                    if (muiFiles.Length > 0)
                    {
                        string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                        string targetMuiDir = Path.Combine(sysRoot, $@"mui\FALLBACK\{info.SystemLcidHex}");
                        Directory.CreateDirectory(targetMuiDir);

                        foreach (string muiSrc in muiFiles)
                        {
                            string destMui = Path.Combine(targetMuiDir, Path.GetFileName(muiSrc));
                            File.Copy(muiSrc, destMui, true);
                            logger($"[MUI] SP3QFE dil kaynağı kopyalandı: '{destMui}'", LogLevel.Info);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger($"[UYARI] MUI SP3QFE hazırlığı sırasında uyarı: {ex.Message}", LogLevel.Warning);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempExtractDir))
                        Directory.Delete(tempExtractDir, true);
                }
                catch { }
            }
        }
    }
}
