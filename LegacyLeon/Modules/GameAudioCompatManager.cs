using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using System.Xml;

namespace LegacyLeon.Modules
{
    /// <summary>
    /// Application-local DSOAL (DirectSound3D / EAX to OpenAL Soft wrapper) deployment and rollback manager.
    /// Strictly enforces per-game folder deployment and forbids installing into Windows/System32/SysWOW64.
    /// Preserves LGPL-2.1 licensing notices.
    /// </summary>
    public static class GameAudioCompatManager
    {
        private const string BackupFolderName = "_LegacyLeon_DSOAL_Backup";
        private const string ManifestFileName = "dsoal_deployment.xml";

        public static string DsoalRootDirectory => Path.Combine(ProcessRunner.ToolsDirectory, @"audio\DSOAL");

        /// <summary>
        /// Checks whether local DSOAL + OpenAL Soft files exist in tools\audio\DSOAL\x86 or x64.
        /// </summary>
        public static string GetDsoalAvailabilitySummary()
        {
            bool x86Ready = AreDsoalBundleFilesPresent("x86");
            bool x64Ready = AreDsoalBundleFilesPresent("x64");

            string x86Badge = x86Ready ? "[HAZIR]" : "[PAKET EKSİK: tools\\audio\\DSOAL\\x86\\]";
            string x64Badge = x64Ready ? "[HAZIR]" : "[PAKET EKSİK: tools\\audio\\DSOAL\\x64\\]";

            return $"DSOAL Paket Durumu — 32-bit (x86): {x86Badge} | 64-bit (x64): {x64Badge}\r\n" +
                   "XP döneminden kalan DirectSound3D ve EAX kullanan oyunlarda gelişmiş ses desteği sağlamayı amaçlar. " +
                   "Yalnızca seçilen oyun klasörüne uygulanır; System32/SysWOW64 dizinlerine kesinlikle dokunulmaz.";
        }

        public static bool AreDsoalBundleFilesPresent(string archFolder)
        {
            string folder = Path.Combine(DsoalRootDirectory, archFolder);
            if (!Directory.Exists(folder)) return false;

            string dsound = Path.Combine(folder, "dsound.dll");
            string aldrv = Path.Combine(folder, "dsoal-aldrv.dll");
            string softOal = Path.Combine(folder, "soft_oal.dll");
            string openAl32 = Path.Combine(folder, "openal32.dll");

            return File.Exists(dsound) &&
                   File.Exists(aldrv) &&
                   (File.Exists(softOal) || File.Exists(openAl32));
        }

