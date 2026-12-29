using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;
using LegacyLeon.Theme;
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
        public string SignatureWarning { get; set; }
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

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_REVOKE_WHOLECHAIN = 1;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const uint WTD_REVOCATION_CHECK_NONE = 0x00000010;
        private const uint WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT = 0x00000080;
        private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x00001000;

        private const int ERROR_SUCCESS = 0;
        private const int TRUST_E_NOSIGNATURE = unchecked((int)0x800B0100);
        private const int TRUST_E_EXPLICIT_DISTRUST = unchecked((int)0x800B0111);
        private const int TRUST_E_SUBJECT_NOT_TRUSTED = unchecked((int)0x800B0004);
        private const int TRUST_E_BAD_DIGEST = unchecked((int)0x80096010);
        private const int TRUST_E_CERT_SIGNATURE = unchecked((int)0x80096004);
        private const int CERT_E_EXPIRED = unchecked((int)0x800B0101);
        private const int CERT_E_UNTRUSTEDROOT = unchecked((int)0x800B0109);
        private const int CERT_E_CHAINING = unchecked((int)0x800B010A);
        private const int CERT_E_REVOKED = unchecked((int)0x800B010C);
        private const int CERT_E_UNTRUSTEDTESTROOT = unchecked((int)0x800B010D);
        private const int CERT_E_REVOCATION_FAILURE = unchecked((int)0x800B010E);
        private const int CRYPT_E_NO_REVOCATION_CHECK = unchecked((int)0x80092012);
        private const int CRYPT_E_REVOCATION_OFFLINE = unchecked((int)0x80092013);

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(
            [In] IntPtr hwnd,
            [In][MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID,
            [In] ref WINTRUST_DATA pWVTData);

        private static int RunWinVerifyTrust(string filePath, uint fdwRevocationChecks, uint dwProvFlags)
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };

            IntPtr pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
            var wvtData = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                pPolicyCallbackData = IntPtr.Zero,
                pSIPClientData = IntPtr.Zero,
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = fdwRevocationChecks,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = pFileInfo,
                dwStateAction = WTD_STATEACTION_VERIFY,
                hWVTStateData = IntPtr.Zero,
                pwszURLReference = IntPtr.Zero,
                dwProvFlags = dwProvFlags,
                dwUIContext = 0
            };

            try
            {
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);
                return WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wvtData);
            }
            finally
            {
                try
                {
                    wvtData.dwStateAction = WTD_STATEACTION_CLOSE;
                    WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wvtData);
                }
                catch { }
                Marshal.FreeHGlobal(pFileInfo);
            }
        }

        private static string DescribeWinVerifyTrustError(int status)
        {
            const string rootAndSha2Hint =
                " (İpucu: Önce Tab 1'den 'WindowsRoot.sst' içe aktarın ve işletim sisteminde SHA-2 kod imzalama güncellemesinin [Vista: KB4474419 / XP: KB968730-KB4471997] yüklü olduğunu kontrol edin.)";

            switch (status)
            {
                case TRUST_E_NOSIGNATURE:
                    return $"Dosyada geçerli bir Authenticode imzası yok (TRUST_E_NOSIGNATURE, 0x{status:X8}).{rootAndSha2Hint}";
                case TRUST_E_BAD_DIGEST:
                    return $"Dosya bütünlük özeti bozulmuş veya dosya değiştirilmiş (TRUST_E_BAD_DIGEST, 0x{status:X8}).";
                case TRUST_E_CERT_SIGNATURE:
                    return $"Sertifika imzası doğrulanamadı (TRUST_E_CERT_SIGNATURE, 0x{status:X8}).{rootAndSha2Hint}";
                case TRUST_E_EXPLICIT_DISTRUST:
                    return $"Yayıncı sertifikası sistem tarafından açıkça engellenmiş (TRUST_E_EXPLICIT_DISTRUST, 0x{status:X8}).";
                case TRUST_E_SUBJECT_NOT_TRUSTED:
                    return $"İmza sahibi sistem tarafından güvenilir kabul edilmiyor (TRUST_E_SUBJECT_NOT_TRUSTED, 0x{status:X8}).";
                case CERT_E_UNTRUSTEDROOT:
                    return $"Kök sertifika güvenilir değil veya kendinden imzalı (CERT_E_UNTRUSTEDROOT, 0x{status:X8}).{rootAndSha2Hint}";
                case CERT_E_UNTRUSTEDTESTROOT:
                    return $"Test kök sertifikası güvenilir değil (CERT_E_UNTRUSTEDTESTROOT, 0x{status:X8}).";
                case CERT_E_EXPIRED:
                    return $"İmza sertifikasının süresi dolmuş veya henüz geçerli değil (CERT_E_EXPIRED, 0x{status:X8}).";
                case CERT_E_REVOKED:
                    return $"İmza sertifikası yayıncı/CA tarafından iptal edilmiş (CERT_E_REVOKED, 0x{status:X8}).";
                case CERT_E_CHAINING:
                    return $"Sertifika güven zinciri kurulamadı (CERT_E_CHAINING, 0x{status:X8}).{rootAndSha2Hint}";
                default:
                    return $"WinVerifyTrust doğrulaması başarısız (0x{status:X8}).";
            }
        }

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
        /// Strictly verifies a binary's Authenticode signature and certificate chain via WinVerifyTrust.
        /// Rejects unsigned, tampered, self-signed, untrusted-root, expired, and revoked certificates (fail-closed).
        /// </summary>
        public static bool VerifyAuthenticodeSignature(string filePath, out string signerSubject, out string errorDetail)
        {
            bool revocationOfflineWarning;
            string warningDetail;
            return VerifyAuthenticodeSignature(filePath, out signerSubject, out errorDetail, out revocationOfflineWarning, out warningDetail);
        }

        /// <summary>
        /// Strictly verifies a binary's Authenticode signature and certificate chain via WinVerifyTrust.
        /// Pass 1 enforces full-chain verification with revocation checks. Only explicit revocation-unreachable
        /// errors fall back to Pass 2 (strict offline chain verification that still rejects untrusted roots,
        /// self-signed, expired, and tampered binaries) and report an explicit CRL-unverified warning.
        /// </summary>
        public static bool VerifyAuthenticodeSignature(
            string filePath,
            out string signerSubject,
            out string errorDetail,
            out bool revocationOfflineWarning,
            out string warningDetail)
        {
            return VerifyAuthenticodeSignature(
                filePath,
                out signerSubject,
                out errorDetail,
                out revocationOfflineWarning,
                out warningDetail,
                cacheOnlyRevocation: false);
        }

        /// <summary>
        /// Strictly verifies a binary's Authenticode signature and certificate chain via WinVerifyTrust.
        /// When cacheOnlyRevocation is true (passive UI scan), Pass 1 uses WTD_CACHE_ONLY_URL_RETRIEVAL
        /// to prevent long offline CRL timeouts; installation always runs with cacheOnlyRevocation=false.
        /// </summary>
        public static bool VerifyAuthenticodeSignature(
            string filePath,
            out string signerSubject,
            out string errorDetail,
            out bool revocationOfflineWarning,
            out string warningDetail,
            bool cacheOnlyRevocation)
        {
            signerSubject = null;
            errorDetail = null;
            revocationOfflineWarning = false;
            warningDetail = null;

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

            try
            {
                // Pass 1: Strict full-chain + revocation check (cache-only during passive startup scan)
                uint pass1Flags = WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT;
                if (cacheOnlyRevocation)
                {
                    pass1Flags |= WTD_CACHE_ONLY_URL_RETRIEVAL;
                }

                int status = RunWinVerifyTrust(filePath, WTD_REVOKE_WHOLECHAIN, pass1Flags);

                if (status == ERROR_SUCCESS)
                {
                    return true;
                }

                // Only revocation endpoint unreachability may fall back to offline chain verification.
                if (status == CERT_E_REVOCATION_FAILURE ||
                    status == CRYPT_E_REVOCATION_OFFLINE ||
                    status == CRYPT_E_NO_REVOCATION_CHECK)
                {
                    // Pass 2: Strict offline chain check (still rejects untrusted root, self-signed, expired, bad digest/sig)
                    int offlineStatus = RunWinVerifyTrust(
                        filePath,
                        WTD_REVOKE_NONE,
                        WTD_REVOCATION_CHECK_NONE | WTD_CACHE_ONLY_URL_RETRIEVAL);

                    if (offlineStatus == ERROR_SUCCESS)
                    {
                        revocationOfflineWarning = true;
                        warningDetail = "İmza zinciri geçerli, çevrimdışı olduğu için CRL doğrulanamadı.";
                        return true;
                    }

                    errorDetail = DescribeWinVerifyTrustError(offlineStatus);
                    return false;
                }

                errorDetail = DescribeWinVerifyTrustError(status);
                return false;
            }
            catch (Exception ex)
            {
                // Fail closed if WinVerifyTrust cannot be invoked
                errorDetail = "WinVerifyTrust çağrısı başarısız (güvenlik doğrulaması reddedildi): " + ex.Message;
                return false;
            }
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
        /// Detects the 3-letter Windows base installation language code (e.g. ENU, TRK, DEU).
        /// Reads HKLM\...\Nls\Language\InstallLanguage first so MUI XP systems match the base OS language,
        /// falling back to CultureInfo.InstalledUICulture.ThreeLetterWindowsLanguageName.
        /// </summary>
        public static string GetSystemThreeLetterLanguageCode()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Nls\Language", false))
                {
                    if (key != null)
                    {
                        string lcidHex = key.GetValue("InstallLanguage") as string;
                        if (!string.IsNullOrEmpty(lcidHex))
                        {
                            string mapped = MapLcidHexToThreeLetterCode(lcidHex.Trim());
                            if (!string.IsNullOrEmpty(mapped))
                                return mapped;

                            int lcid;
                            if (int.TryParse(lcidHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out lcid))
                            {
                                var baseCi = new CultureInfo(lcid);
                                if (!string.IsNullOrEmpty(baseCi.ThreeLetterWindowsLanguageName))
                                    return baseCi.ThreeLetterWindowsLanguageName.ToUpperInvariant();
                            }
                        }
                    }
                }
            }
            catch { }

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

        private static string MapLcidHexToThreeLetterCode(string lcidHex)
        {
            switch (lcidHex.ToUpperInvariant())
            {
                case "0409": return "ENU";
                case "041F": return "TRK";
                case "0407": return "DEU";
                case "040C": return "FRA";
                case "0410": return "ITA";
                case "0C0A":
                case "040A": return "ESN";
                case "0419": return "RUS";
                case "0411": return "JPN";
                case "0804": return "CHS";
                case "0404": return "CHT";
                case "0412": return "KOR";
                case "0415": return "PLK";
                case "0416": return "PTB";
                case "0413": return "NLD";
                default: return null;
            }
        }

        /// <summary>
        /// Performs the 10-step pre-installation validation required by Section 2.2.
        /// Never treats an empty SHA-256 hash as valid.
        /// </summary>
        public static PackageValidationResult ValidatePackage(
            PackageManifestEntry entry,
            BrowserInstaller.SystemSpecs specs,
            Func<bool> customAlreadyInstalledCheck = null,
            bool isPassiveScan = true)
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

            // 10. Verify Authenticode signature when required (cache-only during passive startup scan)
            if (entry.SignatureRequired)
            {
                string signer;
                string sigErr;
                bool revOffline;
                string sigWarn;
                if (!VerifyAuthenticodeSignature(resolvedPath, out signer, out sigErr, out revOffline, out sigWarn, cacheOnlyRevocation: isPassiveScan))
                {
                    result.Status = PackageStatus.InvalidSignature;
                    result.Message = $"Dijital imza doğrulaması başarısız ({entry.FileName}): {sigErr}";
                    return result;
                }
                result.SignerSubject = signer;
                if (revOffline)
                {
                    result.SignatureWarning = sigWarn;
                }
            }

            result.Status = PackageStatus.ReadyToInstall;
            result.Message = string.IsNullOrEmpty(result.SignatureWarning)
                ? $"Paket doğrulandı ({entry.FileName}, SHA-256: {actualSha256.Substring(0, 12)}...). Kuruluma hazır."
                : $"Paket doğrulandı ({entry.FileName}, SHA-256: {actualSha256.Substring(0, 12)}...). [UYARI] {result.SignatureWarning}";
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

            // Re-run full Pass 1 Authenticode + revocation verification immediately before execution
            if (entry.SignatureRequired)
            {
                string execSigner;
                string execSigErr;
                bool execRevOffline;
                string execSigWarn;
                if (!VerifyAuthenticodeSignature(filePath, out execSigner, out execSigErr, out execRevOffline, out execSigWarn, cacheOnlyRevocation: false))
                {
                    logger($"[İMZA ENGELİ] Kurulum öncesi tam Authenticode doğrulaması başarısız ({entry.FileName}): {execSigErr}", LogLevel.Error);
                    return PackageStatus.InvalidSignature;
                }
                validation.SignerSubject = execSigner;
                validation.SignatureWarning = execRevOffline ? execSigWarn : null;
            }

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
            if (!string.IsNullOrEmpty(validation.SignatureWarning))
            {
                logger($"[İMZA UYARISI] {validation.SignatureWarning}", LogLevel.Warning);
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

        private class ManifestComboItem
        {
            public PackageManifestEntry Entry;
            public override string ToString()
            {
                string hashTag = (string.IsNullOrEmpty(Entry.Sha256) || Entry.Sha256.Trim().Length != 64)
                    ? "[SHA-256 BOŞ]"
                    : "[SHA-256 TANIMLI]";
                return $"{Entry.Id} — {Entry.FileName} {hashTag}";
            }
        }

        /// <summary>
        /// In-app helper that inspects a user-selected local installer under tools\ (size, SHA256Managed,
        /// Authenticode signer, PE architecture) and writes the approved SHA-256 hash into Packages.xml
        /// with automatic Packages.xml.bak and timestamped backups.
        /// </summary>
        public static void ShowHashApprovalDialog(
            IWin32Window owner,
            Action<string, LogLevel> logger,
            Action onManifestUpdated)
        {
            if (logger == null) logger = (m, l) => { };

            string selectedPath;
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "SHA-256 Hesaplanacak & Onaylanacak Kurulum Paketini Seçin";
                ofd.Filter = "Kurulum Paketleri (*.exe;*.msi;*.msu)|*.exe;*.msi;*.msu|Tüm Dosyalar (*.*)|*.*";
                if (Directory.Exists(ProcessRunner.ToolsDirectory))
                {
                    ofd.InitialDirectory = ProcessRunner.ToolsDirectory;
                }
                if (ofd.ShowDialog(owner) != DialogResult.OK)
                    return;
                selectedPath = ofd.FileName;
            }

            if (string.IsNullOrEmpty(selectedPath) || !File.Exists(selectedPath))
                return;

            var fi = new FileInfo(selectedPath);
            string computedHash = ComputeSha256Managed(selectedPath);
            string signer;
            string sigErr;
            bool revOffline;
            string sigWarn;
            bool signed = VerifyAuthenticodeSignature(selectedPath, out signer, out sigErr, out revOffline, out sigWarn);
            if (signed && revOffline && !string.IsNullOrEmpty(sigWarn))
            {
                logger($"[İMZA UYARISI] {fi.Name}: {sigWarn}", LogLevel.Warning);
            }
            string archText = "N/A";
            if (string.Equals(fi.Extension, ".exe", StringComparison.OrdinalIgnoreCase))
            {
                ushort peMachine;
                string peErr;
                if (ProcessRunner.ValidatePeBinaryArchitecture(selectedPath, false, out peMachine, out peErr))
                {
                    archText = peMachine == ProcessRunner.IMAGE_FILE_MACHINE_AMD64 ? "x64 (AMD64)" :
                               peMachine == ProcessRunner.IMAGE_FILE_MACHINE_I386 ? "x86 (i386)" : $"0x{peMachine:X4}";
                }
                else
                {
                    archText = "PE Hata: " + peErr;
                }
            }

            PackageCatalog.ReloadCatalog();
            var packages = PackageCatalog.GetAllPackages();

            using (var dlg = new Form())
            {
                dlg.Text = "LegacyLeon — SHA-256 Doğrulama & Packages.xml Onay Yardımcısı";
                dlg.Size = new Size(640, 355);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = AeroTheme.BgGradientTop;
                dlg.Font = AeroTheme.GetSafeFont(8.5f);

                var lblFile = new Label
                {
                    Text = $"Dosya: {fi.Name}  |  Boyut: {fi.Length:N0} bayt  |  Mimari: {archText}",
                    Location = new Point(16, 14),
                    Size = new Size(592, 20),
                    ForeColor = AeroTheme.TextDark,
                    Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold)
                };
                dlg.Controls.Add(lblFile);

                var lblPath = new Label
                {
                    Text = $"Konum: {selectedPath}",
                    Location = new Point(16, 36),
                    Size = new Size(592, 18),
                    ForeColor = AeroTheme.TextMuted
                };
                dlg.Controls.Add(lblPath);

                var lblHashTitle = new Label
                {
                    Text = "Hesaplanan SHA-256 (SHA256Managed):",
                    Location = new Point(16, 66),
                    Size = new Size(280, 18),
                    ForeColor = AeroTheme.TextDark
                };
                dlg.Controls.Add(lblHashTitle);

                var txtHash = new TextBox
                {
                    Text = computedHash ?? string.Empty,
                    Location = new Point(16, 86),
                    Size = new Size(492, 23),
                    ReadOnly = true,
                    Font = AeroTheme.GetSafeMonospaceFont(8.5f)
                };
                dlg.Controls.Add(txtHash);

                var btnCopyHash = new Button
                {
                    Text = "Kopyala",
                    Location = new Point(514, 85),
                    Size = new Size(92, 25)
                };
                btnCopyHash.Click += (s, e) =>
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(txtHash.Text))
                        {
                            Clipboard.SetText(txtHash.Text, TextDataFormat.UnicodeText);
                            logger($"[SHA-256] '{fi.Name}' özeti panoya kopyalandı.", LogLevel.Info);
                        }
                    }
                    catch (ExternalException ex)
                    {
                        logger($"[UYARI] Pano kilitli olduğu için hash kopyalanamadı (0x{ex.ErrorCode:X8}).", LogLevel.Warning);
                    }
                };
                dlg.Controls.Add(btnCopyHash);

                var lblSig = new Label
                {
                    Text = !signed
                        ? $"Authenticode İmza: [GEÇERSİZ / YOK] {sigErr}"
                        : revOffline
                            ? $"Authenticode İmza: [GEÇERLİ — ÇEVRİMDIŞI CRL] {signer} ({sigWarn})"
                            : $"Authenticode İmza: [GEÇERLİ] {signer}",
                    Location = new Point(16, 120),
                    Size = new Size(592, 34),
                    ForeColor = !signed
                        ? Color.FromArgb(185, 28, 28)
                        : revOffline
                            ? Color.FromArgb(180, 83, 9)
                            : AeroTheme.SuccessDark
                };
                dlg.Controls.Add(lblSig);

                var lblTarget = new Label
                {
                    Text = "Eşleştirilecek Packages.xml Kaydı:",
                    Location = new Point(16, 162),
                    Size = new Size(280, 18),
                    ForeColor = AeroTheme.TextDark
                };
                dlg.Controls.Add(lblTarget);

                var cmbPackages = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Location = new Point(16, 184),
                    Size = new Size(590, 23)
                };

                int matchedIndex = -1;
                for (int i = 0; i < packages.Count; i++)
                {
                    cmbPackages.Items.Add(new ManifestComboItem { Entry = packages[i] });
                    if (string.Equals(packages[i].FileName, fi.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedIndex = i;
                    }
                }
                if (matchedIndex >= 0) cmbPackages.SelectedIndex = matchedIndex;
                else if (cmbPackages.Items.Count > 0) cmbPackages.SelectedIndex = 0;
                dlg.Controls.Add(cmbPackages);

                var lblLocationNote = new Label
                {
                    Location = new Point(16, 218),
                    Size = new Size(590, 40),
                    ForeColor = AeroTheme.TextMuted
                };
                Action updateNote = () =>
                {
                    var sel = cmbPackages.SelectedItem as ManifestComboItem;
                    if (sel == null)
                    {
                        lblLocationNote.Text = string.Empty;
                        return;
                    }
                    string expectedFull = Path.Combine(ProcessRunner.ToolsDirectory, sel.Entry.RelativePath);
                    bool inExpectedSpot = File.Exists(expectedFull);
                    lblLocationNote.Text = inExpectedSpot
                        ? $"Bilgi: '{expectedFull}' konumunda dosya mevcut. Yazmadan önce 'Packages.xml.bak' yedeği alınır."
                        : $"Not: Seçili paket beklenen konumda ('tools\\{sel.Entry.RelativePath}') henüz görünmüyor. Hash yazıldıktan sonra dosyayı oraya kopyalayın.";
                };
                cmbPackages.SelectedIndexChanged += (s, e) => updateNote();
                updateNote();
                dlg.Controls.Add(lblLocationNote);

                var btnWrite = new Button
                {
                    Text = "Packages.xml'e Yaz (Yedekli)",
                    Location = new Point(16, 272),
                    Size = new Size(215, 32),
                    Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold)
                };
                btnWrite.Click += (s, e) =>
                {
                    var sel = cmbPackages.SelectedItem as ManifestComboItem;
                    if (sel == null || string.IsNullOrEmpty(computedHash))
                        return;

                    var confirm = new PackageConfirmationInfo
                    {
                        PackageName = $"Packages.xml SHA-256 Onayı ({sel.Entry.Id})",
                        Version = fi.Name,
                        TargetOs = "tools\\packages\\Packages.xml",
                        Architecture = archText,
                        ChangeSummary =
                            $"Seçilen dosyanın SHA-256 özeti manifeste yazılacaktır:\r\n{computedHash}\r\n\r\n" +
                            $"Dosya Boyutu: {fi.Length:N0} bayt\r\n" +
                            $"İmza: {(signed ? signer : "İmzasız / Doğrulanamadı")}\r\n\r\n" +
                            "Önceki manifest 'Packages.xml.bak' olarak yedeklenecektir.",
                        RequiresRestart = false,
                        BackupAvailable = true,
                        IsReversible = true
                    };

                    if (!ConfirmSystemOperation(dlg, confirm))
                        return;

                    if (PackageCatalog.UpdatePackageSha256WithBackup(sel.Entry.Id, computedHash, logger))
                    {
                        onManifestUpdated?.Invoke();
                        dlg.Close();
                    }
                };
                dlg.Controls.Add(btnWrite);

                var btnClose = new Button
                {
                    Text = "Kapat",
                    Location = new Point(514, 272),
                    Size = new Size(92, 32),
                    DialogResult = DialogResult.Cancel
                };
                dlg.Controls.Add(btnClose);
                dlg.CancelButton = btnClose;

                dlg.ShowDialog(owner);
            }
        }
    }
}
