using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class IrfanViewStatusInfo
    {
        public PackageStatus Status { get; set; }
        public bool IsInstalled { get; set; }
        public string InstalledVersion { get; set; }
        public string ExecutablePath { get; set; }
        public string ExpectedPackageFileName { get; set; }
        public string SummaryText { get; set; }
        public PackageManifestEntry ManifestEntry { get; set; }
        public PackageValidationResult Validation { get; set; }
    }

    /// <summary>
    /// Manages IrfanView lightweight image viewer detection, user-supplied package installation,
    /// and optional, reversible JPEG/PNG/BMP file associations.
    /// Respects IrfanView's non-commercial freeware license by never bundling proprietary binaries.
    /// </summary>
    public static class ImageViewerManager
    {
        private static readonly string[] SupportedImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };

        private static string AssociationBackupXmlPath =>
            Path.Combine(ProcessRunner.BackupsDirectory, "irfanview_image_associations_backup.xml");

        public static IrfanViewStatusInfo EvaluateIrfanViewStatus()
        {
            var specs = BrowserInstaller.InspectSystem();
            string pkgId = specs.Is64Bit ? "IRFANVIEW_X64" : "IRFANVIEW_X86";
            PackageManifestEntry entry = PackageCatalog.GetPackage(pkgId);

            string exePath;
            string ver;
            bool isInstalled = DetectInstalledIrfanView(out exePath, out ver);

            var info = new IrfanViewStatusInfo
            {
                IsInstalled = isInstalled,
                InstalledVersion = ver,
                ExecutablePath = exePath,
                ManifestEntry = entry,
                ExpectedPackageFileName = entry != null ? entry.FileName : (specs.Is64Bit ? "iview476_x64_setup.exe" : "iview476_setup.exe")
            };

            PackageValidationResult val = PackageInstaller.ValidatePackage(entry, specs, () => isInstalled);
            info.Validation = val;
            info.Status = val.Status;

            if (isInstalled)
            {
                info.SummaryText =
                    $"[KURULU] IrfanView sistemde yüklü (Sürüm: {ver ?? "Mevcut"}, Konum: {exePath}).\r\n" +
                    "Lisans: Kişisel/Ticari olmayan kullanım için ücretsiz (Freeware — Irfan Skiljan).";
            }
            else
            {
                info.SummaryText =
                    $"{PackageCatalog.FormatStatusBadge(val.Status)} {val.Message}\r\n" +
                    "Lisans Notu: IrfanView ticari olmayan kullanım için ücretsizdir; kurulum dosyası depoda dağıtılmaz, kullanıcı tarafından sağlanır.";
            }

            return info;
        }

        public static bool DetectInstalledIrfanView(out string exePath, out string version)
        {
            exePath = null;
            version = null;

            string[] regKeys =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\IrfanView",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\IrfanView64",
                @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\IrfanView"
            };

            foreach (string rk in regKeys)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(rk, false))
                    {
                        if (key != null)
                        {
                            string loc = key.GetValue("InstallLocation") as string;
                            version = key.GetValue("DisplayVersion") as string;
                            if (!string.IsNullOrEmpty(loc) && Directory.Exists(loc))
                            {
                                string cand64 = Path.Combine(loc, "i_view64.exe");
                                string cand32 = Path.Combine(loc, "i_view32.exe");
                                if (File.Exists(cand64)) { exePath = cand64; break; }
                                if (File.Exists(cand32)) { exePath = cand32; break; }
                            }
                        }
                    }
                }
                catch { }
            }

            if (string.IsNullOrEmpty(exePath))
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string pfX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
                string[] folders = !string.IsNullOrEmpty(pfX86)
                    ? new[] { Path.Combine(pf, "IrfanView"), Path.Combine(pfX86, "IrfanView") }
                    : new[] { Path.Combine(pf, "IrfanView") };
                foreach (string f in folders)
                {
                    if (Directory.Exists(f))
                    {
                        string cand64 = Path.Combine(f, "i_view64.exe");
                        string cand32 = Path.Combine(f, "i_view32.exe");
                        if (File.Exists(cand64)) { exePath = cand64; break; }
                        if (File.Exists(cand32)) { exePath = cand32; break; }
                    }
                }
            }

            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                if (string.IsNullOrEmpty(version))
                {
                    try
                    {
                        version = FileVersionInfo.GetVersionInfo(exePath).FileVersion;
                    }
                    catch { }
                }
                return true;
            }

            return false;
        }

        public static PackageStatus InstallIrfanView(
            Control uiOwner,
            bool associateImages,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("IrfanView Kurulumu", logger))
                return PackageStatus.InstallationFailed;

            IrfanViewStatusInfo eval = EvaluateIrfanViewStatus();
            if (eval.Status == PackageStatus.AlreadyInstalled)
            {
                logger($"[BİLGİ] IrfanView zaten kurulu ({eval.InstalledVersion} — {eval.ExecutablePath}).", LogLevel.Success);
                if (associateImages)
                {
                    ApplyOptionalImageAssociations(uiOwner, eval.ExecutablePath, logger);
                }
                return PackageStatus.AlreadyInstalled;
            }

            if (eval.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[ENGEL] IrfanView kurulumu başlatılamadı ({PackageCatalog.FormatStatusBadge(eval.Status)}): {eval.Validation?.Message}", LogLevel.Warning);
                return eval.Status;
            }

            var specs = BrowserInstaller.InspectSystem();
            string assocNote = associateImages
                ? "Mevcut .jpg, .jpeg, .png ve .bmp ilişkilendirmeleri yedeklenerek IrfanView ile ilişkilendirilecektir."
                : "Windows Resim ve Faks Görüntüleyicisi / mevcut resim ilişkilendirmeleri DEĞİŞTİRİLMEYECEKTİR.";

            var confirm = new PackageConfirmationInfo
            {
                PackageName = eval.ManifestEntry.Name,
                Version = eval.ManifestEntry.Version,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = eval.ManifestEntry.Architecture,
                ChangeSummary =
                    $"IrfanView hafif görüntüleyici kurulacaktır.\r\n{assocNote}\r\n" +
                    $"Lisans: {eval.ManifestEntry.LicenseInfo}",
                RequiresRestart = false,
                BackupAvailable = associateImages,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı IrfanView kurulumunu iptal etti.", LogLevel.Info);
                return eval.Status;
            }

            PackageStatus res = PackageInstaller.ExecuteValidatedPackage(
                eval.ManifestEntry,
                eval.Validation,
                null,
                logger,
                progressCallback);

            string postExe;
            string postVer;
            if (DetectInstalledIrfanView(out postExe, out postVer))
            {
                logger($"[DOĞRULANDI] IrfanView başarıyla kuruldu ({postVer} — {postExe}).", LogLevel.Success);
                if (associateImages)
                {
                    ApplyOptionalImageAssociations(uiOwner, postExe, logger);
                }
                return PackageStatus.InstallationSucceeded;
            }

            return res;
        }

        public static bool ApplyOptionalImageAssociations(
            Control uiOwner,
            string irfanViewExePath,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };
            if (string.IsNullOrEmpty(irfanViewExePath) || !File.Exists(irfanViewExePath))
                return false;

            try
            {
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);

                // Save originalHKCR default values to XML backup if not already saved
                if (!File.Exists(AssociationBackupXmlPath))
                {
                    var doc = new XmlDocument();
                    XmlElement root = doc.CreateElement("ImageAssociationsBackup");
                    root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                    foreach (string ext in SupportedImageExtensions)
                    {
                        XmlElement el = doc.CreateElement("Extension");
                        el.SetAttribute("Name", ext);
                        using (var k = Registry.ClassesRoot.OpenSubKey(ext, false))
                        {
                            string oldProgId = k != null ? (k.GetValue(string.Empty) as string) : null;
                            el.SetAttribute("PreviousProgId", oldProgId ?? string.Empty);
                        }
                        root.AppendChild(el);
                    }

                    doc.AppendChild(root);
                    doc.Save(AssociationBackupXmlPath);
                    logger($"[YEDEK] Mevcut resim ilişkilendirmeleri yedeklendi: '{AssociationBackupXmlPath}'", LogLevel.Info);
                }

                string progId = "IrfanView.Image";
                using (var cmdKey = Registry.ClassesRoot.CreateSubKey($@"{progId}\shell\open\command"))
                {
                    cmdKey?.SetValue(string.Empty, $"\"{irfanViewExePath}\" \"%1\"", RegistryValueKind.String);
                }

                foreach (string ext in SupportedImageExtensions)
                {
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

                    ProcessRunner.BackupRegistryKey($@"HKCR\{ext}", $"imgassoc_{ext.TrimStart('.')}", logger);
                    using (var extKey = Registry.ClassesRoot.CreateSubKey(ext))
                    {
                        extKey?.SetValue(string.Empty, progId, RegistryValueKind.String);
                    }
                }

                logger("[BAŞARILI] .jpg, .jpeg, .png ve .bmp uzantıları IrfanView ile ilişkilendirildi.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Resim ilişkilendirmesi uygulanırken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static bool RestoreImageAssociations(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Resim İlişkilendirmelerini Geri Yükleme", logger))
                return false;

            if (!File.Exists(AssociationBackupXmlPath))
            {
                logger("[UYARI] Geri yüklenecek resim ilişkilendirme yedeği bulunamadı.", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(AssociationBackupXmlPath);
                XmlNodeList nodes = doc.SelectNodes("/ImageAssociationsBackup/Extension");
                if (nodes == null) return false;

                foreach (XmlNode node in nodes)
                {
                    if (node.Attributes == null) continue;
                    string ext = node.Attributes["Name"]?.Value;
                    string prevProgId = node.Attributes["PreviousProgId"]?.Value;
                    if (string.IsNullOrEmpty(ext)) continue;

                    using (var extKey = Registry.ClassesRoot.OpenSubKey(ext, true))
                    {
                        if (extKey != null)
                        {
                            if (!string.IsNullOrEmpty(prevProgId))
                            {
                                extKey.SetValue(string.Empty, prevProgId, RegistryValueKind.String);
                            }
                            else
                            {
                                extKey.DeleteValue(string.Empty, false);
                            }
                        }
                    }
                }

                logger("[BAŞARILI] Önceki JPEG/PNG/BMP dosya ilişkilendirmeleri geri yüklendi.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Resim ilişkilendirmeleri geri yüklenemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        #region SumatraPDF 3.1.2 Portable (Pinned Last XP/Vista Release, PE 5.01)

        public static string GetSumatraPdfExecutablePath()
        {
            string[] candidates =
            {
                @"utilities\SumatraPDF\SumatraPDF.exe",
                @"SumatraPDF\SumatraPDF.exe",
                "SumatraPDF.exe"
            };
            foreach (string rel in candidates)
            {
                string resolved = ProcessRunner.ResolveToolPath(rel);
                if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
                    return resolved;
            }
            return null;
        }

        public static string GetSumatraPdfAvailabilitySummary()
        {
            string path = GetSumatraPdfExecutablePath();
            if (!string.IsNullOrEmpty(path))
            {
                string ver = "3.1.2";
                try
                {
                    string fv = FileVersionInfo.GetVersionInfo(path).FileVersion;
                    if (!string.IsNullOrEmpty(fv)) ver = fv;
                }
                catch { }
                return $"[HAZIR] SumatraPDF taşınabilir ikili dosyası bulundu (Sürüm: {ver}, Konum: {path}).\r\n" +
                       "Windows XP SP3 ve Vista SP2 uyumlu son sabit sürüm: 3.1.2 (PE Subsystem 5.01). Arayüzü kilitlemeden bağımsız başlatılır.";
            }

            return "[PAKET EKSİK: tools\\utilities\\SumatraPDF\\SumatraPDF.exe]\r\n" +
                   "Windows XP SP3 ve Vista SP2 uyumlu son sabit taşınabilir sürüm 3.1.2'dir (3.2+ XP/Vista desteğini düşürmüştür). " +
                   "LegacyLeon-PORT (-Profile minimal veya all) ile indirebilirsiniz.";
        }

        public static bool LaunchSumatraPdf(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            string exePath = GetSumatraPdfExecutablePath();
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                logger("[UYARI] 'tools\\utilities\\SumatraPDF\\SumatraPDF.exe' bulunamadı.", LogLevel.Warning);
                return false;
            }

            ushort machine;
            string peErr;
            if (!ProcessRunner.ValidatePeBinaryArchitecture(exePath, false, out machine, out peErr))
            {
                logger($"[HATA] SumatraPDF doğrulanamadı: {peErr}", LogLevel.Error);
                return false;
            }

            string sha = ProcessRunner.ComputeFileSha256(exePath);
            if (!string.IsNullOrEmpty(sha))
            {
                logger($"[BÜTÜNLÜK] SumatraPDF.exe SHA-256: {sha}", LogLevel.Info);
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = Path.GetDirectoryName(exePath),
                    UseShellExecute = true
                };
                Process.Start(psi);
                logger("[BAŞARILI] SumatraPDF bağımsız süreç olarak başlatıldı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] SumatraPDF başlatılamadı: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static void OpenSumatraPdfDownloadPage()
        {
            try
            {
                Process.Start("https://www.sumatrapdfreader.org/download-prev");
            }
            catch { }
        }

        #endregion
    }
}