        /// <summary>
        /// Deploys DSOAL + OpenAL Soft DLLs into a user-selected game's directory after verifying
        /// the game executable's PE architecture (x86 vs x64) and backing up any existing DLLs.
        /// </summary>
        public static bool DeployDsoalToGame(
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

            // 1. Strictly forbid deploying into Windows, System32, or SysWOW64 directories!
            if (IsProtectedSystemDirectory(gameDir))
            {
                logger($"[GÜVENLİK ENGELİ] '{gameDir}' bir Windows sistem dizinidir! DSOAL asla System32, SysWOW64 veya Windows klasörlerine kurulamaz. İşlem kesin olarak reddedildi.", LogLevel.Error);
                return false;
            }

            // 2. Inspect the game executable's PE header to determine x86 vs x64
            ushort gameMachine;
            string peError;
            if (!ReadPeMachineTypeOnly(gameExecutablePath, out gameMachine, out peError))
            {
                logger($"[HATA] Seçilen oyun dosyasının ('{Path.GetFileName(gameExecutablePath)}') PE mimarisi tespit edilemedi: {peError}. Otomatik kurulum reddedildi.", LogLevel.Error);
                return false;
            }

            string archSubfolder;
            ushort expectedDllMachine;
            if (gameMachine == ProcessRunner.IMAGE_FILE_MACHINE_I386)
            {
                archSubfolder = "x86";
                expectedDllMachine = ProcessRunner.IMAGE_FILE_MACHINE_I386;
            }
            else if (gameMachine == ProcessRunner.IMAGE_FILE_MACHINE_AMD64)
            {
                archSubfolder = "x64";
                expectedDllMachine = ProcessRunner.IMAGE_FILE_MACHINE_AMD64;
            }
            else
            {
                logger($"[HATA] Desteklenmeyen oyun PE mimarisi (0x{gameMachine:X4}). Otomatik kurulum reddedildi.", LogLevel.Error);
                return false;
            }

            // 3. Verify local DSOAL + OpenAL Soft bundle for the game's architecture
            string sourceDir = Path.Combine(DsoalRootDirectory, archSubfolder);
            string srcDsound = Path.Combine(sourceDir, "dsound.dll");
            string srcAldrv = Path.Combine(sourceDir, "dsoal-aldrv.dll");
            string srcOpenAl = Path.Combine(sourceDir, "soft_oal.dll");
            if (!File.Exists(srcOpenAl))
            {
                srcOpenAl = Path.Combine(sourceDir, "openal32.dll");
            }

            if (!File.Exists(srcDsound) || !File.Exists(srcAldrv) || !File.Exists(srcOpenAl))
            {
                logger($"[EKSİK] '{sourceDir}' dizininde gerekli {archSubfolder} DSOAL veya OpenAL Soft çalışma zamanı dosyaları eksik.", LogLevel.Warning);
                logger("Beklenen dosyalar: dsound.dll, dsoal-aldrv.dll ve soft_oal.dll (veya openal32.dll).", LogLevel.Info);
                return false;
            }

            string[] filesToDeploy = { srcDsound, srcAldrv, srcOpenAl };
            foreach (string srcFile in filesToDeploy)
            {
                ushort dllMachine;
                string dllErr;
                if (!ReadPeMachineTypeOnly(srcFile, out dllMachine, out dllErr) || dllMachine != expectedDllMachine)
                {
                    logger($"[HATA] '{Path.GetFileName(srcFile)}' dosyasının PE mimarisi (0x{dllMachine:X4}) oyunun mimarisi ({archSubfolder}) ile uyuşmuyor!", LogLevel.Error);
                    return false;
                }
            }

            // 4. Inspect whether dsound.dll or other target files already exist in the game folder
            var existingFiles = new List<string>();
            foreach (string srcFile in filesToDeploy)
            {
                string targetFile = Path.Combine(gameDir, Path.GetFileName(srcFile));
                if (File.Exists(targetFile))
                {
                    existingFiles.Add(Path.GetFileName(srcFile));
                }
            }

            string overwriteNotice = existingFiles.Count > 0
                ? $"UYARI: Oyun klasöründe halihazırda [{string.Join(", ", existingFiles.ToArray())}] dosyaları mevcut! Bu dosyalar oyun veya başka bir mod tarafından kullanılıyor olabilir. Devam ederseniz mevcut dosyalar '{BackupFolderName}' klasörüne yedeklenecektir."
                : "Oyun klasöründe mevcut bir dsound.dll çakışması tespit edilmedi.";

            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"DSOAL DirectSound3D / EAX Kurulumu ({Path.GetFileName(gameExecutablePath)})",
                Version = $"DSOAL + OpenAL Soft ({archSubfolder})",
                TargetOs = gameDir,
                Architecture = $"{archSubfolder} (PE 0x{gameMachine:X4})",
                ChangeSummary =
                    $"Seçilen oyun klasörüne ('{gameDir}') dsound.dll, dsoal-aldrv.dll ve {Path.GetFileName(srcOpenAl)} kopyalanacaktır.\r\n" +
                    $"{overwriteNotice}\r\n" +
                    "Not: DSOAL her eski oyunla %100 uyumlu olmayabilir. Lisans: GNU LGPL v2.1.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı DSOAL oyun kurulumunu iptal etti.", LogLevel.Info);
                return false;
            }

