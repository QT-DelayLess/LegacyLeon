using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class MediaComponentStatusInfo
    {
        public PackageStatus Status { get; set; }
        public bool IsInstalled { get; set; }
        public string InstalledVersion { get; set; }
        public string ExpectedPackageFileName { get; set; }
        public string SummaryText { get; set; }
        public PackageManifestEntry ManifestEntry { get; set; }
        public PackageValidationResult Validation { get; set; }
    }

    /// <summary>
    /// Manages multimedia and game runtime components for Windows XP SP3 and Vista SP2:
    /// - LAV Filters (strictly enforcing 0.70.2 on Windows XP SP3; blocking 0.71.0+ on XP)
    /// - OpenAL 1.1 Windows Installer (oalinst.exe)
    /// - Microsoft XNA Framework Redistributable 4.0 Refresh (xnafx40_redist.msi)
    /// Never installs overlapping codec packs or modifies system-wide DirectShow filter merits automatically.
    /// </summary>
    public static class MediaRuntimeManager
    {
        #region LAV Filters (0.70.2 XP Policy)

        public static MediaComponentStatusInfo EvaluateLavFiltersStatus()
        {
            var specs = BrowserInstaller.InspectSystem();
            string pkgId = specs.IsWindowsXP ? "LAV_FILTERS_XP_0702" : "LAV_FILTERS_VISTA";
            PackageManifestEntry entry = PackageCatalog.GetPackage(pkgId);

            string installedVer;
            string uninstallerPath;
            bool isInstalled = DetectInstalledLavFilters(out installedVer, out uninstallerPath);

            var info = new MediaComponentStatusInfo
            {
                IsInstalled = isInstalled,
                InstalledVersion = installedVer,
                ManifestEntry = entry,
                ExpectedPackageFileName = entry != null ? entry.FileName : "LAVFilters-0.70.2-Installer.exe"
            };

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isInstalled);

            // Extra safety check on Windows XP: reject if file version of installer is >= 0.71.0
            if (specs.IsWindowsXP && val.Status == PackageStatus.ReadyToInstall && !string.IsNullOrEmpty(val.ResolvedFilePath))
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(val.ResolvedFilePath);
                    if (fvi.FileMajorPart > 0 || (fvi.FileMajorPart == 0 && fvi.FileMinorPart >= 71))
                    {
                        val.Status = PackageStatus.UnsupportedOperatingSystem;
                        val.Message =
                            $"LAV Filters {fvi.FileVersion} Windows XP desteğini kaldırmıştır (0.71.0+ XP'de çalışmaz). " +
                            "Windows XP SP3 için son desteklenen sürüm 0.70.2'dir.";
                    }
                }
                catch { }
            }

            info.Validation = val;
            info.Status = val.Status;

            if (isInstalled)
            {
                info.SummaryText =
                    $"[KURULU] LAV DirectShow Filters sistemde yüklü (Sürüm: {installedVer ?? "Tespit Edildi"}).\r\n" +
                    "MP4, MKV, H.264, AAC ve FLAC ortam akışları için DirectShow desteği sağlar. Sistem genelinde codec önceliklerine (merit) müdahale edilmez.";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}\r\n" +
                    "Not: Windows XP SP3 için son uyumlu sürüm 0.70.2'dir (0.71.0 ve sonrası XP üzerinde engellenir).";
            }

            return info;
        }

        public static bool DetectInstalledLavFilters(out string version, out string uninstallerPath)
        {
            version = null;
            uninstallerPath = null;

            string[] uninstallKeys =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\lavfilters_is1",
                @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\lavfilters_is1"
            };

            foreach (string uk in uninstallKeys)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(uk, false))
                    {
                        if (key != null)
                        {
                            version = key.GetValue("DisplayVersion") as string;
                            uninstallerPath = key.GetValue("UninstallString") as string;
                            string installLoc = key.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(installLoc) && Directory.Exists(installLoc))
                                return true;
                            if (!string.IsNullOrEmpty(version))
                                return true;
                        }
                    }
                }
                catch { }
            }

            // Fallback check for LAVSplitter.ax DirectShow CLSID {B98D13E7-55DB-4385-A33D-09FD1BA26338}
            try
            {
                using (var clsid = Registry.ClassesRoot.OpenSubKey(@"CLSID\{B98D13E7-55DB-4385-A33D-09FD1BA26338}\InprocServer32", false))
                {
                    if (clsid != null)
                    {
                        string axPath = clsid.GetValue(string.Empty) as string;
                        if (!string.IsNullOrEmpty(axPath) && File.Exists(axPath))
                        {
                            version = FileVersionInfo.GetVersionInfo(axPath).FileVersion;
                            return true;
                        }
                    }
                }
            }
            catch { }

            return false;
        }

        public static PackageStatus InstallLavFilters(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("LAV Filters Kurulumu", logger))
                return PackageStatus.InstallationFailed;

            MediaComponentStatusInfo eval = EvaluateLavFiltersStatus();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] LAV Filters zaten kurulu (Sürüm: {eval.InstalledVersion}).", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] LAV Filters kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = specs.Is64Bit ? "x86 + x64" : "x86",
                ChangeSummary =
                    "FFmpeg tabanlı LAV DirectShow Splitter, Audio ve Video kod çözücüleri kurulacaktır (MP4, MKV, H.264, AAC, FLAC).\r\n" +
                    "Sistemdeki mevcut DirectShow filtre öncelikleri (merit) zorla değiştirilmez.\r\n" +
                    $"Lisans: {eval.ManifestEntry.LicenseInfo}",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı LAV Filters kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            PackageStatus res = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                null,
                logger,
                progressCallback);

            string ver;
            string uninst;
            if (DetectInstalledLavFilters(out ver, out uninst))
            {
                logger($"[DOĞRULANDI] LAV Filters başarıyla kuruldu (Sürüm: {ver}).", LogLevel.Success);
                return PackageStatus.InstallationSucceeded;
            }

            return res;
        }

        public static bool UninstallLavFilters(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("LAV Filters Kaldırma", logger))
                return false;

            string ver;
            string uninst;
            if (!DetectInstalledLavFilters(out ver, out uninst) || string.IsNullOrEmpty(uninst))
            {
                logger("[UYARI] Sistemde kaldırılabilir bir LAV Filters kurulumu bulunamadı.", LogLevel.Warning);
                return false;
            }

            string cleanPath = uninst.Trim().Trim('"');
            if (!File.Exists(cleanPath))
            {
                logger($"[UYARI] LAV Filters kaldırma aracı bulunamadı: '{cleanPath}'.", LogLevel.Warning);
                return false;
            }

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "LAV Filters Kaldırma (Uninstall)",
                Version = ver ?? "Mevcut",
                TargetOs = "Windows DirectShow",
                Architecture = "Inno Setup Uninstaller",
                ChangeSummary = $"Sistemde kurulu olan LAV Filters ({ver}) kendi resmi kaldırıcısı ('{cleanPath}') aracılığıyla kaldırılacaktır.",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] LAV Filters kaldırma işlemi iptal edildi.", LogLevel.Info);
                return false;
            }

            return ProcessRunner.ExecuteSystemCommand(cleanPath, "/VERYSILENT /NORESTART", "LAV Filters Uninstall", logger);
        }

        #endregion

        #region OpenAL 1.1 (oalinst.exe)

        public static MediaComponentStatusInfo EvaluateOpenALStatus()
        {
            var specs = BrowserInstaller.InspectSystem();
            PackageManifestEntry entry = PackageCatalog.GetPackage("OPENAL_11");

            string installedVer;
            bool isInstalled = DetectInstalledOpenAL(out installedVer);

            var info = new MediaComponentStatusInfo
            {
                IsInstalled = isInstalled,
                InstalledVersion = installedVer,
                ManifestEntry = entry,
                ExpectedPackageFileName = entry != null ? entry.FileName : "oalinst.exe"
            };

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isInstalled);
            info.Validation = val;
            info.Status = val.Status;

            if (isInstalled)
            {
                info.SummaryText =
                    $"[KURULU] OpenAL 1.1 çalışma zamanı (OpenAL32.dll: {installedVer ?? "Mevcut"}) sistemde tespit edildi.";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}\r\n" +
                    "Resmi OpenAL 1.1 kurulum paketi (oalinst.exe) etkileşimli olarak çalıştırılır; sistem ses DLL'leri elle üzerine yazılmaz.";
            }

            return info;
        }

        public static bool DetectInstalledOpenAL(out string version)
        {
            version = null;
            try
            {
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string oalPath = Path.Combine(sysDir, "OpenAL32.dll");
                if (File.Exists(oalPath))
                {
                    version = FileVersionInfo.GetVersionInfo(oalPath).FileVersion;
                    return true;
                }

                string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                string wowPath = Path.Combine(sysRoot, @"SysWOW64\OpenAL32.dll");
                if (File.Exists(wowPath))
                {
                    version = FileVersionInfo.GetVersionInfo(wowPath).FileVersion;
                    return true;
                }
            }
            catch { }

            return false;
        }

        public static PackageStatus InstallOpenAL(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("OpenAL 1.1 Kurulumu", logger))
                return PackageStatus.InstallationFailed;

            MediaComponentStatusInfo eval = EvaluateOpenALStatus();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] OpenAL 1.1 zaten yüklü (OpenAL32.dll: {eval.InstalledVersion}).", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] OpenAL 1.1 kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "x86 / x64",
                ChangeSummary =
                    "Resmi OpenAL 1.1 Windows Installer (oalinst.exe) çalıştırılarak OpenAL32.dll ve wrap_oal.dll çalışma zamanı kurulacaktır.\r\n" +
                    $"Lisans: {eval.ManifestEntry.LicenseInfo}",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı OpenAL 1.1 kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            // Launch official installer without undocumented silent flags
            PackageStatus res = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                string.Empty,
                logger,
                progressCallback);

            string postVer;
            if (DetectInstalledOpenAL(out postVer))
            {
                logger($"[DOĞRULANDI] OpenAL32.dll çalışma zamanı doğrulandı (Sürüm: {postVer}).", LogLevel.Success);
                return PackageStatus.InstallationSucceeded;
            }

            logger("[UYARI] OpenAL yükleyicisi kapandı ancak OpenAL32.dll sistem dizininde tespit edilemedi.", LogLevel.Warning);
            return res == PackageStatus.InstallationSucceeded ? PackageStatus.InstallationFailed : res;
        }

        #endregion

        #region Microsoft XNA Framework 4.0 (xnafx40_redist.msi)

        public static MediaComponentStatusInfo EvaluateXnaFramework40Status()
        {
            var specs = BrowserInstaller.InspectSystem();
            PackageManifestEntry entry = PackageCatalog.GetPackage("XNA_FRAMEWORK_40");

            bool isInstalled = DetectInstalledXnaFramework40();

            var info = new MediaComponentStatusInfo
            {
                IsInstalled = isInstalled,
                InstalledVersion = isInstalled ? "4.0" : null,
                ManifestEntry = entry,
                ExpectedPackageFileName = entry != null ? entry.FileName : "xnafx40_redist.msi"
            };

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isInstalled);
            info.Validation = val;
            info.Status = val.Status;

            if (isInstalled)
            {
                info.SummaryText = "[KURULU] Microsoft XNA Framework Redistributable 4.0 sistemde yüklü.";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}\r\n" +
                    "XNA 4.0 tabanlı bağımsız oyunların (Terraria, Bastion, Stardew Valley klasik sürümleri vb.) çalışması için gereklidir.";
            }

            return info;
        }

        public static bool DetectInstalledXnaFramework40()
        {
            string[] keys =
            {
                @"SOFTWARE\Microsoft\XNA\Framework\v4.0",
                @"SOFTWARE\Wow6432Node\Microsoft\XNA\Framework\v4.0"
            };

            foreach (string k in keys)
            {
                try
                {
                    using (var reg = Registry.LocalMachine.OpenSubKey(k, false))
                    {
                        if (reg != null)
                        {
                            object inst = reg.GetValue("Installed");
                            if (inst is int && (int)inst == 1)
                                return true;
                        }
                    }
                }
                catch { }
            }

            return false;
        }

        public static PackageStatus InstallXnaFramework40(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Microsoft XNA Framework 4.0 Kurulumu", logger))
                return PackageStatus.InstallationFailed;

            MediaComponentStatusInfo eval = EvaluateXnaFramework40Status();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger("[BİLGİ] Microsoft XNA Framework 4.0 sistemde zaten kurulu. Çift kurulum engellendi.", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] XNA Framework 4.0 kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "x86 MSI (32-bit/64-bit Uyumlu)",
                ChangeSummary =
                    "Windows Installer (msiexec.exe) üzerinden resmi 'xnafx40_redist.msi' paketi sessizce (/qn /norestart) kurulacaktır.\r\n" +
                    $"Lisans: {eval.ManifestEntry.LicenseInfo}",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı XNA Framework 4.0 kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            PackageStatus res = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                null,
                logger,
                progressCallback);

            if (DetectInstalledXnaFramework40())
            {
                logger("[DOĞRULANDI] Microsoft XNA Framework 4.0 kayıt defteri doğrulaması başarılı.", LogLevel.Success);
                return res == PackageStatus.RebootRequired ? PackageStatus.RebootRequired : PackageStatus.InstallationSucceeded;
            }

            return res;
        }

        #endregion
    }
}
