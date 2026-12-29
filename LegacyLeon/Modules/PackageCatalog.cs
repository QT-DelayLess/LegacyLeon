using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace LegacyLeon.Modules
{
    /// <summary>
    /// Explicit lifecycle and verification status for any offline package managed by LegacyLeon.
    /// </summary>
    public enum PackageStatus
    {
        AlreadyInstalled,
        ReadyToInstall,
        PackageMissing,
        InvalidChecksum,
        InvalidSignature,
        UnsupportedOperatingSystem,
        UnsupportedArchitecture,
        UnsupportedLanguage,
        InstallationRunning,
        InstallationSucceeded,
        RebootRequired,
        InstallationFailed
    }

    public enum PackageInstallerType
    {
        Exe,
        Msi,
        Msu,
        Inf,
        Custom
    }

    /// <summary>
    /// Strongly-typed representation of a package entry defined in tools/packages/Packages.xml.
    /// </summary>
    public class PackageManifestEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public string Description { get; set; }
        public string SupportedOs { get; set; }
        public int MinServicePack { get; set; }
        public int MaxServicePack { get; set; }
        public string Architecture { get; set; }
        public string Language { get; set; }
        public PackageInstallerType InstallerType { get; set; }
        public string FileName { get; set; }
        public string RelativePath { get; set; }
        public string Arguments { get; set; }
        public int[] ExpectedExitCodes { get; set; }
        public bool RequiresReboot { get; set; }
        public long MinFileSizeBytes { get; set; }
        public string OfficialSourceUrl { get; set; }
        public string Sha256 { get; set; }
        public bool SignatureRequired { get; set; }
        public string LicenseInfo { get; set; }

        public PackageManifestEntry()
        {
            MinServicePack = 0;
            MaxServicePack = 99;
            Architecture = "Any";
            Language = "Any";
            InstallerType = PackageInstallerType.Exe;
            ExpectedExitCodes = new[] { 0, 3010 };
            MinFileSizeBytes = 1024;
        }
    }

    /// <summary>
    /// Loads and queries the centralized XML offline package catalog (tools/packages/Packages.xml).
    /// </summary>
    public static class PackageCatalog
    {
        private static readonly object _syncRoot = new object();
        private static Dictionary<string, PackageManifestEntry> _entries;

        public static string ManifestFilePath =>
            Path.Combine(ProcessRunner.ToolsDirectory, @"packages\Packages.xml");

        /// <summary>
        /// Reloads the package manifest from tools/packages/Packages.xml, falling back to built-in
        /// baseline metadata (with empty unverified SHA-256 hashes) if the XML file is absent.
        /// </summary>
        public static void ReloadCatalog()
        {
            lock (_syncRoot)
            {
                var dict = new Dictionary<string, PackageManifestEntry>(StringComparer.OrdinalIgnoreCase);

                foreach (var fallback in GetBuiltInBaselineEntries())
                {
                    dict[fallback.Id] = fallback;
                }

                string xmlPath = ManifestFilePath;
                if (File.Exists(xmlPath))
                {
                    try
                    {
                        var doc = new XmlDocument();
                        doc.Load(xmlPath);
                        XmlNodeList nodes = doc.SelectNodes("//Packages/Package");
                        if (nodes != null)
                        {
                            foreach (XmlNode node in nodes)
                            {
                                if (node.Attributes == null) continue;
                                var entry = ParseXmlNode(node);
                                if (!string.IsNullOrEmpty(entry.Id))
                                {
                                    dict[entry.Id] = entry;
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Keep baseline entries if XML is malformed
                    }
                }

                _entries = dict;
            }
        }

        public static PackageManifestEntry GetPackage(string packageId)
        {
            if (string.IsNullOrEmpty(packageId)) return null;

            lock (_syncRoot)
            {
                if (_entries == null)
                {
                    ReloadCatalog();
                }

                PackageManifestEntry entry;
                if (_entries != null && _entries.TryGetValue(packageId, out entry))
                {
                    return entry;
                }
                return null;
            }
        }

        public static IList<PackageManifestEntry> GetAllPackages()
        {
            lock (_syncRoot)
            {
                if (_entries == null)
                {
                    ReloadCatalog();
                }

                return new List<PackageManifestEntry>(_entries.Values);
            }
        }

        /// <summary>
        /// Safely updates a package's SHA256 attribute inside tools\packages\Packages.xml
        /// after creating both Packages.xml.bak and a timestamped backup under tools\backups\.
        /// </summary>
        public static bool UpdatePackageSha256WithBackup(string packageId, string sha256Hex, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (string.IsNullOrEmpty(packageId))
            {
                logger("[HATA] Geçersiz paket kimliği.", LogLevel.Error);
                return false;
            }

            string cleanHash = (sha256Hex ?? string.Empty).Trim().ToUpperInvariant();
            if (cleanHash.Length != 64 || !IsHexString(cleanHash))
            {
                logger("[HATA] SHA-256 değeri 64 karakterli geçerli bir onaltılık (hex) özet olmalıdır.", LogLevel.Error);
                return false;
            }

            string xmlPath = ManifestFilePath;
            if (!File.Exists(xmlPath))
            {
                logger($"[HATA] Manifest dosyası bulunamadı: '{xmlPath}'.", LogLevel.Error);
                return false;
            }

            try
            {
                string directBak = xmlPath + ".bak";
                File.Copy(xmlPath, directBak, true);

                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                string archiveBak = Path.Combine(
                    ProcessRunner.BackupsDirectory,
                    $"Packages.xml.bak_{DateTime.Now:yyyyMMdd_HHmmss}");
                File.Copy(xmlPath, archiveBak, true);

                var doc = new XmlDocument { PreserveWhitespace = true };
                doc.Load(xmlPath);

                XmlNodeList nodes = doc.SelectNodes("//Packages/Package");
                XmlNode matched = null;
                if (nodes != null)
                {
                    foreach (XmlNode n in nodes)
                    {
                        if (n.Attributes != null &&
                            n.Attributes["Id"] != null &&
                            string.Equals(n.Attributes["Id"].Value.Trim(), packageId.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            matched = n;
                            break;
                        }
                    }
                }

                if (matched == null || matched.Attributes == null)
                {
                    logger($"[HATA] Packages.xml içerisinde '{packageId}' kimlikli paket bulunamadı.", LogLevel.Error);
                    return false;
                }

                XmlAttribute hashAttr = matched.Attributes["SHA256"];
                if (hashAttr == null)
                {
                    hashAttr = doc.CreateAttribute("SHA256");
                    matched.Attributes.Append(hashAttr);
                }
                hashAttr.Value = cleanHash;

                doc.Save(xmlPath);
                ReloadCatalog();

                logger($"[YEDEK] Manifest yedeklendi: '{directBak}' ve '{archiveBak}'.", LogLevel.Info);
                logger($"[BAŞARILI] '{packageId}' için SHA-256 özeti Packages.xml dosyasına yazıldı: {cleanHash}", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Packages.xml güncellenemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static bool IsHexString(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
                if (!ok) return false;
            }
            return true;
        }

        private static PackageManifestEntry ParseXmlNode(XmlNode node)
        {
            var entry = new PackageManifestEntry
            {
                Id = GetAttr(node, "Id", string.Empty),
                Name = GetAttr(node, "Name", string.Empty),
                Version = GetAttr(node, "Version", string.Empty),
                Description = GetAttr(node, "Description", string.Empty),
                SupportedOs = GetAttr(node, "OS", "WindowsXP,WindowsVista"),
                MinServicePack = GetIntAttr(node, "MinServicePack", GetIntAttr(node, "ServicePack", 0)),
                MaxServicePack = GetIntAttr(node, "MaxServicePack", 99),
                Architecture = GetAttr(node, "Architecture", "Any"),
                Language = GetAttr(node, "Language", "Any"),
                InstallerType = ParseInstallerType(GetAttr(node, "InstallerType", "EXE")),
                FileName = GetAttr(node, "FileName", string.Empty),
                RelativePath = GetAttr(node, "RelativePath", string.Empty),
                Arguments = GetAttr(node, "Arguments", string.Empty),
                ExpectedExitCodes = ParseExitCodes(GetAttr(node, "ExpectedExitCodes", "0,3010")),
                RequiresReboot = GetBoolAttr(node, "RequiresReboot", false),
                MinFileSizeBytes = GetLongAttr(node, "MinFileSizeBytes", 1024L),
                OfficialSourceUrl = GetAttr(node, "OfficialSourceUrl", string.Empty),
                Sha256 = GetAttr(node, "SHA256", string.Empty),
                SignatureRequired = GetBoolAttr(node, "SignatureRequired", false),
                LicenseInfo = GetAttr(node, "LicenseInfo", string.Empty)
            };

            if (string.IsNullOrEmpty(entry.RelativePath) && !string.IsNullOrEmpty(entry.FileName))
            {
                entry.RelativePath = entry.FileName;
            }

            return entry;
        }

        private static string GetAttr(XmlNode node, string name, string defaultValue)
        {
            XmlAttribute attr = node.Attributes[name];
            return attr != null ? (attr.Value ?? string.Empty).Trim() : defaultValue;
        }

        private static int GetIntAttr(XmlNode node, string name, int defaultValue)
        {
            string val = GetAttr(node, name, null);
            int parsed;
            return (!string.IsNullOrEmpty(val) && int.TryParse(val, out parsed)) ? parsed : defaultValue;
        }

        private static long GetLongAttr(XmlNode node, string name, long defaultValue)
        {
            string val = GetAttr(node, name, null);
            long parsed;
            return (!string.IsNullOrEmpty(val) && long.TryParse(val, out parsed)) ? parsed : defaultValue;
        }

        private static bool GetBoolAttr(XmlNode node, string name, bool defaultValue)
        {
            string val = GetAttr(node, name, null);
            bool parsed;
            return (!string.IsNullOrEmpty(val) && bool.TryParse(val, out parsed)) ? parsed : defaultValue;
        }

        private static PackageInstallerType ParseInstallerType(string value)
        {
            if (string.IsNullOrEmpty(value)) return PackageInstallerType.Exe;
            switch (value.Trim().ToUpperInvariant())
            {
                case "MSI": return PackageInstallerType.Msi;
                case "MSU": return PackageInstallerType.Msu;
                case "INF": return PackageInstallerType.Inf;
                case "CUSTOM": return PackageInstallerType.Custom;
                default: return PackageInstallerType.Exe;
            }
        }

        private static int[] ParseExitCodes(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return new[] { 0, 3010 };
            string[] parts = csv.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<int>();
            foreach (string part in parts)
            {
                int code;
                if (int.TryParse(part.Trim(), out code))
                {
                    list.Add(code);
                }
            }
            return list.Count > 0 ? list.ToArray() : new[] { 0, 3010 };
        }

        public static string FormatStatusBadge(PackageStatus status)
        {
            switch (status)
            {
                case PackageStatus.AlreadyInstalled:
                    return "[KURULU]";
                case PackageStatus.ReadyToInstall:
                    return "[KURULUMA HAZIR]";
                case PackageStatus.PackageMissing:
                    return "[PAKET EKSİK]";
                case PackageStatus.InvalidChecksum:
                    return "[SHA-256 DOĞRULANMADI]";
                case PackageStatus.InvalidSignature:
                    return "[İMZA GEÇERSİZ]";
                case PackageStatus.UnsupportedOperatingSystem:
                    return "[DESTEKLENMEYEN OS]";
                case PackageStatus.UnsupportedArchitecture:
                    return "[MİMARİ UYUMSUZ]";
                case PackageStatus.UnsupportedLanguage:
                    return "[DİL UYUMSUZ]";
                case PackageStatus.InstallationRunning:
                    return "[KURULUYOR...]";
                case PackageStatus.InstallationSucceeded:
                    return "[BAŞARILI]";
                case PackageStatus.RebootRequired:
                    return "[YENİDEN BAŞLATMA GEREKLİ]";
                case PackageStatus.InstallationFailed:
                default:
                    return "[BAŞARISIZ]";
            }
        }

        private static IEnumerable<PackageManifestEntry> GetBuiltInBaselineEntries()
        {
            yield return new PackageManifestEntry
            {
                Id = "XP_EXFAT_KB955704_ENU",
                Name = "Windows XP exFAT File System Update (KB955704 - ENU)",
                Version = "KB955704-v3",
                Description = "Adds native exFAT filesystem driver (exfat.sys / uexfat.dll) support to 32-bit Windows XP SP3.",
                SupportedOs = "WindowsXP",
                MinServicePack = 3,
                MaxServicePack = 3,
                Architecture = "x86",
                Language = "ENU",
                InstallerType = PackageInstallerType.Exe,
                FileName = "WindowsXP-KB955704-v3-x86-ENU.exe",
                RelativePath = @"updates\XP\WindowsXP-KB955704-v3-x86-ENU.exe",
                Arguments = "/passive /norestart",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB955704",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Software Supplemental Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "XP_EXFAT_KB955704_TRK",
                Name = "Windows XP exFAT File System Update (KB955704 - TRK)",
                Version = "KB955704-v3",
                Description = "32-bit Türkçe Windows XP SP3 için yerel exFAT dosya sistemi sürücüsü (exfat.sys / uexfat.dll) güncellemesi.",
                SupportedOs = "WindowsXP",
                MinServicePack = 3,
                MaxServicePack = 3,
                Architecture = "x86",
                Language = "TRK",
                InstallerType = PackageInstallerType.Exe,
                FileName = "WindowsXP-KB955704-v3-x86-TRK.exe",
                RelativePath = @"updates\XP\WindowsXP-KB955704-v3-x86-TRK.exe",
                Arguments = "/passive /norestart",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB955704",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Software Supplemental Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "XP_MS17_010_KB4012598_X86",
                Name = "Security Update for Windows XP SP3 (KB4012598 / MS17-010)",
                Version = "KB4012598",
                Description = "Addresses the SMBv1 remote code execution vulnerability (MS17-010) by updating srv.sys to 5.1.2600.7208.",
                SupportedOs = "WindowsXP",
                MinServicePack = 3,
                MaxServicePack = 3,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "WindowsXP-KB4012598-x86-Custom-ENU.exe",
                RelativePath = @"updates\XP\WindowsXP-KB4012598-x86-Custom-ENU.exe",
                Arguments = "/passive /norestart",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4012598",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_MS17_010_KB4012598_X86",
                Name = "Security Update for Windows Vista SP2 x86 (KB4012598 / MS17-010)",
                Version = "KB4012598",
                Description = "Addresses the SMBv1 remote code execution vulnerability (MS17-010) on 32-bit Windows Vista SP2.",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4012598-v2-x86.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4012598-v2-x86.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4012598",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_MS17_010_KB4012598_X64",
                Name = "Security Update for Windows Vista SP2 x64 (KB4012598 / MS17-010)",
                Version = "KB4012598",
                Description = "Addresses the SMBv1 remote code execution vulnerability (MS17-010) on 64-bit Windows Vista SP2.",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x64",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4012598-v2-x64.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4012598-v2-x64.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4012598",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_KB4474419_X86",
                Name = "SHA-2 Code Signing Support for Vista SP2 / Server 2008 SP2 x86 (KB4474419)",
                Version = "KB4474419-v3",
                Description = "Optional SHA-2 code-signing rollup for 32-bit Vista SP2 (build 6002 -> 6003).",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4474419-v3-x86.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4474419-v3-x86.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 5000000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4474419",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_KB4474419_X64",
                Name = "SHA-2 Code Signing Support for Vista SP2 / Server 2008 SP2 x64 (KB4474419)",
                Version = "KB4474419-v3",
                Description = "Optional SHA-2 code-signing rollup for 64-bit Vista SP2 (build 6002 -> 6003).",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x64",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4474419-v3-x64.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4474419-v3-x64.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 5000000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4474419",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_KB4499180_X86",
                Name = "Security Update for Vista SP2 / Server 2008 SP2 x86 (KB4499180 / BlueKeep)",
                Version = "KB4499180",
                Description = "Optional RDP BlueKeep (CVE-2019-0708) security update for 32-bit Vista SP2.",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4499180-x86.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4499180-x86.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4499180",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "VISTA_KB4499180_X64",
                Name = "Security Update for Vista SP2 / Server 2008 SP2 x64 (KB4499180 / BlueKeep)",
                Version = "KB4499180",
                Description = "Optional RDP BlueKeep (CVE-2019-0708) security update for 64-bit Vista SP2.",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "x64",
                Language = "Any",
                InstallerType = PackageInstallerType.Msu,
                FileName = "Windows6.0-KB4499180-x64.msu",
                RelativePath = @"updates\Vista\Windows6.0-KB4499180-x64.msu",
                Arguments = "/quiet /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 2359302 },
                RequiresReboot = true,
                MinFileSizeBytes = 500000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB4499180",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Security Update License"
            };

            yield return new PackageManifestEntry
            {
                Id = "XP_MSI45_KB942288_X86",
                Name = "Windows Installer 4.5 Redistributable (KB942288-v3 x86)",
                Version = "4.5.6001.22159",
                Description = "Upgrades Windows XP SP3 x86 to Windows Installer 4.5 (msi.dll).",
                SupportedOs = "WindowsXP",
                MinServicePack = 2,
                MaxServicePack = 3,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "WindowsXP-KB942288-v3-x86.exe",
                RelativePath = @"updates\XP\WindowsXP-KB942288-v3-x86.exe",
                Arguments = "/passive /norestart",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = true,
                MinFileSizeBytes = 1000000,
                OfficialSourceUrl = "https://www.catalog.update.microsoft.com/Search.aspx?q=KB942288",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft Redistributable License"
            };

            yield return new PackageManifestEntry
            {
                Id = "SEVENZIP_X86",
                Name = "7-Zip File Archiver (32-bit x86)",
                Version = "26.06",
                Description = "Open-source file archiver supporting 7z, XZ, BZIP2, GZIP, TAR, ZIP, WIM and RAR extraction.",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 0,
                MaxServicePack = 9,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "7z-x86.exe",
                RelativePath = @"utilities\7zip\7z-x86.exe",
                Arguments = "/S",
                ExpectedExitCodes = new[] { 0 },
                RequiresReboot = false,
                MinFileSizeBytes = 1000000,
                OfficialSourceUrl = "https://www.7-zip.org/download.html",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "GNU LGPL v2.1+ with unRAR restriction (Igor Pavlov)"
            };

            yield return new PackageManifestEntry
            {
                Id = "SEVENZIP_X64",
                Name = "7-Zip File Archiver (64-bit x64)",
                Version = "26.06",
                Description = "Open-source 64-bit file archiver supporting 7z, XZ, BZIP2, GZIP, TAR, ZIP, WIM and RAR extraction.",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 0,
                MaxServicePack = 9,
                Architecture = "x64",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "7z-x64.exe",
                RelativePath = @"utilities\7zip\7z-x64.exe",
                Arguments = "/S",
                ExpectedExitCodes = new[] { 0 },
                RequiresReboot = false,
                MinFileSizeBytes = 1000000,
                OfficialSourceUrl = "https://www.7-zip.org/download.html",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "GNU LGPL v2.1+ with unRAR restriction (Igor Pavlov)"
            };

            yield return new PackageManifestEntry
            {
                Id = "LAV_FILTERS_XP_0702",
                Name = "LAV Filters 0.70.2 (Last Windows XP Compatible Release)",
                Version = "0.70.2",
                Description = "FFmpeg-based DirectShow splitter and decoders for MP4, MKV, H.264, AAC and FLAC.",
                SupportedOs = "WindowsXP",
                MinServicePack = 2,
                MaxServicePack = 3,
                Architecture = "Any",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "LAVFilters-0.70.2-Installer.exe",
                RelativePath = @"multimedia\LAV\LAVFilters-0.70.2-Installer.exe",
                Arguments = "/VERYSILENT /NORESTART /SP-",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = false,
                MinFileSizeBytes = 5000000,
                OfficialSourceUrl = "https://github.com/Nevcairiel/LAVFilters/releases/tag/0.70.2",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "GNU GPL v2+ (Hendrik Leppkes / Nevcairiel)"
            };

            yield return new PackageManifestEntry
            {
                Id = "LAV_FILTERS_VISTA",
                Name = "LAV Filters (Windows Vista SP2 Compatible Release)",
                Version = "0.70.2",
                Description = "FFmpeg-based DirectShow splitter and decoders for MP4, MKV, H.264, AAC and FLAC on Windows Vista SP2.",
                SupportedOs = "WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 2,
                Architecture = "Any",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "LAVFilters-0.70.2-Installer.exe",
                RelativePath = @"multimedia\LAV\LAVFilters-0.70.2-Installer.exe",
                Arguments = "/VERYSILENT /NORESTART /SP-",
                ExpectedExitCodes = new[] { 0, 3010 },
                RequiresReboot = false,
                MinFileSizeBytes = 5000000,
                OfficialSourceUrl = "https://github.com/Nevcairiel/LAVFilters/releases/tag/0.70.2",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "GNU GPL v2+ (Hendrik Leppkes / Nevcairiel)"
            };

            yield return new PackageManifestEntry
            {
                Id = "OPENAL_11",
                Name = "OpenAL 1.1 Windows Installer (oalinst.exe)",
                Version = "1.1.0",
                Description = "Official Cross-Platform 3D Audio API runtime (OpenAL32.dll / wrap_oal.dll) for legacy games.",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 0,
                MaxServicePack = 9,
                Architecture = "Any",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "oalinst.exe",
                RelativePath = @"multimedia\OpenAL\oalinst.exe",
                Arguments = string.Empty,
                ExpectedExitCodes = new[] { 0 },
                RequiresReboot = false,
                MinFileSizeBytes = 400000,
                OfficialSourceUrl = "https://www.openal.org/downloads/",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "Creative Labs OpenAL Redistributable License"
            };

            yield return new PackageManifestEntry
            {
                Id = "XNA_FRAMEWORK_40",
                Name = "Microsoft XNA Framework Redistributable 4.0 Refresh",
                Version = "4.0.30901.0",
                Description = "Official Microsoft XNA Framework 4.0 runtime required by XNA-based games.",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 2,
                MaxServicePack = 9,
                Architecture = "Any",
                Language = "Any",
                InstallerType = PackageInstallerType.Msi,
                FileName = "xnafx40_redist.msi",
                RelativePath = @"multimedia\XNA\xnafx40_redist.msi",
                Arguments = "/qn /norestart",
                ExpectedExitCodes = new[] { 0, 3010, 1641 },
                RequiresReboot = false,
                MinFileSizeBytes = 4000000,
                OfficialSourceUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=27598",
                Sha256 = string.Empty,
                SignatureRequired = true,
                LicenseInfo = "Microsoft XNA Framework Redistributable License"
            };

            yield return new PackageManifestEntry
            {
                Id = "IRFANVIEW_X86",
                Name = "IrfanView Image Viewer (32-bit x86)",
                Version = "4.76",
                Description = "Fast, lightweight image viewer for Windows XP and Vista (Freeware for non-commercial use).",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 0,
                MaxServicePack = 9,
                Architecture = "x86",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "iview476_setup.exe",
                RelativePath = @"utilities\IrfanView\iview476_setup.exe",
                Arguments = string.Empty,
                ExpectedExitCodes = new[] { 0 },
                RequiresReboot = false,
                MinFileSizeBytes = 1500000,
                OfficialSourceUrl = "https://www.irfanview.com/",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "IrfanView Freeware License (Non-Commercial Only — Irfan Skiljan)"
            };

            yield return new PackageManifestEntry
            {
                Id = "IRFANVIEW_X64",
                Name = "IrfanView Image Viewer (64-bit x64)",
                Version = "4.76",
                Description = "Fast, lightweight 64-bit image viewer for Windows XP x64 and Vista x64 (Freeware for non-commercial use).",
                SupportedOs = "WindowsXP,WindowsVista",
                MinServicePack = 0,
                MaxServicePack = 9,
                Architecture = "x64",
                Language = "Any",
                InstallerType = PackageInstallerType.Exe,
                FileName = "iview476_x64_setup.exe",
                RelativePath = @"utilities\IrfanView\iview476_x64_setup.exe",
                Arguments = string.Empty,
                ExpectedExitCodes = new[] { 0 },
                RequiresReboot = false,
                MinFileSizeBytes = 1500000,
                OfficialSourceUrl = "https://www.irfanview.com/64bit.htm",
                Sha256 = string.Empty,
                SignatureRequired = false,
                LicenseInfo = "IrfanView Freeware License (Non-Commercial Only — Irfan Skiljan)"
            };
        }
    }
}
