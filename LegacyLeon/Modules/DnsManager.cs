using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class DnsAdapterItem
    {
        public string SettingId { get; set; }
        public string Description { get; set; }
        public string[] CurrentDnsServers { get; set; }
        public bool IsDhcpIpEnabled { get; set; }
        public bool IsStaticDns { get; set; }

        public string CurrentDnsDisplay
        {
            get
            {
                string mode = IsStaticDns ? "Statik DNS" : "DHCP Otomatik DNS";
                string servers = (CurrentDnsServers != null && CurrentDnsServers.Length > 0)
                    ? string.Join(", ", CurrentDnsServers)
                    : "Atanmamış";
                return $"{mode} ({servers})";
            }
        }

        public override string ToString()
        {
            return $"{Description} — [{CurrentDnsDisplay}]";
        }
    }

    /// <summary>
    /// Adapter-specific IPv4 DNS Profile Manager for Windows XP and Windows Vista.
    /// Uses WMI Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder to update ONLY DNS servers
    /// without altering the adapter's IP address, subnet mask, default gateway, or IP DHCP state.
    /// Supports Cloudflare, Google, Custom IPv4, DHCP DNS, and XML-backed DNS state restoration.
    /// </summary>
    public static class DnsManager
    {
        public static readonly string[] CloudflareIpv4Dns = { "1.1.1.1", "1.0.0.1" };
        public static readonly string[] GoogleIpv4Dns = { "8.8.8.8", "8.8.4.4" };

        /// <summary>
        /// Lists all IP-enabled network adapters via WMI Win32_NetworkAdapterConfiguration.
        /// </summary>
        public static List<DnsAdapterItem> GetActiveAdapters()
        {
            var list = new List<DnsAdapterItem>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT SettingID, Description, DHCPEnabled, DNSServerSearchOrder FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            string settingId = mo["SettingID"] as string;
                            if (string.IsNullOrEmpty(settingId))
                                continue;

                            string desc = (mo["Description"] as string) ?? "Ağ Bağdaştırıcısı";
                            bool dhcpIp = mo["DHCPEnabled"] is bool && (bool)mo["DHCPEnabled"];
                            string[] dnsOrder = mo["DNSServerSearchOrder"] as string[];

                            list.Add(new DnsAdapterItem
                            {
                                SettingId = settingId,
                                Description = desc,
                                CurrentDnsServers = dnsOrder ?? new string[0],
                                IsDhcpIpEnabled = dhcpIp,
                                IsStaticDns = IsAdapterUsingStaticDns(settingId)
                            });
                        }
                    }
                }
            }
            catch { }

            return list;
        }

        /// <summary>
        /// Checks HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{SettingID}\NameServer
        /// to determine whether the adapter has a static DNS server override or uses DHCP-supplied DNS.
        /// </summary>
        public static bool IsAdapterUsingStaticDns(string settingId)
        {
            if (string.IsNullOrEmpty(settingId)) return false;

            try
            {
                string keyPath = $@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{settingId}";
                using (var key = Registry.LocalMachine.OpenSubKey(keyPath, false))
                {
                    if (key != null)
                    {
                        string nameServer = key.GetValue("NameServer") as string;
                        return !string.IsNullOrEmpty(nameServer != null ? nameServer.Trim() : null);
                    }
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// Validates a strict dotted-quad IPv4 DNS address (e.g. "1.1.1.1").
        /// Rejects empty strings, IPv6, loopback (127.x.x.x), 0.0.0.0, broadcast, and multicast addresses.
        /// </summary>
        public static bool ValidateIpv4DnsAddress(string input, out string normalizedIp, out string error)
        {
            normalizedIp = null;
            error = null;

            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(input.Trim()))
            {
                error = "DNS adresi boş olamaz.";
                return false;
            }

            string trimmed = input.Trim();
            string[] parts = trimmed.Split('.');
            if (parts.Length != 4)
            {
                error = $"'{trimmed}' geçerli bir dört oktetli IPv4 adresi değil (Örnek: 1.1.1.1).";
                return false;
            }

            byte[] octets = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                if (!byte.TryParse(parts[i], out octets[i]))
                {
                    error = $"'{trimmed}' içerisindeki '{parts[i]}' değeri 0-255 aralığında geçerli bir sayı değil.";
                    return false;
                }
            }

            if (octets[0] == 0 || octets[0] == 127 || octets[0] >= 224)
            {
                error = $"'{trimmed}' genel bir tek noktaya yayın (unicast) IPv4 DNS sunucu adresi değil.";
                return false;
            }

            normalizedIp = $"{octets[0]}.{octets[1]}.{octets[2]}.{octets[3]}";
            return true;
        }

        /// <summary>
        /// Applies a static IPv4 DNS profile (Cloudflare, Google, or Custom) to the specified adapter after backing up its state.
        /// </summary>
        public static bool ApplyDnsProfile(
            Control uiOwner,
            string settingId,
            string adapterDescription,
            string profileName,
            string[] dnsServers,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator($"DNS Profili Uygulama ({profileName})", logger))
                return false;

            if (string.IsNullOrEmpty(settingId))
            {
                logger("[HATA] Lütfen önce hedef ağ bağdaştırıcısını seçin.", LogLevel.Error);
                return false;
            }

            if (dnsServers == null || dnsServers.Length == 0)
            {
                logger("[HATA] En az bir geçerli IPv4 DNS sunucu adresi belirtilmelidir.", LogLevel.Error);
                return false;
            }

            var validatedServers = new List<string>();
            foreach (string raw in dnsServers)
            {
                if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(raw.Trim()))
                    continue;

                string norm;
                string err;
                if (!ValidateIpv4DnsAddress(raw, out norm, out err))
                {
                    logger($"[HATA] Geçersiz DNS adresi: {err}", LogLevel.Error);
                    return false;
                }
                validatedServers.Add(norm);
            }

            if (validatedServers.Count == 0)
            {
                logger("[HATA] Geçerli bir IPv4 DNS adresi girilmedi.", LogLevel.Error);
                return false;
            }

            string serverListText = string.Join(", ", validatedServers.ToArray());

            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"DNS Profili: {profileName}",
                Version = serverListText,
                TargetOs = adapterDescription,
                Architecture = "IPv4 WMI (Win32_NetworkAdapterConfiguration)",
                ChangeSummary =
                    $"Seçili ağ bağdaştırıcısının ('{adapterDescription}') DNS sunucu adresleri [{serverListText}] olarak ayarlanacaktır.\r\n" +
                    "Bağdaştırıcının IP adresi, alt ağ maskesi, varsayılan ağ geçidi ve IP DHCP modu DEĞİŞTİRİLMEYECEKTİR.\r\n" +
                    "Not: DNS değişikliği yalnızca alan adı çözümlemesini etkiler; süresi dolmuş SSL sertifikalarını veya eksik TLS 1.2 desteğini tek başına onarmaz.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı DNS değişikliği işlemini iptal etti.", LogLevel.Info);
                return false;
            }

            BackupCurrentAdapterDns(settingId, adapterDescription, logger);

            return InvokeWmiSetDnsServers(settingId, adapterDescription, validatedServers.ToArray(), logger);
        }

        /// <summary>
        /// Resets the specified adapter's DNS configuration back to automatic DHCP-assigned DNS.
        /// </summary>
        public static bool ApplyDhcpAutomaticDns(
            Control uiOwner,
            string settingId,
            string adapterDescription,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Otomatik (DHCP) DNS Yapılandırması", logger))
                return false;

            if (string.IsNullOrEmpty(settingId))
            {
                logger("[HATA] Lütfen önce hedef ağ bağdaştırıcısını seçin.", LogLevel.Error);
                return false;
            }

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "Otomatik DNS (DHCP)",
                Version = "DHCP",
                TargetOs = adapterDescription,
                Architecture = "IPv4 WMI",
                ChangeSummary =
                    $"'{adapterDescription}' bağdaştırıcısındaki statik DNS kayıtları temizlenerek DNS adreslerinin modem/yönlendirici (DHCP) üzerinden otomatik alınması sağlanacaktır.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı DHCP DNS işlemini iptal etti.", LogLevel.Info);
                return false;
            }

            BackupCurrentAdapterDns(settingId, adapterDescription, logger);

            return InvokeWmiSetDnsServers(settingId, adapterDescription, null, logger);
        }

        /// <summary>
        /// Restores the previously backed-up DNS configuration (whether DHCP or static) for the selected adapter.
        /// </summary>
        public static bool RestorePreviousDns(
            Control uiOwner,
            string settingId,
            string adapterDescription,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Önceki DNS Ayarlarını Geri Yükleme", logger))
                return false;

            if (string.IsNullOrEmpty(settingId))
            {
                logger("[HATA] Lütfen önce hedef ağ bağdaştırıcısını seçin.", LogLevel.Error);
                return false;
            }

            string backupPath = GetAdapterBackupFilePath(settingId);
            if (!File.Exists(backupPath))
            {
                logger($"[UYARI] '{adapterDescription}' bağdaştırıcısı için kaydedilmiş bir DNS yedeği bulunamadı ({backupPath}).", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(backupPath);
                XmlNode root = doc.SelectSingleNode("/DnsBackup");
                if (root == null || root.Attributes == null)
                {
                    logger("[HATA] DNS yedek dosyası okunamadı veya geçersiz biçimde.", LogLevel.Error);
                    return false;
                }

                bool wasStatic = false;
                if (root.Attributes["IsStaticDns"] != null)
                {
                    bool.TryParse(root.Attributes["IsStaticDns"].Value, out wasStatic);
                }

                var servers = new List<string>();
                XmlNodeList serverNodes = root.SelectNodes("Server");
                if (serverNodes != null)
                {
                    foreach (XmlNode sn in serverNodes)
                    {
                        if (!string.IsNullOrEmpty(sn.InnerText))
                            servers.Add(sn.InnerText.Trim());
                    }
                }

                string targetDesc = wasStatic && servers.Count > 0
                    ? $"Statik DNS ({string.Join(", ", servers.ToArray())})"
                    : "DHCP Otomatik DNS";

                var confirm = new PackageConfirmationInfo
                {
                    PackageName = "Önceki DNS Yapılandırmasını Geri Yükle",
                    Version = targetDesc,
                    TargetOs = adapterDescription,
                    Architecture = "IPv4 WMI",
                    ChangeSummary = $"'{adapterDescription}' bağdaştırıcısı yedeklenen önceki durumuna ({targetDesc}) geri döndürülecektir.",
                    RequiresRestart = false,
                    BackupAvailable = true,
                    IsReversible = true
                };

                if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
                {
                    logger("[İPTAL] DNS geri yükleme işlemi iptal edildi.", LogLevel.Info);
                    return false;
                }

                string[] serversToRestore = (wasStatic && servers.Count > 0) ? servers.ToArray() : null;
                return InvokeWmiSetDnsServers(settingId, adapterDescription, serversToRestore, logger);
            }
            catch (Exception ex)
            {
                logger($"[HATA] DNS yedeği geri yüklenirken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static string GetAdapterBackupFilePath(string settingId)
        {
            string safeId = (settingId ?? "default")
                .Replace("{", "")
                .Replace("}", "")
                .Replace("-", "")
                .Replace("\\", "_");
            return Path.Combine(ProcessRunner.BackupsDirectory, $"dns_backup_{safeId}.xml");
        }

        private static void BackupCurrentAdapterDns(string settingId, string adapterDescription, Action<string, LogLevel> logger)
        {
            try
            {
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                string backupPath = GetAdapterBackupFilePath(settingId);

                bool isStatic = IsAdapterUsingStaticDns(settingId);
                string[] currentDns = new string[0];

                foreach (var a in GetActiveAdapters())
                {
                    if (string.Equals(a.SettingId, settingId, StringComparison.OrdinalIgnoreCase))
                    {
                        currentDns = a.CurrentDnsServers ?? new string[0];
                        break;
                    }
                }

                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("DnsBackup");
                root.SetAttribute("SettingId", settingId);
                root.SetAttribute("Description", adapterDescription ?? string.Empty);
                root.SetAttribute("IsStaticDns", isStatic.ToString());
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                if (isStatic && currentDns != null)
                {
                    foreach (string s in currentDns)
                    {
                        XmlElement srvEl = doc.CreateElement("Server");
                        srvEl.InnerText = s;
                        root.AppendChild(srvEl);
                    }
                }

                doc.AppendChild(root);
                doc.Save(backupPath);
                logger($"[YEDEK] Mevcut DNS durumu yedeklendi ({(isStatic ? "Statik" : "DHCP")}): '{backupPath}'", LogLevel.Info);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] DNS yedeği kaydedilirken uyarı: {ex.Message}", LogLevel.Warning);
            }
        }

        private static bool InvokeWmiSetDnsServers(
            string settingId,
            string adapterDescription,
            string[] dnsServersOrNullForDhcp,
            Action<string, LogLevel> logger)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            string id = mo["SettingID"] as string;
                            if (!string.Equals(id, settingId, StringComparison.OrdinalIgnoreCase))
                                continue;

                            ManagementBaseObject inParams = mo.GetMethodParameters("SetDNSServerSearchOrder");
                            inParams["DNSServerSearchOrder"] = dnsServersOrNullForDhcp;

                            ManagementBaseObject outParams = mo.InvokeMethod("SetDNSServerSearchOrder", inParams, null);
                            uint retCode = outParams != null && outParams["ReturnValue"] != null
                                ? Convert.ToUInt32(outParams["ReturnValue"])
                                : 999u;

                            if (retCode == 0 || retCode == 1)
                            {
                                string modeDesc = dnsServersOrNullForDhcp == null
                                    ? "DHCP Otomatik DNS"
                                    : string.Join(", ", dnsServersOrNullForDhcp);
                                logger($"[BAŞARILI] '{adapterDescription}' bağdaştırıcısı için DNS güncellendi: [{modeDesc}] (WMI Kodu: {retCode}).", LogLevel.Success);
                                if (retCode == 1)
                                {
                                    logger("[YENİDEN BAŞLATMA] WMI, DNS değişikliğinin tam uygulanması için yeniden başlatma öneriyor.", LogLevel.Warning);
                                }
                                return true;
                            }
                            else
                            {
                                logger($"[HATA] WMI SetDNSServerSearchOrder başarısız oldu (WMI Hata Kodu: {retCode}).", LogLevel.Error);
                                return false;
                            }
                        }
                    }
                }

                logger($"[HATA] Seçilen ağ bağdaştırıcısı ({settingId}) aktif IP bağdaştırıcıları arasında bulunamadı.", LogLevel.Error);
                return false;
            }
            catch (Exception ex)
            {
                logger($"[HATA] WMI üzerinden DNS yapılandırılırken istisna oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }
    }
}
