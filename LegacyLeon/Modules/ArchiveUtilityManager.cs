using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class SevenZipStatusInfo
    {
        public PackageStatus Status { get; set; }
        public bool IsInstalled { get; set; }
        public string InstalledVersion { get; set; }
        public string InstallDirectory { get; set; }
        public string ExpectedPackageFileName { get; set; }
        public string SummaryText { get; set; }
        public PackageManifestEntry ManifestEntry { get; set; }
        public PackageValidationResult Validation { get; set; }
    }

    /// <summary>
    /// Manages 7-Zip installation (x86/x64) and optional, consent-gated archive file associations (.7z, .zip, .rar)
    /// with full registry backups before any association changes.
    /// </summary>
    public static class ArchiveUtilityManager
    {
        public static SevenZipStatusInfo Evaluate7ZipStatus()
        {
            var specs = BrowserInstaller.InspectSystem();
            string packageId = specs.Is64Bit ? "SEVENZIP_X64" : "SEVENZIP_X86";
            PackageManifestEntry entry = PackageCatalog.GetPackage(packageId);

            string installDir;
            string installedVer;
            bool isInstalled = DetectInstalled7Zip(out installDir, out installedVer);

            var info = new SevenZipStatusInfo
            {
                IsInstalled = isInstalled,
                InstalledVersion = installedVer,
                InstallDirectory = installDir,
                ManifestEntry = entry,
                ExpectedPackageFileName = entry != null ? entry.FileName : (specs.Is64Bit ? "7z-x64.exe" : "7z-x86.exe")
            };

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isInstalled);
            info.Validation = val;
            info.Status = val.Status;

            if (isInstalled)
            {
                info.SummaryText =
                    $"[KURULU] 7-Zip sistemde yüklü (Sürüm: {installedVer ?? "Tespit Edildi"}, Konum: {installDir}).\r\n" +
                    "7z, XZ, GZIP, TAR, ZIP ve RAR arşivlerini açabilir. Lisans: GNU LGPL v2.1+ (unRAR kısıtlamalı).";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}\r\n" +
                    "Lisans: GNU LGPL v2.1+ (Igor Pavlov). Dosya ilişkilendirmeleri kullanıcı onayı olmadan değiştirilmez.";
            }

            return info;
        }

        public static bool DetectInstalled7Zip(out string installDir, out string version)
        {
            installDir = null;
            version = null;

            string[] regPaths =
            {
                @"SOFTWARE\7-Zip",
                @"SOFTWARE\Wow6432Node\7-Zip"
            };

            foreach (string rp in regPaths)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(rp, false))
                    {
                        if (key != null)
                        {
                            string path = (key.GetValue("Path64") as string) ?? (key.GetValue("Path") as string);
                            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                            {
                                installDir = path;
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            if (string.IsNullOrEmpty(installDir))
            {
                try
                {
                    using (var cuKey = Registry.CurrentUser.OpenSubKey(@"Software\7-Zip", false))
                    {
                        if (cuKey != null)
                        {
                            string path = (cuKey.GetValue("Path64") as string) ?? (cuKey.GetValue("Path") as string);
                            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                            {
                                installDir = path;
                            }
                        }
                    }
                }
                catch { }
            }

            if (string.IsNullOrEmpty(installDir))
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string candidate = Path.Combine(pf, "7-Zip");
                if (Directory.Exists(candidate))
                {
                    installDir = candidate;
                }
            }

            if (!string.IsNullOrEmpty(installDir))
            {
                string exePath = Path.Combine(installDir, "7zFM.exe");
                if (!File.Exists(exePath))
                    exePath = Path.Combine(installDir, "7z.exe");

                if (File.Exists(exePath))
                {
                    try
                    {
                        version = FileVersionInfo.GetVersionInfo(exePath).FileVersion;
                    }
                    catch { }
                    return true;
                }
            }

            return false;
        }

        public static PackageStatus Install7Zip(
            Control uiOwner,
            bool interactiveMode,
            bool associateExtensions,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("7-Zip Kurulumu", logger))
                return PackageStatus.InstallationFailed;

            SevenZipStatusInfo eval = Evaluate7ZipStatus();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] 7-Zip zaten yüklü ({eval.InstalledVersion} - {eval.InstallDirectory}).", LogLevel.Success);
                if (associateExtensions)
                {
                    ApplyOptional7ZipAssociations(uiOwner, eval.InstallDirectory, logger);
                }
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] 7-Zip kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            string modeDesc = interactiveMode ? "Etkileşimli (Normal Kurulum Penceresi)" : "Sessiz (/S)";
            string assocDesc = associateExtensions
                ? "Kurulum sonrasında mevcut ilişkilendirmeler yedeklenerek .7z, .zip ve .rar uzantıları 7-Zip File Manager ile ilişkilendirilecektir."
                : "Mevcut arşiv dosya ilişkilendirmeleri DEĞİŞTİRİLMEYECEKTİR.";

            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = eval.ManifestEntry.Architecture,
                ChangeSummary =
                    $"7-Zip arşiv yöneticisi '{modeDesc}' modunda kurulacaktır.\r\n{assocDesc}\r\n" +
                    $"Lisans: {eval.ManifestEntry.LicenseInfo}",
                RequiresRestart = false,
                BackupAvailable = associateExtensions,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı 7-Zip kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            string customArgs = interactiveMode ? string.Empty : "/S";
            PackageStatus result = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                customArgs,
                logger,
                progressCallback);

            string postDir;
            string postVer;
            if (DetectInstalled7Zip(out postDir, out postVer))
            {
                logger($"[DOĞRULANDI] 7-Zip başarıyla kuruldu (Sürüm: {postVer}, Konum: {postDir}).", LogLevel.Success);
                if (associateExtensions)
                {
                    ApplyOptional7ZipAssociations(uiOwner, postDir, logger);
                }
                return PackageStatus.InstallationSucceeded;
            }

            return result;
        }

        public static void ApplyOptional7ZipAssociations(
            Control uiOwner,
            string sevenZipDir,
            Action<string, LogLevel> logger)
        {
            if (string.IsNullOrEmpty(sevenZipDir)) return;
            string fmExe = Path.Combine(sevenZipDir, "7zFM.exe");
            if (!File.Exists(fmExe)) return;

            string[] exts = { ".7z", ".zip", ".rar" };
            foreach (string ext in exts)
            {
                string cleanExt = ext.TrimStart('.');
                ProcessRunner.BackupRegistryKey($@"HKCR\{ext}", $"assoc_{cleanExt}", logger);
                ProcessRunner.BackupRegistryKey($@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}", $"userassoc_{cleanExt}", logger);

                try
                {
                    using (var ucKey = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\UserChoice", false))
                    {
                        if (ucKey != null)
                        {
                            logger($"[BİLGİ] '{ext}' için kullanıcı tercihi (UserChoice) mevcut. Vista ve üzeri sistemlerde HKCR kaydı yerine Explorer 'Birlikte Aç' seçimi önceliklidir.", LogLevel.Warning);
                        }
                    }
                }
                catch { }

                try
                {
                    string progId = $"7-Zip.{cleanExt}";
                    using (var extKey = Registry.ClassesRoot.CreateSubKey(ext))
                    {
                        extKey?.SetValue(string.Empty, progId, RegistryValueKind.String);
                    }
                    using (var cmdKey = Registry.ClassesRoot.CreateSubKey($@"{progId}\shell\open\command"))
                    {
                        cmdKey?.SetValue(string.Empty, $"\"{fmExe}\" \"%1\"", RegistryValueKind.String);
                    }
                    logger($"[İLİŞKİLENDİRME] '{ext}' uzantısı yedeklenerek 7-Zip File Manager ({fmExe}) ile ilişkilendirildi.", LogLevel.Success);
                }
                catch (Exception ex)
                {
                    logger($"[UYARI] '{ext}' ilişkilendirmesi yapılamadı: {ex.Message}", LogLevel.Warning);
                }
            }
        }
    }
}