            try
            {
                string backupDir = Path.Combine(gameDir, BackupFolderName);
                Directory.CreateDirectory(backupDir);

                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("DsoalDeployment");
                root.SetAttribute("GameExe", Path.GetFileName(gameExecutablePath));
                root.SetAttribute("Architecture", archSubfolder);
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                foreach (string srcFile in filesToDeploy)
                {
                    string fileName = Path.GetFileName(srcFile);
                    string targetPath = Path.Combine(gameDir, fileName);
                    bool hadOriginal = File.Exists(targetPath);

                    if (hadOriginal)
                    {
                        string backupCopyPath = Path.Combine(backupDir, fileName + ".orig");
                        if (!File.Exists(backupCopyPath))
                        {
                            File.Copy(targetPath, backupCopyPath, false);
                            logger($"[YEDEK] Mevcut '{fileName}' yedeklendi -> '{backupCopyPath}'", LogLevel.Info);
                        }
                    }

                    string sha = PackageInstaller.ComputeSha256Managed(srcFile);
                    File.Copy(srcFile, targetPath, true);
                    logger($"[KURULDU] '{fileName}' ({archSubfolder}, SHA-256: {(sha != null ? sha.Substring(0, 12) + "..." : "N/A")}) -> '{targetPath}'", LogLevel.Success);

                    XmlElement fileEl = doc.CreateElement("File");
                    fileEl.SetAttribute("Name", fileName);
                    fileEl.SetAttribute("HadOriginalBackup", hadOriginal.ToString());
                    fileEl.SetAttribute("Sha256", sha ?? string.Empty);
                    root.AppendChild(fileEl);
                }

                doc.AppendChild(root);
                doc.Save(Path.Combine(backupDir, ManifestFileName));

                logger($"[BAŞARILI] DSOAL ({archSubfolder}) '{Path.GetFileName(gameExecutablePath)}' oyun klasörüne başarıyla uygulandı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] DSOAL dosyaları kopyalanırken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        /// <summary>
        /// Rolls back a previous DSOAL deployment in the selected game directory, restoring any backed-up original DLLs.
        /// </summary>
        public static bool RollbackDsoalFromGame(
            Control uiOwner,
            string gameExecutableOrFolderPath,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            string gameDir = Directory.Exists(gameExecutableOrFolderPath)
                ? gameExecutableOrFolderPath
                : Path.GetDirectoryName(gameExecutableOrFolderPath);

            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir))
            {
                logger("[HATA] Geçerli bir oyun klasörü seçilmedi.", LogLevel.Error);
                return false;
            }

            string backupDir = Path.Combine(gameDir, BackupFolderName);
            string manifestPath = Path.Combine(backupDir, ManifestFileName);

            if (!Directory.Exists(backupDir) || !File.Exists(manifestPath))
            {
                logger($"[UYARI] '{gameDir}' klasöründe kayıtlı bir LegacyLeon DSOAL kurulum yedeği ('{BackupFolderName}') bulunamadı.", LogLevel.Warning);
                return false;
            }

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "DSOAL Kurulumunu Geri Al (Rollback)",
                Version = "Orijinal Duruma Dönüş",
                TargetOs = gameDir,
                Architecture = "Uygulama Yerel (Per-Game)",
                ChangeSummary = $"'{gameDir}' klasörüne kurulan DSOAL dosyaları kaldırılacak ve varsa orijinal yedek dosyalar geri yüklenecektir.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] DSOAL geri alma işlemi iptal edildi.", LogLevel.Info);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(manifestPath);
                XmlNodeList fileNodes = doc.SelectNodes("/DsoalDeployment/File");
                if (fileNodes != null)
                {
                    foreach (XmlNode fn in fileNodes)
                    {
                        if (fn.Attributes == null) continue;
                        string name = fn.Attributes["Name"]?.Value;
                        bool hadOrig = false;
                        if (fn.Attributes["HadOriginalBackup"] != null)
                        {
                            bool.TryParse(fn.Attributes["HadOriginalBackup"].Value, out hadOrig);
                        }

                        if (string.IsNullOrEmpty(name)) continue;

                        string targetFile = Path.Combine(gameDir, name);
                        string origBackup = Path.Combine(backupDir, name + ".orig");

                        if (hadOrig && File.Exists(origBackup))
                        {
                            File.Copy(origBackup, targetFile, true);
                            logger($"[GERİ YÜKLENDİ] Orijinal '{name}' dosyası geri yüklendi.", LogLevel.Success);
                        }
                        else if (File.Exists(targetFile))
                        {
                            File.Delete(targetFile);
                            logger($"[KALDIRILDI] DSOAL '{name}' dosyası oyun klasöründen silindi.", LogLevel.Info);
                        }
                    }
                }

