using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class PackageValidationResult
    {
        public PackageStatus Status { get; set; }
        public string Message { get; set; }
        public string ResolvedFilePath { get; set; }
        public string ComputedSha256 { get; set; }
        public string SignerSubject { get; set; }
        public bool IsPendingSystemReboot { get; set; }
    }

    public class PackageConfirmationInfo
    {
        public string PackageName { get; set; }
        public string Version { get; set; }
        public string TargetOs { get; set; }
        public string Architecture { get; set; }
        public string ChangeSummary { get; set; }
        public bool RequiresRestart { get; set; }
        public bool BackupAvailable { get; set; }
        public bool IsReversible { get; set; }
    }

    /// <summary>
    /// Centralized offline package validator, Authenticode & SHA256Managed verifier,
    /// user confirmation dialog presenter, and safe child process installer.
    /// </summary>
    public static class PackageInstaller
    {
        #region WinVerifyTrust Authenticode P/Invoke (Windows XP / Vista Compatible)

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
        }

        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
            new Guid("{00AAC56B-CD44-11d0-8CC2-00C04FC295EE}");

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(
            [In] IntPtr hwnd,
            [In][MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID,
            [In] ref WINTRUST_DATA pWVTData);

        #endregion

        /// <summary>
        /// Computes a file's SHA-256 hash using SHA256Managed (.NET 2.0/3.5/4.x compatible, FIPS-independent).
        /// </summary>
        public static string ComputeSha256Managed(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = new SHA256Managed())
            {
                byte[] hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("X2"));
                }
                return sb.ToString();
            }
        }

        /// <summary>
        /// Verifies whether a binary carries a valid Authenticode signature and extracts its signer subject.
        /// </summary>
        public static bool VerifyAuthenticodeSignature(string filePath, out string signerSubject, out string errorDetail)
        {
            signerSubject = null;
            errorDetail = null;

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                errorDetail = "Dosya mevcut değil.";
                return false;
            }

            try
            {
                X509Certificate cert = X509Certificate.CreateFromSignedFile(filePath);
                if (cert == null || string.IsNullOrEmpty(cert.Subject))
                {
                    errorDetail = "Dosyada gömülü X.509 Authenticode imzası bulunamadı.";
                    return false;
                }
                signerSubject = cert.Subject;
            }
            catch (Exception ex)
            {
                errorDetail = "Authenticode sertifikası okunamadı: " + ex.Message;
                return false;
            }

            // Also run WinVerifyTrust with WTD_UI_NONE (2) and WTD_REVOKE_NONE (0) for offline XP/Vista environments
            try
            {
                var fileInfo = new WINTRUST_FILE_INFO
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                    pcwszFilePath = filePath,
                    hFile = IntPtr.Zero,
                    pgKnownSubject = IntPtr.Zero
                };

                IntPtr pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
                try
                {
                    Marshal.StructureToPtr(fileInfo, pFileInfo, false);

                    var wvtData = new WINTRUST_DATA
                    {
                        cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                        pPolicyCallbackData = IntPtr.Zero,
                        pSIPClientData = IntPtr.Zero,
                        dwUIChoice = 2, // WTD_UI_NONE
                        fdwRevocationChecks = 0, // WTD_REVOKE_NONE (offline-safe)
                        dwUnionChoice = 1, // WTD_CHOICE_FILE
                        pFile = pFileInfo,
                        dwStateAction = 0, // WTD_STATEACTION_IGNORE
                        hWVTStateData = IntPtr.Zero,
                        pwszURLReference = IntPtr.Zero,
                        dwProvFlags = 0x00000010, // WTD_CACHE_ONLY_URL_RETRIEVAL
                        dwUIContext = 0
                    };

                    int status = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wvtData);
                    // 0 = ERROR_SUCCESS. On unpatched XP without new root certs, CERT_E_UNTRUSTEDROOT (0x800B0109) or
                    // CERT_E_CHAINING (0x800B010A) can occur before root cert update, while TRUST_E_NOSIGNATURE (0x800B0100)
                    // or TRUST_E_BAD_DIGEST (0x80096010) indicates a corrupt/unsigned file.
                    if (status == unchecked((int)0x800B0100) || status == unchecked((int)0x80096010))
                    {
                        errorDetail = $"Dijital imza bütünlük kontrolü başarısız (WinVerifyTrust: 0x{status:X8}).";
                        return false;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(pFileInfo);
                }
            }
            catch
            {
                // If wintrust P/Invoke is unavailable, rely on X509Certificate.CreateFromSignedFile check above
            }

            return true;
        }

        /// <summary>
        /// Checks whether Windows currently has a pending reboot from a prior update or file rename operation.
        /// </summary>
        public static bool IsSystemRebootPending()
        {
            try
            {
                using (var sm = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager", false))
                {
                    if (sm != null)
                    {
                        string[] pendingOps = sm.GetValue("PendingFileRenameOperations") as string[];
                        if (pendingOps != null && pendingOps.Length > 0)
                            return true;
                    }
                }

                using (var wu = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired", false))
                {
                    if (wu != null)
                        return true;
                }

                using (var cbs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending", false))
                {
                    if (cbs != null)
                        return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// Detects the 3-letter Windows language code (e.g. ENU, TRK, DEU) of the running operating system.
        /// </summary>
        public static string GetSystemThreeLetterLanguageCode()
        {
            try
            {
                CultureInfo ci = CultureInfo.InstalledUICulture;
                if (ci != null && !string.IsNullOrEmpty(ci.ThreeLetterWindowsLanguageName))
                {
                    return ci.ThreeLetterWindowsLanguageName.ToUpperInvariant();
                }
            }
            catch { }

            return "ENU";
        }

        /// <summary>
        /// Performs the 10-step pre-installation validation required by Section 2.2.
        /// Never treats an empty SHA-256 hash as valid.
        /// </summary>
        public static PackageValidationResult ValidatePackage(
            PackageManifestEntry entry,
            BrowserInstaller.SystemSpecs specs,
            Func<bool> customAlreadyInstalledCheck = null)
        {
            var result = new PackageValidationResult
            {
                Status = PackageStatus.InstallationFailed,
                IsPendingSystemReboot = IsSystemRebootPending()
            };

            if (entry == null)
            {
                result.Message = "Paket manifest tanımı bulunamadı.";
                return result;
            }

            if (specs == null)
            {
                specs = BrowserInstaller.InspectSystem();
            }

            // 1. Check if component is already installed
            if (customAlreadyInstalledCheck != null)
            {
                try
                {
                    if (customAlreadyInstalledCheck())
                    {
                        result.Status = PackageStatus.AlreadyInstalled;
                        result.Message = $"'{entry.Name}' bileşeni sistemde zaten kurulu.";
                        return result;
                    }
                }
                catch { }
            }

            // 2. Validate Operating System compatibility
            if (!IsOsCompatible(entry.SupportedOs, specs.OsKind))
            {
                result.Status = PackageStatus.UnsupportedOperatingSystem;
                result.Message = $"Bu paket yalnızca '{entry.SupportedOs}' işletim sistemlerini destekler (Mevcut: {specs.OsName}).";
                return result;
            }

            // 3. Validate Service Pack compatibility
            if (specs.ServicePackMajor < entry.MinServicePack || specs.ServicePackMajor > entry.MaxServicePack)
            {
                result.Status = PackageStatus.UnsupportedOperatingSystem;
                result.Message = $"Bu paket Service Pack {entry.MinServicePack} gerektirir (Mevcut: {specs.ServicePack}).";
                return result;
            }

            // 4. Validate CPU Architecture
            if (!IsArchitectureCompatible(entry.Architecture, specs.Is64Bit))
            {
                result.Status = PackageStatus.UnsupportedArchitecture;
                result.Message = $"Paket mimarisi ({entry.Architecture}) mevcut işletim sistemi mimarisi ({(specs.Is64Bit ? "x64" : "x86")}) ile uyumsuz.";
                return result;
            }

            // 5. Validate Language compatibility where relevant
            if (!string.IsNullOrEmpty(entry.Language) &&
                !entry.Language.Equals("Any", StringComparison.OrdinalIgnoreCase))
            {
                string sysLang = GetSystemThreeLetterLanguageCode();
                if (!entry.Language.Equals(sysLang, StringComparison.OrdinalIgnoreCase))
                {
                    result.Status = PackageStatus.UnsupportedLanguage;
                    result.Message = $"Paket dili ({entry.Language}) mevcut sistem kurulum dili ({sysLang}) ile eşleşmiyor.";
                    return result;
                }
            }

            // 6. Verify local package file exists
            string resolvedPath = ProcessRunner.ResolveToolPath(entry.RelativePath);
            if (string.IsNullOrEmpty(resolvedPath) && !string.IsNullOrEmpty(entry.FileName))
            {
                resolvedPath = ProcessRunner.ResolveToolPath(entry.FileName);
            }

            if (string.IsNullOrEmpty(resolvedPath) || !File.Exists(resolvedPath))
            {
                result.Status = PackageStatus.PackageMissing;
                result.Message = $"Yerel kurulum paketi bulunamadı: 'tools\\{entry.RelativePath}' (Beklenen dosya: {entry.FileName}, Mimari: {entry.Architecture}).";
                return result;
            }

            result.ResolvedFilePath = resolvedPath;

            // 7. Verify file size is plausible
            var fileInfo = new FileInfo(resolvedPath);
            if (fileInfo.Length < Math.Max(64L, entry.MinFileSizeBytes))
            {
                result.Status = PackageStatus.InvalidChecksum;
                result.Message = $"Paket dosya boyutu ({fileInfo.Length:N0} bayt) beklenen minimum boyuttan ({entry.MinFileSizeBytes:N0} bayt) küçük veya bozuk.";
                return result;
            }

            // 8. Validate PE binary architecture if installer is an EXE
            if (entry.InstallerType == PackageInstallerType.Exe)
            {
                ushort peMachine;
                string peError;
                if (!ProcessRunner.ValidatePeBinaryArchitecture(resolvedPath, false, out peMachine, out peError))
                {
                    result.Status = PackageStatus.UnsupportedArchitecture;
                    result.Message = $"PE başlık doğrulaması başarısız: {peError}";
                    return result;
                }

                if (entry.Architecture.Equals("x64", StringComparison.OrdinalIgnoreCase) &&
                    peMachine != ProcessRunner.IMAGE_FILE_MACHINE_AMD64)
                {
                    result.Status = PackageStatus.UnsupportedArchitecture;
                    result.Message = "64-bit (x64) olarak tanımlanan paket aslında 64-bit PE başlığına sahip değil.";
                    return result;
                }
                if (entry.Architecture.Equals("x86", StringComparison.OrdinalIgnoreCase) &&
                    peMachine != ProcessRunner.IMAGE_FILE_MACHINE_I386)
                {
                    result.Status = PackageStatus.UnsupportedArchitecture;
                    result.Message = "32-bit (x86) olarak tanımlanan paket 32-bit PE başlığına sahip değil.";
                    return result;
                }
            }

            // 9. Verify SHA-256 against trusted manifest (Empty hash is NEVER treated as valid!)
            string actualSha256 = ComputeSha256Managed(resolvedPath);
            result.ComputedSha256 = actualSha256;

            if (string.IsNullOrEmpty(entry.Sha256) || entry.Sha256.Trim().Length != 64)
            {
                result.Status = PackageStatus.InvalidChecksum;
                result.Message =
                    $"'{entry.FileName}' dosyası bulundu ancak 'tools\\packages\\Packages.xml' içinde doğrulanmış SHA-256 özeti tanımlanmamış. " +
                    $"Dosyanın hesaplanan SHA-256 değeri: {actualSha256}. Güvenlik politikası gereği SHA-256 özeti doğrulanmamış paketler çalıştırılmaz.";
                return result;
            }

            if (!string.Equals(actualSha256, entry.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                result.Status = PackageStatus.InvalidChecksum;
                result.Message =
                    $"SHA-256 bütünlük doğrulaması başarısız! Beklenen: {entry.Sha256.Trim()}, Hesaplanan: {actualSha256}.";
                return result;
            }

            // 10. Verify Authenticode signature when required
            if (entry.SignatureRequired)
            {
                string signer;
                string sigErr;
                if (!VerifyAuthenticodeSignature(resolvedPath, out signer, out sigErr))
                {
                    result.Status = PackageStatus.InvalidSignature;
                    result.Message = $"Dijital imza doğrulaması başarısız ({entry.FileName}): {sigErr}";
                    return result;
                }
                result.SignerSubject = signer;
            }

            result.Status = PackageStatus.ReadyToInstall;
            result.Message = $"Paket doğrulandı ({entry.FileName}, SHA-256: {actualSha256.Substring(0, 12)}...). Kuruluma hazır.";
            return result;
        }

        private static bool IsOsCompatible(string supportedOsCsv, WindowsOsKind currentOs)
        {
            if (string.IsNullOrEmpty(supportedOsCsv) ||
                supportedOsCsv.Equals("Any", StringComparison.OrdinalIgnoreCase))
                return true;

            string[] tokens = supportedOsCsv.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                string t = token.Trim();
                if (t.Equals("WindowsXP", StringComparison.OrdinalIgnoreCase) && currentOs == WindowsOsKind.WindowsXP)
                    return true;
                if (t.Equals("WindowsVista", StringComparison.OrdinalIgnoreCase) && currentOs == WindowsOsKind.WindowsVista)
                    return true;
            }
            return false;
        }

        private static bool IsArchitectureCompatible(string requiredArch, bool is64BitOs)
        {
            if (string.IsNullOrEmpty(requiredArch) ||
                requiredArch.Equals("Any", StringComparison.OrdinalIgnoreCase))
                return true;

            if (requiredArch.Equals("x86", StringComparison.OrdinalIgnoreCase))
                return !is64BitOs;

            if (requiredArch.Equals("x64", StringComparison.OrdinalIgnoreCase))
                return is64BitOs;

            return false;
        }

        /// <summary>
        /// Displays a structured confirmation dialog on the UI thread before executing any system-modifying package or tweak.
        /// </summary>
        public static bool ConfirmSystemOperation(Control uiControl, PackageConfirmationInfo info)
        {
            if (info == null) return false;

            if (uiControl != null && uiControl.InvokeRequired)
            {
                return (bool)uiControl.Invoke(new Func<Control, PackageConfirmationInfo, bool>(ConfirmSystemOperation), uiControl, info);
            }

            var sb = new StringBuilder();
            sb.AppendLine($"Paket / İşlem: {info.PackageName}");
            if (!string.IsNullOrEmpty(info.Version))
                sb.AppendLine($"Sürüm: {info.Version}");
            if (!string.IsNullOrEmpty(info.TargetOs))
                sb.AppendLine($"Hedef İşletim Sistemi: {info.TargetOs}");
            if (!string.IsNullOrEmpty(info.Architecture))
                sb.AppendLine($"Mimari: {info.Architecture}");
            sb.AppendLine();
            sb.AppendLine("Yapılacak Değişiklik:");
            sb.AppendLine(info.ChangeSummary);
            sb.AppendLine();
            sb.AppendLine($"Yeniden Başlatma Gereksinimi: {(info.RequiresRestart ? "Evet (Kurulum sonrasında sistemi yeniden başlatmanız gerekebilir)" : "Hayır")}");
            sb.AppendLine($"Yedekleme Durumu: {(info.BackupAvailable ? "Mevcut yapılandırma tools\\backups\\ dizinine yedeklenecek" : "Sistem güncellemesi (Kaldırma işlemi Denetim Masası'na bağlıdır)")}");
            if (!info.IsReversible)
            {
                sb.AppendLine("Not: Bu sistem güncellemesi veya kurulum paketi otomatik olarak geri alınamaz.");
            }
            sb.AppendLine();
            sb.Append("Kurulumu başlatmak istiyor musunuz? (Evet = Kurulumu Başlat, Hayır = Vazgeç)");

            DialogResult dr = MessageBox.Show(
                uiControl,
                sb.ToString(),
                "LegacyLeon — Kurulum & Değişiklik Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1);

            return dr == DialogResult.Yes;
        }

        /// <summary>
        /// Executes a validated package entry using ProcessStartInfo with proper quoting and exit code handling.
        /// Explicitly handles exit code 3010 as RebootRequired and never automatically reboots the computer.
        /// </summary>
        public static PackageStatus ExecuteValidatedPackage(
            PackageManifestEntry entry,
            PackageValidationResult validation,
            string customArguments,
            Action<string, LogLevel> logger,
            Action<int> progressCallback = null)
        {
            if (logger == null) logger = (m, l) => { };

            if (entry == null || validation == null || validation.Status != PackageStatus.ReadyToInstall)
            {
                logger($"[HATA] Paket doğrulanmadığı için kurulum reddedildi: {(validation != null ? validation.Message : "Bilinmeyen durum")}", LogLevel.Error);
                return validation != null ? validation.Status : PackageStatus.InstallationFailed;
            }

            if (!ProcessRunner.RequireAdministrator(entry.Name, logger))
            {
                return PackageStatus.InstallationFailed;
            }

            if (validation.IsPendingSystemReboot)
            {
                logger("[UYARI] Sistemde önceki bir işlemden bekleyen yeniden başlatma (Pending Reboot) tespit edildi. Kurulum sonrasında sistemi yeniden başlatmanız önerilir.", LogLevel.Warning);
            }

            string filePath = validation.ResolvedFilePath;
            string argsToUse = customArguments != null ? customArguments : (entry.Arguments ?? string.Empty);

            string exeToRun = filePath;
            string finalArguments = argsToUse;

            if (entry.InstallerType == PackageInstallerType.Msi)
            {
                exeToRun = "msiexec.exe";
                finalArguments = $"/i \"{filePath}\" {argsToUse}".Trim();
            }
            else if (entry.InstallerType == PackageInstallerType.Msu)
            {
                exeToRun = "wusa.exe";
                finalArguments = $"\"{filePath}\" {argsToUse}".Trim();
            }

            logger($"[PAKET] '{entry.Name}' ({entry.Version}) başlatılıyor...", LogLevel.Info);
            logger($"[DOĞRULAMA] Dosya: {Path.GetFileName(filePath)} | SHA-256: {validation.ComputedSha256}", LogLevel.Info);
            if (!string.IsNullOrEmpty(validation.SignerSubject))
            {
                logger($"[İMZA] Authenticode İmzacı: {validation.SignerSubject}", LogLevel.Info);
            }

            progressCallback?.Invoke(25);

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exeToRun,
                    Arguments = finalArguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = string.IsNullOrEmpty(finalArguments) ? false : true,
                    WorkingDirectory = Path.GetDirectoryName(filePath)
                };

                using (var process = new Process())
                {
                    process.StartInfo = psi;
                    process.OutputDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrEmpty(e.Data))
                            logger($"[ÇIKTI] {e.Data}", LogLevel.Info);
                    };
                    process.ErrorDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrEmpty(e.Data))
                            logger($"[STDERR] {e.Data}", LogLevel.Warning);
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();

                    int exitCode = process.ExitCode;
                    progressCallback?.Invoke(100);

                    // 3010 = ERROR_SUCCESS_REBOOT_REQUIRED, 1641 = ERROR_SUCCESS_REBOOT_INITIATED
                    if (exitCode == 3010 || exitCode == 1641)
                    {
                        logger($"[YENİDEN BAŞLATMA GEREKLİ] '{entry.Name}' başarıyla kuruldu (Çıkış Kodu: {exitCode}). Değişikliklerin tamamlanması için bilgisayarınızı yeniden başlatın.", LogLevel.Success);
                        return PackageStatus.RebootRequired;
                    }

                    // 2359302 (0x00240006) = WU_S_ALREADY_INSTALLED from wusa.exe
                    if (exitCode == 2359302)
                    {
                        logger($"[BİLGİ] '{entry.Name}' güncellemesi sistemde zaten kurulu (Çıkış Kodu: {exitCode}).", LogLevel.Success);
                        return PackageStatus.AlreadyInstalled;
                    }

                    bool isExpectedSuccess = false;
                    if (entry.ExpectedExitCodes != null)
                    {
                        foreach (int code in entry.ExpectedExitCodes)
                        {
                            if (code == exitCode)
                            {
                                isExpectedSuccess = true;
                                break;
                            }
                        }
                    }

                    if (exitCode == 0 || isExpectedSuccess)
                    {
                        if (entry.RequiresReboot)
                        {
                            logger($"[BAŞARILI] '{entry.Name}' kurulumu tamamlandı (Çıkış Kodu: {exitCode}). Bu paket sistemin yeniden başlatılmasını gerektirir.", LogLevel.Success);
                            return PackageStatus.RebootRequired;
                        }

                        logger($"[BAŞARILI] '{entry.Name}' kurulumu başarıyla tamamlandı (Çıkış Kodu: {exitCode}).", LogLevel.Success);
                        return PackageStatus.InstallationSucceeded;
                    }

                    logger($"[HATA] '{entry.Name}' kurulumu başarısız oldu (Çıkış Kodu: {exitCode}).", LogLevel.Error);
                    progressCallback?.Invoke(0);
                    return PackageStatus.InstallationFailed;
                }
            }
            catch (Exception ex)
            {
                logger($"[HATA] '{entry.Name}' çalıştırılırken istisna oluştu: {ex.Message}", LogLevel.Error);
                progressCallback?.Invoke(0);
                return PackageStatus.InstallationFailed;
            }
        }

        public static void OpenOfficialDownloadUrl(PackageManifestEntry entry, Action<string, LogLevel> logger)
        {
            if (entry == null || string.IsNullOrEmpty(entry.OfficialSourceUrl))
            {
                logger?.Invoke("[UYARI] Bu paket için resmi indirme bağlantısı tanımlanmamış.", LogLevel.Warning);
                return;
            }

            try
            {
                Process.Start(entry.OfficialSourceUrl);
                logger?.Invoke($"[BAĞLANTI] Resmi kaynak sayfası açıldı: {entry.OfficialSourceUrl}", LogLevel.Info);
            }
            catch (Exception ex)
            {
                logger?.Invoke($"[HATA] Bağlantı açılamadı ({entry.OfficialSourceUrl}): {ex.Message}", LogLevel.Error);
            }
        }
    }
}
