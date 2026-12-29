using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace LegacyLeon.Modules
{
    public enum LogLevel
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>
    /// Thread-safe process execution manager, privilege validator, integrity verifier,
    /// and registry backup helper for legacy Windows environments.
    /// </summary>
    public static class ProcessRunner
    {
        public static string ToolsDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools");
        public static string BackupsDirectory => Path.Combine(ToolsDirectory, "backups");

        public const ushort IMAGE_FILE_MACHINE_I386 = 0x014c;
        public const ushort IMAGE_FILE_MACHINE_AMD64 = 0x8664;

        /// <summary>
        /// Checks whether the current process is executing with elevated Administrator privileges.
        /// </summary>
        public static bool IsAdministrator()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    if (identity == null) return false;
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Logs a standard error if Administrator privileges are missing.
        /// </summary>
        public static bool RequireAdministrator(string operationName, Action<string, LogLevel> logger)
        {
            if (IsAdministrator())
                return true;

            logger?.Invoke(
                $"[HATA] '{operationName}' işlemi Yönetici (Administrator) yetkisi gerektirir. Lütfen LegacyLeon'u yönetici olarak yeniden başlatın.",
                LogLevel.Error);
            return false;
        }

        /// <summary>
        /// Computes the SHA-256 hash of a file for integrity auditing.
        /// </summary>
        public static string ComputeFileSha256(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha256 = new SHA256Managed())
            {
                byte[] hash = sha256.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("X2"));
                }
                return sb.ToString();
            }
        }

        /// <summary>
        /// Inspects a Portable Executable (.exe / .dll / .sys) header to verify its validity
        /// and CPU architecture compatibility with the running operating system.
        /// </summary>
        public static bool ValidatePeBinaryArchitecture(
            string filePath,
            bool isKernelDriver,
            out ushort machineType,
            out string errorMessage)
        {
            machineType = 0;
            errorMessage = null;

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                errorMessage = "Dosya bulunamadı.";
                return false;
            }

            try
            {
                var info = new FileInfo(filePath);
                if (info.Length < 64)
                {
                    errorMessage = "Dosya boyutu geçerli bir çalıştırılabilir ikili (PE) için çok küçük.";
                    return false;
                }

                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var br = new BinaryReader(fs))
                {
                    ushort mz = br.ReadUInt16();
                    if (mz != 0x5A4D) // "MZ"
                    {
                        errorMessage = "Geçerli bir MZ/PE başlığı bulunamadı.";
                        return false;
                    }

                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peOffset = br.ReadInt32();
                    if (peOffset <= 0 || peOffset + 6 > fs.Length)
                    {
                        errorMessage = "PE başlık ofseti bozuk veya geçersiz.";
                        return false;
                    }

                    fs.Seek(peOffset, SeekOrigin.Begin);
                    uint peSig = br.ReadUInt32();
                    if (peSig != 0x00004550) // "PE\0\0"
                    {
                        errorMessage = "PE imzası doğrulanamadı.";
                        return false;
                    }

                    machineType = br.ReadUInt16();
                }

                var specs = BrowserInstaller.InspectSystem();
                if (!specs.Is64Bit && machineType == IMAGE_FILE_MACHINE_AMD64)
                {
                    errorMessage = "64-bit (x64) ikili dosya 32-bit (x86) işletim sisteminde çalıştırılamaz.";
                    return false;
                }

                if (isKernelDriver)
                {
                    if (specs.Is64Bit && machineType != IMAGE_FILE_MACHINE_AMD64)
                    {
                        errorMessage = "64-bit işletim sistemine 32-bit çekirdek sürücüsü (.sys) yüklenemez.";
                        return false;
                    }
                    if (!specs.Is64Bit && machineType != IMAGE_FILE_MACHINE_I386)
                    {
                        errorMessage = "32-bit işletim sistemine yalnızca 32-bit (x86) çekirdek sürücüsü (.sys) yüklenebilir.";
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = "İkili dosya doğrulama hatası: " + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Exports a registry key backup to tools\backups\ using reg.exe before system modifications.
        /// </summary>
        public static bool BackupRegistryKey(string fullKeyPath, string backupPrefix, Action<string, LogLevel> logger)
        {
            if (string.IsNullOrEmpty(fullKeyPath)) return false;

            try
            {
                if (!Directory.Exists(BackupsDirectory))
                {
                    Directory.CreateDirectory(BackupsDirectory);
                }

                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string safeName = backupPrefix.Replace("\\", "_").Replace("/", "_").Replace(" ", "_");
                string backupFile = Path.Combine(BackupsDirectory, $"{safeName}_{timestamp}.reg");

                // Windows XP reg.exe (v3.0) does not support /y; delete any existing target first.
                if (File.Exists(backupFile))
                {
                    File.Delete(backupFile);
                }

                var psi = new ProcessStartInfo
                {
                    FileName = "reg.exe",
                    Arguments = $"export \"{fullKeyPath}\" \"{backupFile}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                    CreateNoWindow = true
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return false;
                    bool exited = proc.WaitForExit(10000);
                    if (!exited)
                    {
                        try { if (!proc.HasExited) proc.Kill(); } catch { }
                        logger?.Invoke($"[UYARI] Kayıt defteri yedeği zaman aşımına uğradı ({fullKeyPath}).", LogLevel.Warning);
                        return false;
                    }
                    if (proc.ExitCode == 0 && File.Exists(backupFile))
                    {
                        logger?.Invoke($"[YEDEK] Kayıt defteri yedeği alındı: {backupFile}", LogLevel.Info);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Invoke($"[UYARI] Kayıt defteri yedeği alınamadı ({fullKeyPath}): {ex.Message}", LogLevel.Warning);
            }

            return false;
        }

        /// <summary>
        /// Locates a tool binary relative to the application base or tools directory.
        /// </summary>
        public static string ResolveToolPath(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;

            // Direct path check
            if (File.Exists(relativePath)) return Path.GetFullPath(relativePath);

            // App root check
            string appRootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
            if (File.Exists(appRootPath)) return appRootPath;

            // Tools directory check
            string toolsPath = Path.Combine(ToolsDirectory, relativePath);
            if (File.Exists(toolsPath)) return toolsPath;

            // Strip leading "tools\" if present and check again
            if (relativePath.StartsWith("tools\\", StringComparison.OrdinalIgnoreCase) ||
                relativePath.StartsWith("tools/", StringComparison.OrdinalIgnoreCase))
            {
                string stripped = relativePath.Substring(6);
                string strippedToolsPath = Path.Combine(ToolsDirectory, stripped);
                if (File.Exists(strippedToolsPath)) return strippedToolsPath;
            }

            return null;
        }

        /// <summary>
        /// Executes a helper tool or installer synchronously on the caller's worker thread with real-time log streaming.
        /// </summary>
        public static bool ExecuteTool(
            string relativePath,
            string arguments,
            string operationName,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null,
            int timeoutMs = 900000)
        {
            if (logger == null) logger = (m, l) => { };

            logger($"[BAŞLAT] {operationName}...", LogLevel.Info);

            string fullPath = ResolveToolPath(relativePath);

            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
            {
                logger($"[EKSİK] Hedef paket bulunamadı: '{relativePath}'.", LogLevel.Warning);
                logger($"Lütfen çevrimdışı kurulum dosyasını '{ToolsDirectory}' dizinine yerleştirin.", LogLevel.Info);
                progressCallback?.Invoke(0);
                return false;
            }

            try
            {
                var fileInfo = new FileInfo(fullPath);
                if (fileInfo.Length == 0)
                {
                    logger($"[HATA] Hedef dosya bozuk veya 0 bayt: '{fullPath}'. İşlem iptal edildi.", LogLevel.Error);
                    progressCallback?.Invoke(0);
                    return false;
                }

                string ext = Path.GetExtension(fullPath).ToLowerInvariant();
                if (ext == ".exe")
                {
                    ushort machine;
                    string peError;
                    if (!ValidatePeBinaryArchitecture(fullPath, false, out machine, out peError))
                    {
                        logger($"[HATA] '{Path.GetFileName(fullPath)}' doğrulanamadı: {peError}", LogLevel.Error);
                        progressCallback?.Invoke(0);
                        return false;
                    }
                }

                string sha256 = ComputeFileSha256(fullPath);
                if (!string.IsNullOrEmpty(sha256))
                {
                    logger($"[BÜTÜNLÜK] {Path.GetFileName(fullPath)} ({fileInfo.Length:N0} bayt) SHA-256: {sha256}", LogLevel.Info);
                }

                logger($"Çalıştırılıyor: {Path.GetFileName(fullPath)} {arguments}".Trim(), LogLevel.Info);
                progressCallback?.Invoke(25);

                var psi = new ProcessStartInfo
                {
                    FileName = fullPath,
                    Arguments = arguments ?? string.Empty,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(fullPath)
                };

                using (var process = new Process())
                {
                    process.StartInfo = psi;

                    process.OutputDataReceived += (sender, args) =>
                    {
                        if (!string.IsNullOrEmpty(args.Data))
                        {
                            logger($"[ÇIKTI] {args.Data}", LogLevel.Info);
                        }
                    };

                    process.ErrorDataReceived += (sender, args) =>
                    {
                        if (!string.IsNullOrEmpty(args.Data))
                        {
                            logger($"[STDERR] {args.Data}", LogLevel.Warning);
                        }
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    // Wait for process completion with timeout (default 15 min) so hung installers cannot lock the UI
                    bool exited = process.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        try { if (!process.HasExited) process.Kill(); } catch { }
                        logger($"[HATA] {operationName} zaman aşımına uğradı ({timeoutMs / 60000} dk) ve sonlandırıldı.", LogLevel.Error);
                        progressCallback?.Invoke(0);
                        return false;
                    }
                    process.WaitForExit();

                    int exitCode = process.ExitCode;

                    // Common installer success codes: 0 (OK), 3010 (Reboot required but installed), 1641 (Success, reboot initiated)
                    if (exitCode == 0 || exitCode == 3010 || exitCode == 1641)
                    {
                        progressCallback?.Invoke(100);
                        if (exitCode == 3010 || exitCode == 1641)
                        {
                            logger($"[BAŞARILI] {operationName} tamamlandı (Kod: {exitCode} - Sistemin yeniden başlatılması önerilir).", LogLevel.Success);
                        }
                        else
                        {
                            logger($"[BAŞARILI] {operationName} başarıyla tamamlandı (Çıkış Kodu: 0).", LogLevel.Success);
                        }
                        return true;
                    }
                    else
                    {
                        logger($"[HATA] {operationName} başarısız oldu (Çıkış Kodu: {exitCode}).", LogLevel.Error);
                        progressCallback?.Invoke(0);
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                logger($"[HATA] {operationName} yürütülürken istisna oluştu: {ex.Message}", LogLevel.Error);
                progressCallback?.Invoke(0);
                return false;
            }
        }

        /// <summary>
        /// Executes a Windows system command or shell binary (cmd.exe, rundll32.exe, sc.exe, reg.exe) silently.
        /// </summary>
        public static bool ExecuteSystemCommand(
            string binaryName,
            string arguments,
            string operationName,
            Action<string, LogLevel> logger,
            int timeoutMs = 120000)
        {
            if (logger == null) logger = (m, l) => { };

            try
            {
                logger($"[KOMUT] {operationName}: {binaryName} {arguments}".Trim(), LogLevel.Info);

                var psi = new ProcessStartInfo
                {
                    FileName = binaryName,
                    Arguments = arguments ?? string.Empty,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var process = new Process())
                {
                    process.StartInfo = psi;
                    process.OutputDataReceived += (sender, args) =>
                    {
                        if (!string.IsNullOrEmpty(args.Data))
                        {
                            logger($"[SİSTEM] {args.Data}", LogLevel.Info);
                        }
                    };
                    process.ErrorDataReceived += (sender, args) =>
                    {
                        if (!string.IsNullOrEmpty(args.Data))
                        {
                            logger($"[SİSTEM-UYARI] {args.Data}", LogLevel.Warning);
                        }
                    };

                    if (!process.Start())
                    {
                        logger($"[HATA] {binaryName} süreci başlatılamadı.", LogLevel.Error);
                        return false;
                    }

                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    bool exited = process.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        try { if (!process.HasExited) process.Kill(); } catch { }
                        logger($"[HATA] {operationName} zaman aşımına uğradı ({timeoutMs} ms).", LogLevel.Error);
                        return false;
                    }

                    // Ensure async stdout/stderr callbacks complete
                    process.WaitForExit();

                    if (process.ExitCode == 0)
                    {
                        logger($"[BAŞARILI] {operationName} tamamlandı.", LogLevel.Success);
                        return true;
                    }
                    else
                    {
                        logger($"[HATA] {operationName} hata kodu ile sonlandı: {process.ExitCode}.", LogLevel.Error);
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                logger($"[HATA] {binaryName} çalıştırılırken istisna oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }
    }
}
