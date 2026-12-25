using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace LegacyLeon.Modules
{
    public class UpdateEvaluationInfo
    {
        public PackageStatus Status { get; set; }
        public bool IsInstalled { get; set; }
        public string CurrentComponentVersion { get; set; }
        public string RequiredComponentVersion { get; set; }
        public string ExpectedPackageFileName { get; set; }
        public string SummaryText { get; set; }
        public PackageManifestEntry ManifestEntry { get; set; }
        public PackageValidationResult Validation { get; set; }
    }

    /// <summary>
    /// Manages critical Microsoft security and infrastructure updates for Windows XP SP3 and Vista SP2:
    /// - MS17-010 / KB4012598 (SMBv1 srv.sys patch with numeric GDR/LDR version comparison)
    /// - Windows Installer 4.5 / KB942288 (msi.dll upgrade for XP SP3 x86; built-in detection for Vista SP2)
    /// </summary>
    public static class SystemUpdateManager
    {
        #region MS17-010 / KB4012598 Security Update

        /// <summary>
        /// Evaluates MS17-010 (KB4012598) installation status by numerically inspecting %SystemRoot%\System32\drivers\srv.sys.
        /// Windows XP SP3 target: >= 5.1.2600.7208
        /// Windows Vista SP2 GDR target: >= 6.0.6002.19743
        /// Windows Vista SP2 LDR target: >= 6.0.6002.24067
        /// </summary>
        public static UpdateEvaluationInfo EvaluateMs17_010Status()
        {
            var specs = BrowserInstaller.InspectSystem();
            var info = new UpdateEvaluationInfo();

            string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string srvSysPath = Path.Combine(sysRoot, @"System32\drivers\srv.sys");

            FileVersionInfo srvFvi = null;
            if (File.Exists(srvSysPath))
            {
                try
                {
                    srvFvi = FileVersionInfo.GetVersionInfo(srvSysPath);
                    info.CurrentComponentVersion =
                        $"{srvFvi.FileMajorPart}.{srvFvi.FileMinorPart}.{srvFvi.FileBuildPart}.{srvFvi.FilePrivatePart}";
                }
                catch { }
            }

            string packageId = null;
            bool isSrvSysPatched = false;

            if (specs.IsWindowsXP && !specs.Is64Bit && specs.ServicePackMajor >= 3)
            {
                packageId = "XP_MS17_010_KB4012598_X86";
                info.RequiredComponentVersion = "5.1.2600.7208";
                if (srvFvi != null)
                {
                    isSrvSysPatched = CompareFileVersionParts(
                        srvFvi.FileMajorPart, srvFvi.FileMinorPart, srvFvi.FileBuildPart, srvFvi.FilePrivatePart,
                        5, 1, 2600, 7208) >= 0;
                }
            }
            else if (specs.IsWindowsVista && specs.ServicePackMajor >= 2)
            {
                packageId = specs.Is64Bit ? "VISTA_MS17_010_KB4012598_X64" : "VISTA_MS17_010_KB4012598_X86";
                info.RequiredComponentVersion = "6.0.6002.19743 (GDR) / 6.0.6002.24067 (LDR)";
                if (srvFvi != null)
                {
                    // Vista SP2 LDR servicing branch uses private part >= 20000
                    if (srvFvi.FileMajorPart == 6 && srvFvi.FileMinorPart == 0 && srvFvi.FileBuildPart == 6002)
                    {
                        if (srvFvi.FilePrivatePart >= 20000)
                        {
                            isSrvSysPatched = srvFvi.FilePrivatePart >= 24067;
                        }
                        else
                        {
                            isSrvSysPatched = srvFvi.FilePrivatePart >= 19743;
                        }
                    }
                    else if (srvFvi.FileMajorPart > 6 || (srvFvi.FileMajorPart == 6 && srvFvi.FileMinorPart > 0))
                    {
                        isSrvSysPatched = true;
                    }
                }
            }
            else
            {
                info.Status = PackageStatus.UnsupportedOperatingSystem;
                info.ExpectedPackageFileName = "Desteklenmeyen İşletim Sistemi / Servis Paketi";
                info.SummaryText =
                    $"[DESTEKLENMEYEN OS] MS17-010 (KB4012598) modülü yalnızca Windows XP SP3 x86 ve Windows Vista SP2 (x86/x64) hedeflerini destekler (Mevcut: {specs.OsName} {specs.ServicePack}).";
                return info;
            }

            PackageManifestEntry entry = PackageCatalog.GetPackage(packageId);
            info.ManifestEntry = entry;
            info.ExpectedPackageFileName = entry != null ? entry.FileName : packageId;
            info.IsInstalled = isSrvSysPatched;

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isSrvSysPatched);
            info.Validation = val;
            info.Status = val.Status;

            string srvVerDisplay = info.CurrentComponentVersion ?? "Bulunamadı";
            if (isSrvSysPatched)
            {
                info.SummaryText =
                    $"[KURULU] srv.sys sürümü ({srvVerDisplay}) MS17-010 / KB4012598 güvenlik güncellemesi seviyesindedir (Gereken: {info.RequiredComponentVersion}).\r\n" +
                    "UYARI: Bu yama yalnızca bilinen MS17-010 SMB güvenlik açığını giderir; destek süresi dolmuş işletim sistemlerini genel ağ tehditlerine karşı tamamen güvenli hale getirmez.";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} Mevcut srv.sys: {srvVerDisplay} (Hedef: {info.RequiredComponentVersion}). {val.Message}\r\n" +
                    "UYARI: Windows XP ve Vista resmi destek dışıdır; bu yama yalnızca MS17-010 zafiyetini kapatır, sistemi güvenilmeyen ağlara doğrudan açmayın.";
            }

            return info;
        }

        /// <summary>
        /// Installs the verified MS17-010 (KB4012598) update and verifies srv.sys version or pending reboot state afterward.
        /// </summary>
        public static PackageStatus InstallMs17_010(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("MS17-010 / KB4012598 Güvenlik Güncellemesi", logger))
                return PackageStatus.InstallationFailed;

            UpdateEvaluationInfo eval = EvaluateMs17_010Status();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] MS17-010 (KB4012598) zaten yüklü (srv.sys: {eval.CurrentComponentVersion}).", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] MS17-010 kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message ?? eval.SummaryText}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = specs.Is64Bit ? "x64 (64-bit)" : "x86 (32-bit)",
                ChangeSummary =
                    $"SMBv1 sunucu sürücüsünü (%SystemRoot%\\System32\\drivers\\srv.sys) {eval.RequiredComponentVersion} sürümüne güncelleyerek " +
                    "EternalBlue / WannaCry (MS17-010) güvenlik açığını kapatır.\r\n" +
                    "Önemli Not: Bu güncelleme tek bir bilinen zafiyeti onarır; Windows XP/Vista'yı genel olarak güvenli hale getirmez.",
                RequiresRestart = true,
                BackupAvailable = true,
                IsReversible = false
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı MS17-010 (KB4012598) kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            // Back up existing srv.sys before running installer
            try
            {
                string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                string srvSysPath = Path.Combine(sysRoot, @"System32\drivers\srv.sys");
                if (File.Exists(srvSysPath))
                {
                    Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                    string backupPath = Path.Combine(ProcessRunner.BackupsDirectory, $"srv.sys.bak_{DateTime.Now:yyyyMMdd_HHmmss}");
                    File.Copy(srvSysPath, backupPath, true);
                    logger($"[YEDEK] Mevcut srv.sys yedeklendi: '{backupPath}'", LogLevel.Info);
                }
            }
            catch (Exception ex)
            {
                logger($"[UYARI] srv.sys yedeği alınırken uyarı: {ex.Message}", LogLevel.Warning);
            }

            PackageStatus execStatus = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                null,
                logger,
                progressCallback);

            if (execStatus == PackageStatus.InstallationSucceeded || execStatus == PackageStatus.RebootRequired || execStatus == PackageStatus.AlreadyInstalled)
            {
                UpdateEvaluationInfo postEval = EvaluateMs17_010Status();
                if (postEval.IsInstalled)
                {
                    logger($"[DOĞRULANDI] srv.sys sürümü başarıyla güncellendi: {postEval.CurrentComponentVersion}.", LogLevel.Success);
                    logger("[YENİDEN BAŞLATMA] Çekirdek sürücüsünün bellekte yenilenmesi için bilgisayarınızı yeniden başlatmanız gerekir.", LogLevel.Warning);
                    return PackageStatus.RebootRequired;
                }
                else if (PackageInstaller.IsSystemRebootPending() || execStatus == PackageStatus.RebootRequired)
                {
                    logger($"[YENİDEN BAŞLATMA GEREKLİ] KB4012598 kurulumu tamamlandı; srv.sys dosya değişimi yeniden başlatma sonrasında tamamlanacaktır.", LogLevel.Warning);
                    return PackageStatus.RebootRequired;
                }
            }

            logger("[HATA] KB4012598 kurulumu sonrasında srv.sys güncellemesi doğrulanamadı.", LogLevel.Error);
            return PackageStatus.InstallationFailed;
        }

        #endregion

        #region Windows Installer 4.5 — KB942288

        /// <summary>
        /// Evaluates Windows Installer (msi.dll) version.
        /// Windows Vista SP2 already includes Windows Installer 4.5 (4.5.6002.x) natively.
        /// Windows XP SP3 x86 uses KB942288-v3 to upgrade from 3.1 to 4.5.6001.22159.
        /// </summary>
        public static UpdateEvaluationInfo EvaluateWindowsInstaller45Status()
        {
            var specs = BrowserInstaller.InspectSystem();
            var info = new UpdateEvaluationInfo
            {
                RequiredComponentVersion = "4.5.6001.22159+"
            };

            string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string msiDllPath = Path.Combine(sysRoot, @"System32\msi.dll");

            bool isMsi45OrNewer = false;
            if (File.Exists(msiDllPath))
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(msiDllPath);
                    info.CurrentComponentVersion =
                        $"{fvi.FileMajorPart}.{fvi.FileMinorPart}.{fvi.FileBuildPart}.{fvi.FilePrivatePart}";
                    isMsi45OrNewer = CompareFileVersionParts(
                        fvi.FileMajorPart, fvi.FileMinorPart, fvi.FileBuildPart, fvi.FilePrivatePart,
                        4, 5, 0, 0) >= 0;
                }
                catch { }
            }

            // Vista SP2 and later: detection only, no unnecessary reinstall
            if (specs.IsWindowsVista || specs.OsVersion.Major >= 6)
            {
                info.IsInstalled = true;
                info.Status = PackageStatus.AlreadyInstalled;
                info.ExpectedPackageFileName = "Yerleşik (Windows Vista SP2+)";
                info.SummaryText =
                    $"[KURULU] Windows Vista SP2 üzerinde Windows Installer 4.5+ yerleşik olarak mevcuttur (msi.dll: {info.CurrentComponentVersion ?? "4.5+"}). Gereksiz yeniden kurulum engellendi.";
                return info;
            }

            if (!specs.IsWindowsXP || specs.Is64Bit)
            {
                info.Status = PackageStatus.UnsupportedOperatingSystem;
                info.ExpectedPackageFileName = "WindowsXP-KB942288-v3-x86.exe";
                info.SummaryText =
                    $"[DESTEKLENMEYEN OS] KB942288-v3-x86 paketi yalnızca 32-bit Windows XP SP2/SP3 içindir (Mevcut: {specs.OsName}).";
                return info;
            }

            PackageManifestEntry entry = PackageCatalog.GetPackage("XP_MSI45_KB942288_X86");
            info.ManifestEntry = entry;
            info.ExpectedPackageFileName = entry != null ? entry.FileName : "WindowsXP-KB942288-v3-x86.exe";
            info.IsInstalled = isMsi45OrNewer;

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isMsi45OrNewer);
            info.Validation = val;
            info.Status = val.Status;

            info.SummaryText =
                $"{PackageCatalog.FormatStatusBadge(val.Status)} Mevcut msi.dll sürümü: {info.CurrentComponentVersion ?? "Bilinmiyor"} (Hedef: 4.5+). {val.Message}";

            return info;
        }

        /// <summary>
        /// Installs Windows Installer 4.5 (KB942288-v3) on 32-bit Windows XP SP2/SP3 after validation and confirmation.
        /// </summary>
        public static PackageStatus InstallWindowsInstaller45(
            Control uiOwner,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            UpdateEvaluationInfo eval = EvaluateWindowsInstaller45Status();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] Windows Installer 4.5 veya üzeri sistemde zaten yüklü (msi.dll: {eval.CurrentComponentVersion}). Kurulum atlandı.", LogLevel.Success);
                return PackageStatus.AlreadyInstalled;
            }

            if (!ProcessRunner.RequireAdministrator("Windows Installer 4.5 (KB942288)", logger))
                return PackageStatus.InstallationFailed;

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] Windows Installer 4.5 kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message ?? eval.SummaryText}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "x86 (32-bit)",
                ChangeSummary =
                    $"Windows Installer altyapısını (msi.dll / msiexec.exe) {eval.CurrentComponentVersion ?? "3.1"} sürümünden 4.5 sürümüne yükseltir. " +
                    "Kurulum sonrasında sistemin yeniden başlatılması gerekebilir.",
                RequiresRestart = true,
                BackupAvailable = false,
                IsReversible = false
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı Windows Installer 4.5 kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            PackageStatus execStatus = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                null,
                logger,
                progressCallback);

            if (execStatus == PackageStatus.InstallationSucceeded || execStatus == PackageStatus.RebootRequired)
            {
                logger("[YENİDEN BAŞLATMA] Windows Installer 4.5 (KB942288) kurulumunun tamamlanması için sistemi yeniden başlatmanız önerilir.", LogLevel.Warning);
                return PackageStatus.RebootRequired;
            }

            return PackageStatus.InstallationFailed;
        }

        #endregion

        /// <summary>
        /// Numerically compares two 4-part Windows file versions (Major.Minor.Build.Private).
        /// Never compares version strings lexicographically.
        /// </summary>
        public static int CompareFileVersionParts(
            int majorA, int minorA, int buildA, int privateA,
            int majorB, int minorB, int buildB, int privateB)
        {
            if (majorA != majorB) return majorA.CompareTo(majorB);
            if (minorA != minorB) return minorA.CompareTo(minorB);
            if (buildA != buildB) return buildA.CompareTo(buildB);
            return privateA.CompareTo(privateB);
        }
    }
}
