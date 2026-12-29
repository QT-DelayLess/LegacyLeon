using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using System.Xml;

namespace LegacyLeon.Modules
{
    /// <summary>
    /// Application-local cnc-ddraw (DirectDraw wrapper) deployment and rollback manager.
    /// Mirrors GameAudioCompatManager's safety pattern: strictly enforces per-game folder deployment,
    /// verifies 32-bit x86 PE architecture, backs up pre-existing files, and blocks System32/SysWOW64.
    /// </summary>
    public static class GameGraphicsCompatManager
    {
        private const string BackupFolderName = "_LegacyLeon_GfxWrapper_Backup";
        private const string ManifestFileName = "gfx_wrapper_deployment.xml";

        public static string CncDdrawRootDirectory => Path.Combine(ProcessRunner.ToolsDirectory, @"graphics\cnc-ddraw");

        public static bool AreCncDdrawFilesPresent()
        {
            return File.Exists(Path.Combine(CncDdrawRootDirectory, "ddraw.dll"));
        }

        public static string GetCncDdrawAvailabilitySummary()
        {
            bool ready = AreCncDdrawFilesPresent();
            string badge = ready ? "[HAZIR]" : "[PAKET EKSİK: tools\\graphics\\cnc-ddraw\\ddraw.dll]";
            return $"cnc-ddraw v7.1.0.0 (x86, PE 5.01) Paket Durumu: {badge}\r\n" +
                   "Eski 2D/DirectDraw oyunlarında renk bozulması (pembe/cyan palet), ölçekleme ve pencere modu sorunlarını giderir. " +
                   "Yalnızca seçilen oyun klasörüne uygulanır; System32/SysWOW64 dizinlerine dokunulmaz. " +
                   "Not: Windows Vista'da eski LAN oyunları için DirectPlay bileşeni gerekebilir.";
        }

        public static bool DeployCncDdrawToGame(
            Control uiOwner,
            string gameExecutablePath,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (string.IsNullOrEmpty(gameExecutablePath) || !File.Exists(gameExecutablePath))
            {
                logger("[HATA] Geçerli bir oyun çalıştırılabilir dosyası (.exe) seçilmedi.", LogLevel.Error);
                return false;
            }

            string gameDir = Path.GetDirectoryName(Path.GetFullPath(gameExecutablePath));
            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir))
            {
                logger("[HATA] Oyun klasörü belirlenemedi.", LogLevel.Error);
                return false;
            }

            if (IsProtectedSystemDirectory(gameDir))
            {
                logger($"[GÜVENLİK ENGELİ] '{gameDir}' bir Windows sistem dizinidir! cnc-ddraw asla System32, SysWOW64 veya Windows klasörlerine kurulamaz.", LogLevel.Error);
                return false;
            }

            ushort gameMachine;
            string peErr;
            if (!ReadPeMachineTypeOnly(gameExecutablePath, out gameMachine, out peErr))
            {
                logger($"[HATA] Seçilen oyun dosyasının PE mimarisi okunamadı: {peErr}. Kurulum reddedildi.", LogLevel.Error);
                return false;
            }

            if (gameMachine != ProcessRunner.IMAGE_FILE_MACHINE_I386)
            {
                logger($"[HATA] cnc-ddraw yalnızca 32-bit (x86) DirectDraw oyunlarını destekler (Seçilen PE mimarisi: 0x{gameMachine:X4}).", LogLevel.Error);
                return false;
            }

            string srcDdraw = Path.Combine(CncDdrawRootDirectory, "ddraw.dll");
            if (!File.Exists(srcDdraw))
            {
                logger($"[UYARI] Yerel cnc-ddraw dosyası bulunamadı: '{srcDdraw}'.", LogLevel.Warning);
                logger("LegacyLeon-PORT ile '-Profile gaming' çalıştırarak v7.1.0.0 paketini indirebilirsiniz.", LogLevel.Info);
                return false;
            }

