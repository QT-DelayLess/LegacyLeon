using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    /// <summary>
    /// Silent deployment manager for legacy game and application runtimes:
    /// DirectX 9.0c (June 2010), Visual C++ Redistributable AIO suite, and .NET Framework 3.5 / 4.0 offline chain.
    /// </summary>
    public static class RuntimeOrchestrator
    {
        public class RuntimeStatus
        {
            public bool IsDirectX9Installed { get; set; }
            public bool IsDirectX9Wow64Installed { get; set; }
            public bool IsNet35Installed { get; set; }
            public bool IsNet40Installed { get; set; }
            public bool IsVc2005Installed { get; set; }
            public bool IsVc2008Installed { get; set; }
            public bool IsVc2010Installed { get; set; }
            public bool IsVc2012Installed { get; set; }
            public bool IsVc2013Installed { get; set; }
            public bool IsVc2015_2019Installed { get; set; }
        }

        /// <summary>
        /// Scans the system registry to identify which legacy runtimes are already installed.
        /// </summary>
        public static RuntimeStatus ScanInstalledRuntimes()
        {
            var status = new RuntimeStatus();

            // DirectX 9 check (d3dx9_43.dll in System32 and SysWOW64 on 64-bit OS)
            try
            {
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                bool sys32Exists = !string.IsNullOrEmpty(sysDir) && File.Exists(Path.Combine(sysDir, "d3dx9_43.dll"));

                bool is64Os = IntPtr.Size == 8 || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ProgramW6432"));
                if (is64Os)
                {
                    string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                    string wow64Dir = Path.Combine(sysRoot, "SysWOW64");
                    bool wow64Exists = Directory.Exists(wow64Dir) && File.Exists(Path.Combine(wow64Dir, "d3dx9_43.dll"));
                    status.IsDirectX9Wow64Installed = wow64Exists;
                    status.IsDirectX9Installed = sys32Exists && wow64Exists;
                }
                else
                {
                    status.IsDirectX9Wow64Installed = sys32Exists;
                    status.IsDirectX9Installed = sys32Exists;
                }
            }
            catch { }

            // .NET Framework detection
            try
            {
                using (var ndp = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v3.5"))
                {
                    if (ndp != null)
                    {
                        object install = ndp.GetValue("Install");
                        status.IsNet35Installed = (install is int && (int)install == 1);
                    }
                }

                using (var ndp = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    if (ndp != null)
                    {
                        object install = ndp.GetValue("Install");
                        status.IsNet40Installed = (install is int && (int)install == 1);
                    }
                    else
                    {
                        // Check Client profile if Full is absent
                        using (var client = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Client"))
                        {
                            if (client != null)
                            {
                                object install = client.GetValue("Install");
                                status.IsNet40Installed = (install is int && (int)install == 1);
                            }
                        }
                    }
                }
            }
            catch { }

            // VC++ Redists detection via Uninstall / VC keys
            status.IsVc2005Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2005");
            status.IsVc2008Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2008");
            status.IsVc2010Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2010");
            status.IsVc2012Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2012");
            status.IsVc2013Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2013");
            status.IsVc2015_2019Installed = CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2015") ||
                                            CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2017") ||
                                            CheckRegistryKeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "Microsoft Visual C++ 2019");

            return status;
        }

        private static bool CheckRegistryKeyExists(string parentPath, string displayNameSubstring)
        {
            try
            {
                using (var parent = Registry.LocalMachine.OpenSubKey(parentPath))
                {
                    if (parent != null)
                    {
                        foreach (var sub in parent.GetSubKeyNames())
                        {
                            using (var key = parent.OpenSubKey(sub))
                            {
                                if (key != null)
                                {
                                    string name = key.GetValue("DisplayName") as string;
                                    if (!string.IsNullOrEmpty(name) && name.IndexOf(displayNameSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }

                // Check Wow6432Node on 64-bit OS
                using (var parent64 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Wow6432Node\" + parentPath.Substring(9)))
                {
                    if (parent64 != null)
                    {
                        foreach (var sub in parent64.GetSubKeyNames())
                        {
                            using (var key = parent64.OpenSubKey(sub))
                            {
                                if (key != null)
                                {
                                    string name = key.GetValue("DisplayName") as string;
                                    if (!string.IsNullOrEmpty(name) && name.IndexOf(displayNameSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Silently deploys the DirectX 9.0c June 2010 Redistributable package.
        /// </summary>
        public static bool InstallDirectX9(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("DirectX 9.0c Kurulumu", logger))
                return false;

            logger("[DIRECTX] Searching for DirectX 9.0c June 2010 redistributable...", LogLevel.Info);

            string dxsetup = ProcessRunner.ResolveToolPath(@"directx\DXSETUP.exe");
            if (string.IsNullOrEmpty(dxsetup))
                dxsetup = ProcessRunner.ResolveToolPath("DXSETUP.exe");
            if (string.IsNullOrEmpty(dxsetup))
                dxsetup = ProcessRunner.ResolveToolPath("directx_jun2010_redist.exe");

            if (!string.IsNullOrEmpty(dxsetup) && File.Exists(dxsetup))
            {
                string ext = Path.GetExtension(dxsetup).ToLowerInvariant();
                if (ext == ".exe" && Path.GetFileName(dxsetup).Equals("directx_jun2010_redist.exe", StringComparison.OrdinalIgnoreCase))
                {
                    // Self-extracting package: isolate in unique temp directory and always clean up
                    string tempExt = Path.Combine(Path.GetTempPath(), "directx_jun2010_" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(tempExt);
                    try
                    {
                        logger($"[DIRECTX] Extracting redistributable package to '{tempExt}'...", LogLevel.Info);
                        bool extracted = ProcessRunner.ExecuteTool(dxsetup, $"/Q /T:\"{tempExt}\"", "DirectX 9.0c Extraction", logger, progress);
                        if (!extracted)
                        {
                            logger("[ERROR] DirectX 9.0c extraction failed; aborting DXSETUP.", LogLevel.Error);
                            return false;
                        }

                        string extractedSetup = Path.Combine(tempExt, "DXSETUP.exe");
                        if (!File.Exists(extractedSetup))
                        {
                            logger($"[ERROR] Extracted DXSETUP.exe not found in '{tempExt}'.", LogLevel.Error);
                            return false;
                        }

                        return ProcessRunner.ExecuteTool(extractedSetup, "/silent", "DirectX 9.0c Setup", logger, progress);
                    }
                    finally
                    {
                        try
                        {
                            if (Directory.Exists(tempExt))
                                Directory.Delete(tempExt, true);
                        }
                        catch { }
                    }
                }
                else
                {
                    // Direct DXSETUP.exe
                    return ProcessRunner.ExecuteTool(dxsetup, "/silent", "DirectX 9.0c Setup", logger, progress);
                }
            }
            else
            {
                logger("[WARN] DirectX 9.0c June 2010 installer not found.", LogLevel.Warning);
                logger("Expected 'tools\\directx\\DXSETUP.exe' or 'tools\\directx_jun2010_redist.exe'.", LogLevel.Info);
                return false;
            }
        }

        /// <summary>
        /// Sequentially deploys legacy VC++ redistributables (2005, 2008, 2010, 2012, 2013, 2015-2019) silently.
        /// </summary>
        public static bool InstallVisualCppAio(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Visual C++ AIO Kurulumu", logger))
                return false;

            logger("[VCREDIST] Checking for Visual C++ All-In-One package or individual installers...", LogLevel.Info);

            // 1. Check for single AIO executable
            string aioPath = ProcessRunner.ResolveToolPath("vcredist_aio.exe");
            if (string.IsNullOrEmpty(aioPath))
                aioPath = ProcessRunner.ResolveToolPath("visual_cpp_aio.exe");
            if (string.IsNullOrEmpty(aioPath))
                aioPath = ProcessRunner.ResolveToolPath(@"vcredist\vcredist_aio.exe");

            if (!string.IsNullOrEmpty(aioPath) && File.Exists(aioPath))
            {
                logger($"[VCREDIST] Found AIO installer at '{aioPath}'. Executing silently...", LogLevel.Info);
                return ProcessRunner.ExecuteTool(aioPath, "/ai /gm2 /passive /norestart", "Visual C++ AIO Suite", logger, progress);
            }

            // 2. Otherwise sequentially process individual runtimes
            var vcPackages = new[]
            {
                new { Name = "VC++ 2005 SP1 x86", File = @"vcredist\vcredist2005_x86.exe", Fallback = "vcredist2005_x86.exe", Args = "/q" },
                new { Name = "VC++ 2008 SP1 x86", File = @"vcredist\vcredist2008_x86.exe", Fallback = "vcredist2008_x86.exe", Args = "/q" },
                new { Name = "VC++ 2010 SP1 x86", File = @"vcredist\vcredist2010_x86.exe", Fallback = "vcredist2010_x86.exe", Args = "/passive /norestart" },
                new { Name = "VC++ 2012 Update 4 x86", File = @"vcredist\vcredist2012_x86.exe", Fallback = "vcredist2012_x86.exe", Args = "/passive /norestart" },
                new { Name = "VC++ 2013 x86", File = @"vcredist\vcredist2013_x86.exe", Fallback = "vcredist2013_x86.exe", Args = "/passive /norestart" },
                new { Name = "VC++ 2015-2019 Legacy x86", File = @"vcredist\vcredist2019_x86.exe", Fallback = "vcredist2019_x86.exe", Args = "/passive /norestart" }
            };

            int installedCount = 0;
            int total = vcPackages.Length;

            for (int i = 0; i < total; i++)
            {
                var pkg = vcPackages[i];
                string path = ProcessRunner.ResolveToolPath(pkg.File);
                if (string.IsNullOrEmpty(path))
                    path = ProcessRunner.ResolveToolPath(pkg.Fallback);

                int stepProgress = (int)(((float)(i + 1) / total) * 100);

                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    logger($"[VCREDIST] Deploying {pkg.Name}...", LogLevel.Info);
                    bool ok = ProcessRunner.ExecuteTool(path, pkg.Args, pkg.Name, logger, p => progress?.Invoke((stepProgress - 10) + (p / 10)));
                    if (ok) installedCount++;
                }
                else
                {
                    logger($"[SKIP] {pkg.Name} installer not found in tools folder.", LogLevel.Warning);
                }
            }

            if (installedCount > 0)
            {
                logger($"[SUCCESS] VC++ deployment completed: {installedCount}/{total} runtimes installed.", LogLevel.Success);
                progress?.Invoke(100);
                return true;
            }
            else
            {
                logger("[WARN] No Visual C++ redistributables found in 'tools\\vcredist\\'.", LogLevel.Warning);
                logger("Place 'vcredist_aio.exe' or individual vcredist*.exe installers into the 'tools' directory.", LogLevel.Info);
                return false;
            }
        }

        /// <summary>
        /// Silently deploys the standalone .NET Framework 3.5 SP1 package.
        /// </summary>
        public static bool InstallDotNet35(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator(".NET Framework 3.5 SP1 Kurulumu", logger))
                return false;

            logger("[DOTNET] Searching for .NET Framework 3.5 SP1 standalone installer...", LogLevel.Info);

            string[] paths = { "dotnetfx35.exe", @"dotnet\dotnetfx35.exe", "dotNetFx35setup.exe" };
            string binaryPath = null;
            foreach (var p in paths)
            {
                binaryPath = ProcessRunner.ResolveToolPath(p);
                if (!string.IsNullOrEmpty(binaryPath)) break;
            }

            if (!string.IsNullOrEmpty(binaryPath) && File.Exists(binaryPath))
            {
                return ProcessRunner.ExecuteTool(binaryPath, "/q /norestart", ".NET Framework 3.5 SP1 Setup", logger, progress);
            }
            else
            {
                logger("[WARN] .NET Framework 3.5 installer 'dotnetfx35.exe' not found in tools\\.", LogLevel.Warning);
                return false;
            }
        }

        /// <summary>
        /// Silently deploys the standalone .NET Framework 4.0 Full package.
        /// </summary>
        public static bool InstallDotNet40(Action<string, LogLevel> logger, Action<int> progress)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator(".NET Framework 4.0 Full Kurulumu", logger))
                return false;

            logger("[DOTNET] Searching for .NET Framework 4.0 Full standalone installer...", LogLevel.Info);

            string[] paths = { "dotNetFx40_Full_x86_x64.exe", @"dotnet\dotNetFx40_Full_x86_x64.exe", "dotNetFx40_Full_setup.exe", "dotNetFx40_Client_x86_x64.exe" };
            string binaryPath = null;
            foreach (var p in paths)
            {
                binaryPath = ProcessRunner.ResolveToolPath(p);
                if (!string.IsNullOrEmpty(binaryPath)) break;
            }

            if (!string.IsNullOrEmpty(binaryPath) && File.Exists(binaryPath))
            {
                return ProcessRunner.ExecuteTool(binaryPath, "/q /norestart", ".NET Framework 4.0 Full Setup", logger, progress);
            }
            else
            {
                logger("[WARN] .NET Framework 4.0 installer 'dotNetFx40_Full_x86_x64.exe' not found in tools\\.", LogLevel.Warning);
                return false;
            }
        }
    }
}