                Directory.Delete(backupDir, true);
                logger($"[BAŞARILI] '{gameDir}' klasöründeki DSOAL kurulumu tamamen geri alındı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] DSOAL geri alınırken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        public static void ShowDsoalAboutDialog(IWin32Window owner)
        {
            string aboutText =
                "DSOAL (DirectSound3D to OpenAL Soft Wrapper) Hakkında\r\n" +
                "========================================================\r\n\r\n" +
                "• Amaç: Windows Vista ile kaldırılan donanımsal DirectSound3D hızlandırmasını ve EAX çevresel ses efektlerini " +
                "OpenAL Soft HRTF / EAX emülasyonu üzerinden yeniden etkinleştirir.\r\n\r\n" +
                "• Güvenli Uygulama-Yerel Mimari: DSOAL yalnızca seçtiğiniz oyunun kendi klasörüne (dsound.dll, dsoal-aldrv.dll ve soft_oal.dll) " +
                "kopyalanır. Windows\\System32 veya SysWOW64 içindeki Microsoft DirectSound sistem dosyaları ASLA değiştirilmez.\r\n\r\n" +
                "• Uyumluluk Sınırı: Her eski oyun DSOAL ile uyumlu olmayabilir. Bir oyunda ses sorunu yaşarsanız 'Mevcut DSOAL Kurulumunu Geri Al' " +
                "butonuyla tek tıkla orijinal duruma dönebilirsiniz.\r\n\r\n" +
                "• Lisans: DSOAL ve OpenAL Soft, GNU Lesser General Public License v2.1 (LGPL-2.1) altında lisanslanmıştır. " +
                "Ayrıntılar için THIRD_PARTY_NOTICES.md dosyasına başvurabilirsiniz.";

            MessageBox.Show(
                owner,
                aboutText,
                "DSOAL — DirectSound3D / EAX Uyumluluğu Hakkında",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        public static bool IsProtectedSystemDirectory(string directoryPath)
        {
            if (string.IsNullOrEmpty(directoryPath)) return true;

            try
            {
                string full = Path.GetFullPath(directoryPath).TrimEnd('\\', '/');
                string winDir = (Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS").TrimEnd('\\', '/');
                string sys32 = Path.Combine(winDir, "System32");
                string sysWow64 = Path.Combine(winDir, "SysWOW64");

                if (full.Equals(winDir, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(sys32, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(sysWow64, StringComparison.OrdinalIgnoreCase) ||
                    full.StartsWith(sys32 + "\\", StringComparison.OrdinalIgnoreCase) ||
                    full.StartsWith(sysWow64 + "\\", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                return true;
            }

            return false;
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
                    if (fs.Length < 64)
                    {
                        error = "Dosya çok küçük.";
                        return false;
                    }
                    if (br.ReadUInt16() != 0x5A4D)
                    {
                        error = "MZ imzası bulunamadı.";
                        return false;
                    }
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peOffset = br.ReadInt32();
                    if (peOffset <= 0 || peOffset + 6 > fs.Length)
                    {
                        error = "Geçersiz PE ofseti.";
                        return false;
                    }
                    fs.Seek(peOffset, SeekOrigin.Begin);
                    if (br.ReadUInt32() != 0x00004550)
                    {
                        error = "PE başlığı bulunamadı.";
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