            ushort dllMachine;
            if (!ReadPeMachineTypeOnly(srcDdraw, out dllMachine, out peErr) || dllMachine != ProcessRunner.IMAGE_FILE_MACHINE_I386)
            {
                logger($"[HATA] 'ddraw.dll' geçerli bir 32-bit (x86) ikili dosya değil ({peErr ?? $"0x{dllMachine:X4}"}).", LogLevel.Error);
                return false;
            }

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "cnc-ddraw v7.1.0.0 (DirectDraw Oyun Wrapper'ı)",
                Version = "v7.1.0.0 (x86, PE 5.01)",
                TargetOs = gameDir,
                Architecture = "x86 (32-bit PE eşleşti)",
                ChangeSummary =
                    "Seçilen oyun klasörüne 'ddraw.dll' (ve mevcutsa 'ddraw.ini' / 'cnc-ddraw config.exe') kopyalanacaktır.\r\n" +
                    $"Önceki dosyalar '{BackupFolderName}\\' klasörüne yedeklenir ve istendiğinde geri alınabilir.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı cnc-ddraw kurulumunu iptal etti.", LogLevel.Info);
                return false;
            }

            string[] candidateFiles = { "ddraw.dll", "ddraw.ini", "cnc-ddraw config.exe" };
            string backupDir = Path.Combine(gameDir, BackupFolderName);
            string manifestPath = Path.Combine(backupDir, ManifestFileName);

            try
            {
                Directory.CreateDirectory(backupDir);

                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("GfxWrapperDeployment");
                root.SetAttribute("Wrapper", "cnc-ddraw");
                root.SetAttribute("Version", "v7.1.0.0");
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                int copiedCount = 0;
                foreach (string name in candidateFiles)
                {
                    string src = Path.Combine(CncDdrawRootDirectory, name);
                    if (!File.Exists(src)) continue;

                    string dst = Path.Combine(gameDir, name);
                    bool existedBefore = File.Exists(dst);
                    if (existedBefore)
                    {
                        string bakPath = Path.Combine(backupDir, name + ".bak");
                        if (!File.Exists(bakPath))
                        {
                            File.Copy(dst, bakPath, false);
                        }
                    }

                    File.Copy(src, dst, true);
                    copiedCount++;

                    XmlElement fEl = doc.CreateElement("File");
                    fEl.SetAttribute("Name", name);
                    fEl.SetAttribute("ExistedBefore", existedBefore.ToString());
                    root.AppendChild(fEl);
                }

                doc.AppendChild(root);
                doc.Save(manifestPath);

                logger($"[BAŞARILI] cnc-ddraw ({copiedCount} dosya) '{gameDir}' dizinine kuruldu (yedek: {BackupFolderName}\\).", LogLevel.Success);
                return copiedCount > 0;
            }
            catch (Exception ex)
            {
                logger($"[HATA] cnc-ddraw kurulumu sırasında hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static bool RollbackCncDdrawFromGame(
            Control uiOwner,
            string gameExecutablePath,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (string.IsNullOrEmpty(gameExecutablePath) || !File.Exists(gameExecutablePath))
            {
                logger("[HATA] Geçerli bir oyun çalıştırılabilir dosyası (.exe) seçilmedi.", LogLevel.Error);
                return false;
            }

            string gameDir = Path.GetDirectoryName(Path.GetFullPath(gameExecutablePath));
            if (string.IsNullOrEmpty(gameDir) || IsProtectedSystemDirectory(gameDir))
            {
                logger("[GÜVENLİK ENGELİ] Geçersiz veya sistem dizini üzerinde geri alma reddedildi.", LogLevel.Error);
                return false;
            }

            string backupDir = Path.Combine(gameDir, BackupFolderName);
            string manifestPath = Path.Combine(backupDir, ManifestFileName);
            if (!File.Exists(manifestPath))
            {
                logger($"[UYARI] '{gameDir}' klasöründe cnc-ddraw geri alma manifesti bulunamadı.", LogLevel.Warning);
                return false;
            }

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "cnc-ddraw Kurulumunu Geri Al (Rollback)",
                Version = "Oyun Bazlı Geri Alma",
                TargetOs = gameDir,
                Architecture = "Dosya Sistemi",
                ChangeSummary = "LegacyLeon tarafından kopyalanan cnc-ddraw dosyaları kaldırılacak ve varsa önceki dosyalar geri yüklenecektir.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] cnc-ddraw geri alma işlemi iptal edildi.", LogLevel.Info);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(manifestPath);
                XmlNodeList fileNodes = doc.SelectNodes("/GfxWrapperDeployment/File");
                if (fileNodes != null)
                {
                    foreach (XmlNode n in fileNodes)
                    {
                        if (n.Attributes == null) continue;
                        string name = n.Attributes["Name"]?.Value;
                        if (string.IsNullOrEmpty(name)) continue;

                        bool existedBefore = false;
                        bool.TryParse(n.Attributes["ExistedBefore"]?.Value, out existedBefore);

                        string dst = Path.Combine(gameDir, name);
                        string bak = Path.Combine(backupDir, name + ".bak");

                        if (existedBefore && File.Exists(bak))
                        {
                            File.Copy(bak, dst, true);
                            logger($"[GERİ YÜKLENDİ] '{name}' önceki yedeğinden geri yüklendi.", LogLevel.Info);
                        }
                        else if (File.Exists(dst))
                        {
                            File.Delete(dst);
                            logger($"[KALDIRILDI] '{name}' silindi.", LogLevel.Info);
                        }
                    }
                }

                try { Directory.Delete(backupDir, true); } catch { }
                logger($"[BAŞARILI] '{gameDir}' klasöründeki cnc-ddraw kurulumu geri alındı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] cnc-ddraw geri alınırken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static bool IsProtectedSystemDirectory(string directoryPath)
        {
            if (string.IsNullOrEmpty(directoryPath)) return true;

            string norm = Path.GetFullPath(directoryPath).TrimEnd('\\').ToLowerInvariant();
            string winDir = (Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS").TrimEnd('\\').ToLowerInvariant();
            string sys32 = Path.Combine(winDir, "system32");
            string sysWow = Path.Combine(winDir, "syswow64");

            return norm == winDir ||
                   norm == sys32 ||
                   norm == sysWow ||
                   norm.StartsWith(sys32 + "\\") ||
                   norm.StartsWith(sysWow + "\\");
        }

        private static bool ReadPeMachineTypeOnly(string filePath, out ushort machineType, out string error)
        {
            machineType = 0;
            error = null;
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (fs.Length < 64 || br.ReadUInt16() != 0x5A4D)
                    {
                        error = "Geçerli MZ başlığı bulunamadı.";
                        return false;
                    }
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peOff = br.ReadInt32();
                    if (peOff <= 0 || peOff + 6 > fs.Length)
                    {
                        error = "PE başlık ofseti geçersiz.";
                        return false;
                    }
                    fs.Seek(peOff, SeekOrigin.Begin);
                    if (br.ReadUInt32() != 0x00004550)
                    {
                        error = "PE imzası bulunamadı.";
                        return false;
                    }
                    machineType = br.ReadUInt16();
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
