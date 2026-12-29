using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace LegacyLeon.Modules
{
    public enum WindowsOsKind
    {
        Unknown = 0,
        Windows2000,
        WindowsXP,
        WindowsVista,
        Windows7,
        Windows8,
        Windows8_1,
        Windows10OrLater,
        Unsupported
    }

    /// <summary>
    /// Hardware inspector, operating system & architecture validator,
    /// and modern browser installer orchestrator for legacy Windows.
    /// Manages deployments of Supermium (Chromium backport) and Mypal 68 (Quantum Gecko).
    /// </summary>
    public static class BrowserInstaller
    {
        #region Win32 Memory, OS Version & Architecture Inspectors

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct OSVERSIONINFOEX
        {
            public int dwOSVersionInfoSize;
            public int dwMajorVersion;
            public int dwMinorVersion;
            public int dwBuildNumber;
            public int dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
            public ushort wServicePackMajor;
            public ushort wServicePackMinor;
            public ushort wSuiteMask;
            public byte wProductType;
            public byte wReserved;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVersionEx(ref OSVERSIONINFOEX osVersionInfo);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private const uint PF_XMMI64_INSTRUCTIONS_AVAILABLE = 10; // SSE2

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsProcessorFeaturePresent(uint processorFeature);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWow64Process([In] IntPtr hProcess, [Out] out bool wow64Process);

        private static bool DetectSse2Support()
        {
            try
            {
                return IsProcessorFeaturePresent(PF_XMMI64_INSTRUCTIONS_AVAILABLE);
            }
            catch
            {
                return true;
            }
        }

        private static bool DetectIs64BitOs()
        {
            if (IntPtr.Size == 8)
                return true;

            try
            {
                IntPtr hKernel32 = GetModuleHandle("kernel32.dll");
                if (hKernel32 != IntPtr.Zero)
                {
                    IntPtr procAddr = GetProcAddress(hKernel32, "IsWow64Process");
                    if (procAddr != IntPtr.Zero)
                    {
                        bool isWow64;
                        if (IsWow64Process(GetCurrentProcess(), out isWow64) && isWow64)
                            return true;
                    }
                }
            }
            catch
            {
                // Fallback to environment variables if P/Invoke fails
            }

            return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ProgramW6432")) ||
                   !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432"));
        }

        private static int DetectServicePackMajor(string servicePackString)
        {
            try
            {
                var osvi = new OSVERSIONINFOEX();
                osvi.dwOSVersionInfoSize = Marshal.SizeOf(typeof(OSVERSIONINFOEX));
                if (GetVersionEx(ref osvi))
                {
                    return osvi.wServicePackMajor;
                }
            }
            catch
            {
                // Fallback to string parsing
            }

            if (!string.IsNullOrEmpty(servicePackString))
            {
                for (int i = 0; i < servicePackString.Length; i++)
                {
                    if (char.IsDigit(servicePackString[i]))
                    {
                        return servicePackString[i] - '0';
                    }
                }
            }

            return 0;
        }

        #endregion

        /// <summary>
        /// Hardware and Operating System specification details used for compatibility gating and browser recommendations.
        /// </summary>
        public class SystemSpecs
        {
            public WindowsOsKind OsKind { get; set; }
            public string OsName { get; set; }
            public Version OsVersion { get; set; }
            public string ServicePack { get; set; }
            public int ServicePackMajor { get; set; }
            public bool Is64Bit { get; set; }
            public bool SupportsSse2 { get; set; }
            public int CpuCores { get; set; }
            public ulong TotalRamBytes { get; set; }
            public double TotalRamMB => TotalRamBytes / (1024.0 * 1024.0);
            public double TotalRamGB => TotalRamBytes / (1024.0 * 1024.0 * 1024.0);

            public string RecommendedBrowser { get; set; }
            public string RecommendationReason { get; set; }

            // Strongly-typed OS & Architecture Eligibility Flags
            public bool IsWindowsXP => OsKind == WindowsOsKind.WindowsXP;
            public bool IsWindowsVista => OsKind == WindowsOsKind.WindowsVista;
            public bool IsLegacyTargetOs => IsWindowsXP || IsWindowsVista;

            /// <summary>
            /// Vista Extended Kernel strictly requires Windows Vista (NT 6.0) + Service Pack 2 + 64-bit (x64).
            /// </summary>
            public bool IsVistaSp2X64 => OsKind == WindowsOsKind.WindowsVista && ServicePackMajor >= 2 && Is64Bit;

            /// <summary>
            /// PAE boot switch & PatchPAE2 strictly require 32-bit (x86) Windows XP (SP2+) or Windows Vista (SP1+).
            /// </summary>
            public bool IsPaeSupportedOs =>
                !Is64Bit &&
                ((OsKind == WindowsOsKind.WindowsXP && ServicePackMajor >= 2) ||
                 (OsKind == WindowsOsKind.WindowsVista && ServicePackMajor >= 1));

            public bool IsPatchPaeSupportedOs => IsPaeSupportedOs;

            /// <summary>
            /// POSReady 2009 registry hack applies specifically to 32-bit Windows XP SP3.
            /// </summary>
            public bool IsPosReadySupportedOs => OsKind == WindowsOsKind.WindowsXP && !Is64Bit && ServicePackMajor >= 3;

            /// <summary>
            /// AHCI boot preparation applies to Windows XP and Windows Vista.
            /// </summary>
            public bool IsAhciPrepSupportedOs => OsKind == WindowsOsKind.WindowsXP || OsKind == WindowsOsKind.WindowsVista;
        }

        /// <summary>
        /// Inspects system hardware, OS family, Service Pack level, and CPU architecture.
        /// </summary>
        public static SystemSpecs InspectSystem()
        {
            string spText = Environment.OSVersion.ServicePack ?? string.Empty;
            int spMajor = DetectServicePackMajor(spText);
            bool is64 = DetectIs64BitOs();
            Version ver = Environment.OSVersion.Version;

            var specs = new SystemSpecs
            {
                OsVersion = ver,
                ServicePack = string.IsNullOrEmpty(spText) ? (spMajor > 0 ? $"Service Pack {spMajor}" : "SP Yok") : spText,
                ServicePackMajor = spMajor,
                CpuCores = Math.Max(1, Environment.ProcessorCount),
                Is64Bit = is64,
                SupportsSse2 = DetectSse2Support()
            };

            // Determine strongly-typed WindowsOsKind and display name
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                specs.OsKind = WindowsOsKind.Unsupported;
                specs.OsName = "Desteklenmeyen Platform";
            }
            else if (ver.Major == 5)
            {
                if (ver.Minor == 0)
                {
                    specs.OsKind = WindowsOsKind.Windows2000;
                    specs.OsName = "Windows 2000";
                }
                else if (ver.Minor == 1)
                {
                    specs.OsKind = WindowsOsKind.WindowsXP;
                    specs.OsName = "Windows XP (32-bit)";
                }
                else if (ver.Minor == 2)
                {
                    specs.OsKind = WindowsOsKind.WindowsXP;
                    specs.OsName = is64 ? "Windows XP Professional x64 / Server 2003" : "Windows Server 2003 (32-bit)";
                }
                else
                {
                    specs.OsKind = WindowsOsKind.Unsupported;
                    specs.OsName = $"Windows NT {ver.Major}.{ver.Minor}";
                }
            }
            else if (ver.Major == 6)
            {
                if (ver.Minor == 0)
                {
                    specs.OsKind = WindowsOsKind.WindowsVista;
                    specs.OsName = "Windows Vista";
                }
                else if (ver.Minor == 1)
                {
                    specs.OsKind = WindowsOsKind.Windows7;
                    specs.OsName = "Windows 7";
                }
                else if (ver.Minor == 2)
                {
                    specs.OsKind = WindowsOsKind.Windows8;
                    specs.OsName = "Windows 8";
                }
                else if (ver.Minor == 3)
                {
                    specs.OsKind = WindowsOsKind.Windows8_1;
                    specs.OsName = "Windows 8.1";
                }
                else
                {
                    specs.OsKind = WindowsOsKind.Unsupported;
                    specs.OsName = $"Windows NT {ver.Major}.{ver.Minor}";
                }
            }
            else if (ver.Major >= 10)
            {
                specs.OsKind = WindowsOsKind.Windows10OrLater;
                specs.OsName = $"Windows NT {ver.Major}.{ver.Minor} (Modern Windows)";
            }
            else
            {
                specs.OsKind = WindowsOsKind.Unknown;
                specs.OsName = $"Bilinmeyen İşletim Sistemi ({ver.Major}.{ver.Minor})";
            }

            // Query RAM
            try
            {
                var mem = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(mem) && mem.ullTotalPhys > 0)
                {
                    specs.TotalRamBytes = mem.ullTotalPhys;
                }
                else
                {
                    specs.TotalRamBytes = 1024UL * 1024UL * 1024UL;
                }
            }
            catch
            {
                specs.TotalRamBytes = 1024UL * 1024UL * 1024UL; // 1 GB fallback
            }

            // Recommendation Logic (SSE2, Hardware & Architecture Aware)
            string archLabel = specs.Is64Bit ? "64-bit (x64)" : "32-bit (x86)";
            if (!specs.SupportsSse2)
            {
                specs.RecommendedBrowser = "Mypal 78 (-sse — Non-SSE2 / Pentium III / Athlon XP)";
                specs.RecommendationReason =
                    $"UYARI: İşlemcide SSE2 komut seti tespit edilmedi ({specs.TotalRamMB:N0} MB RAM, {specs.CpuCores} çekirdek, {archLabel}). " +
                    "Supermium SSE2 gerektirdiği için bu işlemcide açılışta çöker. Yalnızca Mypal 78 'win32-sse' sürümü önerilir.";
            }
            else if (specs.TotalRamMB < 1536 || specs.CpuCores <= 1)
            {
                specs.RecommendedBrowser = "Mypal 78 / 68 (Quantum Gecko — Düşük Bellek Tüketimi)";
                specs.RecommendationReason =
                    $"Sistemde {specs.TotalRamMB:N0} MB RAM, {specs.CpuCores} CPU çekirdeği ve {archLabel} (SSE2 destekli) mimari algılandı. " +
                    "Mypal daha düşük bellek tüketimi sayesinde kısıtlı donanımlarda temel web gezintisi için daha uygundur (bazı ağır modern web uygulamaları sınırlı çalışabilir).";
            }
            else
            {
                specs.RecommendedBrowser = $"Supermium (Chromium — {archLabel} SSE2 Uyumlu)";
                specs.RecommendationReason =
                    $"Sistemde {specs.TotalRamGB:N1} GB RAM, {specs.CpuCores} CPU çekirdeği ve {archLabel} (SSE2 destekli) mimari algılandı. " +
                    "Supermium güncel web standartlarının, HTML5 videoların ve eklentilerin büyük çoğunluğuyla uyumluluk sağlar (DRM korumalı içerikler veya donanım hızlandırma sınırları donanıma göre değişebilir).";
            }

            return specs;
        }

        /// <summary>
        /// Launches the Supermium offline installer from the tools directory.
        /// </summary>
        public static bool InstallSupermium(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Supermium Kurulumu", logger))
                return false;

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.SupportsSse2)
            {
                logger("[UYARI] Bu işlemcide SSE2 desteği tespit edilmedi! Supermium SSE2 gerektirdiği için açılışta çökecektir.", LogLevel.Warning);
            }

            logger("[SUPERMIUM] 'tools\\' dizininde Supermium kurulum paketi aranıyor...", LogLevel.Info);

            string[] possibleBinaries =
            {
                "supermium_installer.exe",
                "supermium_32_setup.exe",
                "supermium-x86.exe",
                @"supermium\supermium_installer.exe",
                @"supermium\setup.exe"
            };

            string binaryPath = null;
            foreach (var b in possibleBinaries)
            {
                binaryPath = ProcessRunner.ResolveToolPath(b);
                if (!string.IsNullOrEmpty(binaryPath)) break;
            }

            if (!string.IsNullOrEmpty(binaryPath) && File.Exists(binaryPath))
            {
                logger($"[SUPERMIUM] Kurulum paketi bulundu: '{binaryPath}'. Başlatılıyor...", LogLevel.Info);
                return ProcessRunner.ExecuteTool(binaryPath, "", "Supermium Chromium Kurulumu", logger, progress);
            }
            else
            {
                logger("[UYARI] 'tools\\' dizininde Supermium kurulum dosyası bulunamadı.", LogLevel.Warning);
                logger("Beklenen dosya adı: 'tools\\supermium_installer.exe'", LogLevel.Info);
                return false;
            }
        }

        /// <summary>
        /// Orchestrates the installation or execution of Mypal 68.
        /// </summary>
        public static bool InstallMypal68(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Mypal 68 Kurulumu", logger))
                return false;

            var specs = BrowserInstaller.InspectSystem();
            logger("[MYPAL] 'tools\\' dizininde Mypal paketi aranıyor...", LogLevel.Info);

            string[] possibleBinaries = specs.SupportsSse2
                ? new[]
                {
                    "mypal68_installer.exe",
                    "mypal-68.exe",
                    @"mypal\mypal.exe",
                    @"mypal68\mypal.exe",
                    @"mypal_sse\mypal.exe",
                    "mypal.exe"
                }
                : new[]
                {
                    @"mypal_sse\mypal.exe",
                    @"mypal\mypal.exe",
                    "mypal68_installer.exe",
                    "mypal-68.exe",
                    @"mypal68\mypal.exe",
                    "mypal.exe"
                };

            string binaryPath = null;
            foreach (var b in possibleBinaries)
            {
                binaryPath = ProcessRunner.ResolveToolPath(b);
                if (!string.IsNullOrEmpty(binaryPath)) break;
            }

            if (!string.IsNullOrEmpty(binaryPath) && File.Exists(binaryPath))
            {
                string fileName = Path.GetFileName(binaryPath);
                if (fileName.Equals("mypal.exe", StringComparison.OrdinalIgnoreCase))
                {
                    ushort machine;
                    string peError;
                    if (!ProcessRunner.ValidatePeBinaryArchitecture(binaryPath, false, out machine, out peError))
                    {
                        logger($"[HATA] '{fileName}' doğrulanamadı: {peError}", LogLevel.Error);
                        return false;
                    }

                    string sha256 = ProcessRunner.ComputeFileSha256(binaryPath);
                    if (!string.IsNullOrEmpty(sha256))
                    {
                        logger($"[BÜTÜNLÜK] {fileName} SHA-256: {sha256}", LogLevel.Info);
                    }

                    logger($"[MYPAL] Taşınabilir Mypal bulundu: '{binaryPath}'. LegacyLeon'u kilitlemeden bağımsız başlatılıyor...", LogLevel.Info);
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = binaryPath,
                            WorkingDirectory = Path.GetDirectoryName(binaryPath),
                            UseShellExecute = true
                        };
                        Process.Start(psi);
                        progress?.Invoke(100);
                        logger("[BAŞARILI] Mypal bağımsız süreç olarak başlatıldı.", LogLevel.Success);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        logger($"[HATA] Mypal başlatılamadı: {ex.Message}", LogLevel.Error);
                        return false;
                    }
                }

                logger($"[MYPAL] Mypal kurulum paketi bulundu: '{binaryPath}'. Başlatılıyor...", LogLevel.Info);
                return ProcessRunner.ExecuteTool(binaryPath, "", "Mypal Tarayıcı Kurulumu", logger, progress);
            }
            else
            {
                logger("[UYARI] 'tools\\' dizininde Mypal 68 kurulum dosyası bulunamadı.", LogLevel.Warning);
                logger("Beklenen dosya adı: 'tools\\mypal68_installer.exe' veya 'tools\\mypal\\mypal.exe'", LogLevel.Info);
                return false;
            }
        }

        public static void OpenSupermiumDownloadPage()
        {
            try
            {
                Process.Start("https://github.com/win32ss/supermium/releases");
            }
            catch { }
        }

        public static void OpenMypalDownloadPage()
        {
            try
            {
                Process.Start("https://github.com/Feodor2/Mypal68/releases");
            }
            catch { }
        }
    }
}
