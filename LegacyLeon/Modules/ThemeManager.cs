using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class ThemeInspectionResult
    {
        public bool IsValid { get; set; }
        public string ThemeName { get; set; }
        public string ThemeFilePath { get; set; }
        public string MsStylesFilePath { get; set; }
        public string ProvenanceCategory { get; set; }
        public bool IsDigitallySigned { get; set; }
        public string ValidationMessage { get; set; }
    }

    /// <summary>
    /// Manages Windows XP visual style (.theme / .msstyles) importing and optional user font (.ttf / .otf) installation.
    /// Strictly refuses to patch uxtheme.dll or overwrite protected Windows system UI fonts (such as Tahoma).
    /// </summary>
    public static class ThemeManager
    {
        private const int WM_FONTCHANGE = 0x001D;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("gdi32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int AddFontResource(string lpszFilename);

        [DllImport("gdi32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RemoveFontResource(string lpFileName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            IntPtr wParam,
            IntPtr lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        private static readonly string[] ProtectedSystemFontFiles =
        {
            "tahoma.ttf", "tahomabd.ttf", "micross.ttf", "lucon.ttf",
            "cour.ttf", "courbd.ttf", "couri.ttf", "courbi.ttf",
            "marlett.ttf", "arial.ttf", "arialbd.ttf", "times.ttf", "trebuc.ttf"
        };

        private static string ThemeBackupManifestPath =>
            Path.Combine(ProcessRunner.BackupsDirectory, "installed_themes_manifest.xml");

        private static string FontBackupManifestPath =>
            Path.Combine(ProcessRunner.BackupsDirectory, "imported_fonts_manifest.xml");

        #region Windows XP Classic Theme Manager

        /// <summary>
        /// Inspects a user-selected directory for valid Windows XP .theme and .msstyles files,
        /// accurately classifying official Microsoft themes (Royale, Embedded) vs unofficial/leaked themes (Royale Noir).
        /// </summary>
        public static ThemeInspectionResult InspectThemeDirectory(string selectedDirectory)
        {
            var res = new ThemeInspectionResult();
            if (string.IsNullOrEmpty(selectedDirectory) || !Directory.Exists(selectedDirectory))
            {
                res.ValidationMessage = "Seçilen tema klasörü mevcut değil.";
                return res;
            }

            try
            {
                string[] themeFiles = Directory.GetFiles(selectedDirectory, "*.theme", SearchOption.AllDirectories);
                string[] styleFiles = Directory.GetFiles(selectedDirectory, "*.msstyles", SearchOption.AllDirectories);

                if (themeFiles.Length == 0 && styleFiles.Length == 0)
                {
                    res.ValidationMessage = "Seçilen klasörde geçerli bir '.theme' veya '.msstyles' dosyası bulunamadı.";
                    return res;
                }

                if (styleFiles.Length == 0)
                {
                    res.ValidationMessage = "Tema klasöründe görsel stil kaynağı ('.msstyles') bulunamadı.";
                    return res;
                }

                string msstylesPath = styleFiles[0];
                string themePath = themeFiles.Length > 0 ? themeFiles[0] : null;

                var msInfo = new FileInfo(msstylesPath);
                if (msInfo.Length < 4096)
                {
                    res.ValidationMessage = $"'{msInfo.Name}' dosyası geçerli bir Windows görsel stil kaynağı için çok küçük veya bozuk.";
                    return res;
                }

                string themeName = Path.GetFileNameWithoutExtension(themePath ?? msstylesPath);
                res.ThemeName = themeName;
                res.ThemeFilePath = themePath;
                res.MsStylesFilePath = msstylesPath;

                // Check digital signature on .msstyles
                string signer;
                string sigErr;
                res.IsDigitallySigned = PackageInstaller.VerifyAuthenticodeSignature(msstylesPath, out signer, out sigErr);

                // Classify provenance accurately (Royale vs Embedded vs Royale Noir)
                string lowerName = (themeName + " " + Path.GetFileNameWithoutExtension(msstylesPath)).ToLowerInvariant();
                if (lowerName.Contains("noir"))
                {
                    res.ProvenanceCategory =
                        "Resmi Olmayan / Sızdırılmış Topluluk Teması (Royale Noir — Microsoft tarafından resmi olarak yayınlanmamıştır)";
                }
                else if (lowerName.Contains("royale") || lowerName.Contains("energybl"))
                {
                    res.ProvenanceCategory =
                        "Resmi Microsoft Windows XP Media Center Edition / Tablet PC Teması (Royale / Energy Blue)";
                }
                else if (lowerName.Contains("embedded") || lowerName.Contains("embd"))
                {
                    res.ProvenanceCategory =
                        "Resmi Microsoft Windows Embedded Standard Teması (Embedded)";
                }
                else
                {
                    res.ProvenanceCategory = res.IsDigitallySigned
                        ? $"İmzalı Görsel Stil ({signer})"
                        : "Kullanıcı / Üçüncü Parti Görsel Stil Paketi";
                }

                res.IsValid = true;
                res.ValidationMessage =
                    $"Tema Doğrulandı: {themeName} | Kaynak: {res.ProvenanceCategory} | " +
                    $"Dosya: {Path.GetFileName(msstylesPath)} ({msInfo.Length / 1024:N0} KB)";
                return res;
            }
            catch (Exception ex)
            {
                res.ValidationMessage = "Tema klasörü incelenirken hata oluştu: " + ex.Message;
                return res;
            }
        }

        /// <summary>
        /// Imports a verified Windows XP theme folder into %WINDIR%\Resources\Themes after confirmation and backup,
        /// and opens the theme using the standard Windows theme control panel mechanism.
        /// Never modifies uxtheme.dll or any system DLL.
        /// </summary>
        public static bool ImportAndActivateXpTheme(
            Control uiOwner,
            string sourceDirectory,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsWindowsXP)
            {
                logger($"[HATA] Klasik Windows XP Tema Yöneticisi yalnızca Windows XP (NT 5.1/5.2) içindir (Mevcut: {specs.OsName}). İşlem reddedildi.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("Windows XP Tema Kurulumu", logger))
                return false;

            ThemeInspectionResult inspection = InspectThemeDirectory(sourceDirectory);
            if (!inspection.IsValid)
            {
                logger($"[HATA] Tema doğrulaması başarısız: {inspection.ValidationMessage}", LogLevel.Error);
                return false;
            }

            string winDir = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string themesRoot = Path.Combine(winDir, @"Resources\Themes");

            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"Windows XP Görsel Stili: {inspection.ThemeName}",
                Version = inspection.ProvenanceCategory,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "Windows XP Görsel Stil (.theme / .msstyles)",
                ChangeSummary =
                    $"Seçilen tema dosyaları '{themesRoot}' dizinine yedekli olarak kopyalanacak ve Windows Görüntü Özellikleri üzerinden açılacaktır.\r\n" +
                    $"Provenans / Kaynak Bilgisi: {inspection.ProvenanceCategory}\r\n" +
                    "Güvenlik Garantisi: uxtheme.dll veya herhangi bir sistem DLL dosyası ASLA değiştirilmez ve yamalanmaz.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı Windows XP tema kurulumunu iptal etti.", LogLevel.Info);
                return false;
            }

            try
            {
                Directory.CreateDirectory(themesRoot);
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);

                string themeSubDirName = Path.GetFileNameWithoutExtension(inspection.MsStylesFilePath);
                string targetThemeSubDir = Path.Combine(themesRoot, themeSubDirName);

                var copiedPaths = new List<string>();

                // Copy the directory holding .msstyles (including Shell\NormalColor\shellstyle.dll if present)
                string msStylesSourceFolder = Path.GetDirectoryName(inspection.MsStylesFilePath);
                CopyDirectoryWithBackup(msStylesSourceFolder, targetThemeSubDir, copiedPaths, logger);

                string installedThemeFile = null;
                if (!string.IsNullOrEmpty(inspection.ThemeFilePath) && File.Exists(inspection.ThemeFilePath))
                {
                    installedThemeFile = Path.Combine(themesRoot, Path.GetFileName(inspection.ThemeFilePath));
                    if (File.Exists(installedThemeFile))
                    {
                        string bak = Path.Combine(ProcessRunner.BackupsDirectory, $"theme_{Path.GetFileName(installedThemeFile)}.bak");
                        if (!File.Exists(bak))
                            File.Copy(installedThemeFile, bak, false);
                    }
                    File.Copy(inspection.ThemeFilePath, installedThemeFile, true);
                    copiedPaths.Add(installedThemeFile);
                }

                RecordThemeDeploymentManifest(inspection.ThemeName, copiedPaths);

                string fileToActivate = installedThemeFile ?? Path.Combine(targetThemeSubDir, Path.GetFileName(inspection.MsStylesFilePath));
                logger($"[BAŞARILI] '{inspection.ThemeName}' teması '{themesRoot}' dizinine kopyalandı.", LogLevel.Success);

                // Open via normal Windows theme control panel mechanism
                try
                {
                    Process.Start("rundll32.exe", $"shell32.dll,Control_RunDLL desk.cpl desk,@Themes /Action:OpenTheme /file:\"{fileToActivate}\"");
                    logger($"[ETKİNLEŞTİRME] Windows Görüntü Özellikleri tema penceresi açıldı: '{fileToActivate}'.", LogLevel.Info);
                }
                catch (Exception ex)
                {
                    logger($"[UYARI] Tema dosyası kopyalandı ancak Görüntü Özellikleri otomatik açılamadı: {ex.Message}", LogLevel.Warning);
                }

                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Tema kurulurken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static bool RestoreLastImportedTheme(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Tema Kurulumunu Geri Alma", logger))
                return false;

            if (!File.Exists(ThemeBackupManifestPath))
            {
                logger("[UYARI] Geri alınacak kayıtlı bir tema kurulumu bulunamadı.", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(ThemeBackupManifestPath);
                XmlNode root = doc.SelectSingleNode("/ThemeDeployment");
                string themeName = root?.Attributes?["ThemeName"]?.Value ?? "Tema";

                var confirm = new PackageConfirmationInfo
                {
                    PackageName = $"Tema Kurulumunu Geri Al: {themeName}",
                    Version = "Kaldırma / Geri Yükleme",
                    TargetOs = "Windows XP Resources\\Themes",
                    Architecture = "Dosya Sistemi",
                    ChangeSummary = $"LegacyLeon tarafından kopyalanan '{themeName}' tema dosyaları kaldırılacaktır.",
                    RequiresRestart = false,
                    BackupAvailable = true,
                    IsReversible = true
                };

                if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
                {
                    logger("[İPTAL] Tema geri alma işlemi iptal edildi.", LogLevel.Info);
                    return false;
                }

                XmlNodeList nodes = doc.SelectNodes("/ThemeDeployment/Path");
                if (nodes != null)
                {
                    foreach (XmlNode n in nodes)
                    {
                        string path = n.InnerText;
                        if (!string.IsNullOrEmpty(path) && File.Exists(path))
                        {
                            try { File.Delete(path); } catch { }
                        }
                    }
                }

                File.Delete(ThemeBackupManifestPath);
                logger($"[BAŞARILI] '{themeName}' tema dosyaları geri alındı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Tema geri alınırken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static void CopyDirectoryWithBackup(
            string sourceDir,
            string targetDir,
            List<string> copiedFiles,
            Action<string, LogLevel> logger)
        {
            Directory.CreateDirectory(targetDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(targetDir, Path.GetFileName(file));
                if (File.Exists(destFile))
                {
                    string bak = Path.Combine(ProcessRunner.BackupsDirectory, $"themefile_{Path.GetFileName(file)}_{DateTime.Now:yyyyMMddHHmmss}.bak");
                    File.Copy(destFile, bak, true);
                }
                File.Copy(file, destFile, true);
                copiedFiles.Add(destFile);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string destSub = Path.Combine(targetDir, Path.GetFileName(subDir));
                CopyDirectoryWithBackup(subDir, destSub, copiedFiles, logger);
            }
        }

        private static void RecordThemeDeploymentManifest(string themeName, List<string> copiedPaths)
        {
            try
            {
                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("ThemeDeployment");
                root.SetAttribute("ThemeName", themeName);
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                foreach (string p in copiedPaths)
                {
                    XmlElement el = doc.CreateElement("Path");
                    el.InnerText = p;
                    root.AppendChild(el);
                }

                doc.AppendChild(root);
                doc.Save(ThemeBackupManifestPath);
            }
            catch { }
        }

        #endregion

        #region Optional User Font Importer (.TTF / .OTF)

        /// <summary>
        /// Validates and installs user-selected TrueType (.ttf) or OpenType (.otf) font files into %WINDIR%\Fonts.
        /// Never distributes Microsoft fonts and never overwrites protected system UI fonts (Tahoma, Microsoft Sans Serif, etc.).
        /// </summary>
        public static bool ImportUserFonts(
            Control uiOwner,
            string[] fontFilePaths,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("İsteğe Bağlı Font İçe Aktarımı", logger))
                return false;

            if (fontFilePaths == null || fontFilePaths.Length == 0)
            {
                logger("[UYARI] İçe aktarılacak font dosyası seçilmedi.", LogLevel.Warning);
                return false;
            }

            string winDir = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string fontsDir = Path.Combine(winDir, "Fonts");

            var validFonts = new List<ValidatedFontItem>();

            foreach (string path in fontFilePaths)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    continue;

                string fileName = Path.GetFileName(path);

                // Block overwriting protected system UI fonts
                if (IsProtectedSystemFont(fileName))
                {
                    logger($"[GÜVENLİK ENGELİ] '{fileName}' korumalı bir Windows sistem arayüz fontudur (Tahoma / Sans Serif vb.) ve üzerine yazılamaz!", LogLevel.Error);
                    continue;
                }

                string familyName;
                string styleDesc;
                string err;
                if (!ValidateFontFileAndMetadata(path, out familyName, out styleDesc, out err))
                {
                    logger($"[HATA] '{fileName}' doğrulanamadı: {err}", LogLevel.Error);
                    continue;
                }

                string targetPath = Path.Combine(fontsDir, fileName);
                if (File.Exists(targetPath))
                {
                    logger($"[ATLANDI] '{fileName}' ({familyName}) zaten '%WINDIR%\\Fonts' dizininde mevcut; mevcut sistem fontlarının üzerine yazılmaz.", LogLevel.Warning);
                    continue;
                }

                validFonts.Add(new ValidatedFontItem
                {
                    SourcePath = path,
                    FileName = fileName,
                    FamilyName = familyName,
                    StyleDescription = styleDesc,
                    TargetPath = targetPath
                });
            }

            if (validFonts.Count == 0)
            {
                logger("[UYARI] Kurulabilecek yeni ve geçerli bir font dosyası bulunamadı.", LogLevel.Warning);
                return false;
            }

            var sbSummary = new StringBuilder();
            sbSummary.AppendLine("Aşağıdaki doğrulanmış font dosyaları '%WINDIR%\\Fonts' dizinine kurulacaktır:");
            foreach (var vf in validFonts)
            {
                sbSummary.AppendLine($"• {vf.FamilyName} ({vf.StyleDescription}) — [{vf.FileName}]");
            }
            sbSummary.AppendLine();
            sbSummary.Append("Lisans Uyarısı: Yalnızca kullanım ve kurulum lisansına sahip olduğunuz font dosyalarını içe aktardığınızdan emin olun. Mevcut sistem fontları (Tahoma vb.) değiştirilmez.");

            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"İsteğe Bağlı Font Kurulumu ({validFonts.Count} Dosya)",
                Version = "TrueType / OpenType",
                TargetOs = fontsDir,
                Architecture = "GDI / Windows Fonts",
                ChangeSummary = sbSummary.ToString(),
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı font içe aktarma işlemini iptal etti.", LogLevel.Info);
                return false;
            }

            ProcessRunner.BackupRegistryKey(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", "fonts_registry", logger);

            int installedCount = 0;
            var installedItems = new List<ValidatedFontItem>();

            foreach (var vf in validFonts)
            {
                try
                {
                    File.Copy(vf.SourcePath, vf.TargetPath, false);

                    int added = AddFontResource(vf.TargetPath);
                    string regValueName = $"{vf.FamilyName} (TrueType)";

                    using (var fontsKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", true))
                    {
                        if (fontsKey != null)
                        {
                            fontsKey.SetValue(regValueName, vf.FileName, RegistryValueKind.String);
                            vf.RegistryValueName = regValueName;
                        }
                    }

                    installedItems.Add(vf);
                    installedCount++;
                    logger($"[BAŞARILI] Font kuruldu: {vf.FamilyName} ({vf.FileName}) [GDI Kaynak: {added}].", LogLevel.Success);
                }
                catch (Exception ex)
                {
                    logger($"[HATA] '{vf.FileName}' kurulurken hata: {ex.Message}", LogLevel.Error);
                }
            }

            if (installedCount > 0)
            {
                SaveImportedFontsManifest(installedItems);

                try
                {
                    IntPtr result;
                    SendMessageTimeout(HWND_BROADCAST, WM_FONTCHANGE, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 1000, out result);
                }
                catch { }

                logger($"[TAMAMLANDI] Toplam {installedCount} font başarıyla sisteme eklendi ve Windows font önbelleği bilgilendirildi.", LogLevel.Success);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Rolls back fonts imported during the last ImportUserFonts operation.
        /// </summary>
        public static bool RollbackImportedFonts(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("İçe Aktarılan Fontları Geri Alma", logger))
                return false;

            if (!File.Exists(FontBackupManifestPath))
            {
                logger("[UYARI] Geri alınacak kayıtlı bir font içe aktarma geçmişi bulunamadı.", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(FontBackupManifestPath);
                XmlNodeList nodes = doc.SelectNodes("/ImportedFonts/Font");
                if (nodes == null || nodes.Count == 0)
                {
                    logger("[UYARI] Kayıtlı font listesi boş.", LogLevel.Warning);
                    return false;
                }

                var confirm = new PackageConfirmationInfo
                {
                    PackageName = $"İçe Aktarılan Fontları Kaldır ({nodes.Count} Adet)",
                    Version = "Rollback",
                    TargetOs = "Windows Fonts",
                    Architecture = "GDI / Kayıt Defteri",
                    ChangeSummary = "LegacyLeon aracılığıyla son içe aktarılan kullanıcı fontları sistemden kaldırılacaktır.",
                    RequiresRestart = false,
                    BackupAvailable = true,
                    IsReversible = true
                };

                if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
                {
                    logger("[İPTAL] Font geri alma işlemi iptal edildi.", LogLevel.Info);
                    return false;
                }

                int removed = 0;
                foreach (XmlNode node in nodes)
                {
                    if (node.Attributes == null) continue;
                    string targetPath = node.Attributes["TargetPath"]?.Value;
                    string regName = node.Attributes["RegistryValueName"]?.Value;
                    string fileName = node.Attributes["FileName"]?.Value;

                    if (IsProtectedSystemFont(fileName))
                        continue;

                    if (!string.IsNullOrEmpty(regName))
                    {
                        try
                        {
                            using (var fontsKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", true))
                            {
                                fontsKey?.DeleteValue(regName, false);
                            }
                        }
                        catch { }
                    }

                    if (!string.IsNullOrEmpty(targetPath) && File.Exists(targetPath))
                    {
                        try
                        {
                            RemoveFontResource(targetPath);
                            File.Delete(targetPath);
                            removed++;
                            logger($"[KALDIRILDI] '{fileName}' fontu kaldırıldı.", LogLevel.Info);
                        }
                        catch (Exception ex)
                        {
                            logger($"[UYARI] '{fileName}' dosyası kullanımda olduğundan hemen silinemedi: {ex.Message}", LogLevel.Warning);
                        }
                    }
                }

                File.Delete(FontBackupManifestPath);

                try
                {
                    IntPtr result;
                    SendMessageTimeout(HWND_BROADCAST, WM_FONTCHANGE, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 1000, out result);
                }
                catch { }

                logger($"[BAŞARILI] {removed} adet içe aktarılmış font geri alındı.", LogLevel.Success);
                return removed > 0;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Font geri alma sırasında hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static bool ValidateFontFileAndMetadata(
            string filePath,
            out string familyName,
            out string styleDescription,
            out string error)
        {
            familyName = null;
            styleDescription = null;
            error = null;

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                error = "Dosya mevcut değil.";
                return false;
            }

            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext != ".ttf" && ext != ".otf" && ext != ".ttc")
            {
                error = "Yalnızca .ttf, .otf veya .ttc uzantılı font dosyaları desteklenir.";
                return false;
            }

            try
            {
                var fi = new FileInfo(filePath);
                if (fi.Length < 1024)
                {
                    error = "Font dosyası çok küçük veya bozuk.";
                    return false;
                }

                // Check SFNT magic bytes: 0x00010000 (TrueType), 'OTTO' (0x4F54544F), 'true' (0x74727565), 'ttcf' (0x74746366)
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] header = new byte[4];
                    if (fs.Read(header, 0, 4) != 4)
                    {
                        error = "Font başlığı okunamadı.";
                        return false;
                    }

                    uint magic = ((uint)header[0] << 24) | ((uint)header[1] << 16) | ((uint)header[2] << 8) | header[3];
                    bool validMagic =
                        magic == 0x00010000u ||
                        magic == 0x4F54544Fu || // OTTO
                        magic == 0x74727565u || // true
                        magic == 0x74746366u;   // ttcf

                    if (!validMagic)
                    {
                        error = $"Geçerli bir TrueType/OpenType SFNT imzası bulunamadı (0x{magic:X8}).";
                        return false;
                    }
                }

                using (var pfc = new PrivateFontCollection())
                {
                    pfc.AddFontFile(filePath);
                    if (pfc.Families == null || pfc.Families.Length == 0)
                    {
                        error = "GDI+ font ailesi üstverisini okuyamadı.";
                        return false;
                    }

                    FontFamily fam = pfc.Families[0];
                    familyName = fam.Name;

                    var styles = new List<string>();
                    if (fam.IsStyleAvailable(FontStyle.Regular)) styles.Add("Regular");
                    if (fam.IsStyleAvailable(FontStyle.Bold)) styles.Add("Bold");
                    if (fam.IsStyleAvailable(FontStyle.Italic)) styles.Add("Italic");
                    styleDescription = styles.Count > 0 ? string.Join(", ", styles.ToArray()) : "Standart";
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool IsProtectedSystemFont(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return true;
            foreach (string p in ProtectedSystemFontFiles)
            {
                if (string.Equals(fileName, p, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private class ValidatedFontItem
        {
            public string SourcePath;
            public string FileName;
            public string FamilyName;
            public string StyleDescription;
            public string TargetPath;
            public string RegistryValueName;
        }

        private static void SaveImportedFontsManifest(List<ValidatedFontItem> items)
        {
            try
            {
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("ImportedFonts");
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                foreach (var item in items)
                {
                    XmlElement el = doc.CreateElement("Font");
                    el.SetAttribute("FileName", item.FileName);
                    el.SetAttribute("FamilyName", item.FamilyName);
                    el.SetAttribute("TargetPath", item.TargetPath);
                    el.SetAttribute("RegistryValueName", item.RegistryValueName ?? string.Empty);
                    root.AppendChild(el);
                }

                doc.AppendChild(root);
                doc.Save(FontBackupManifestPath);
            }
            catch { }
        }

        #endregion
    }
}
