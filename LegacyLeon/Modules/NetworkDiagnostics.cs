using System;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class NetworkAdapterDiagnosticInfo
    {
        public string SettingId { get; set; }
        public string AdapterName { get; set; }
        public string Description { get; set; }
        public string DriverVersion { get; set; }
        public string DriverProvider { get; set; }
        public string DriverDate { get; set; }
        public string Ipv4Addresses { get; set; }
        public string DefaultGateway { get; set; }
        public string DnsServers { get; set; }
        public bool IsIpDhcpEnabled { get; set; }
        public bool IsDnsStatic { get; set; }
        public bool IsWireless { get; set; }
        public string OperationalStatus { get; set; }
    }

    public class WirelessDiagnosticReport
    {
        public string WirelessServiceName { get; set; }
        public string WirelessServiceState { get; set; }
        public List<NetworkAdapterDiagnosticInfo> AllAdapters { get; set; }
        public List<NetworkAdapterDiagnosticInfo> WirelessAdapters { get; set; }
        public string FormattedSummary { get; set; }
    }

    /// <summary>
    /// XP/Vista-compatible network adapter inspector and WPA2 wireless compatibility diagnostic engine.
    /// Uses WMI (Win32_NetworkAdapterConfiguration), NetworkInterface, and the Windows Network Class registry key.
    /// Does not depend on Windows 10+ netsh wlan commands and never modifies wireless driver binaries.
    /// </summary>
    public static class NetworkDiagnostics
    {
        private const string NetworkClassRegistryPath =
            @"SYSTEM\CurrentControlSet\Control\Class\{4D36E972-E325-11CE-BFC1-08002BE10318}";

        /// <summary>
        /// Scans installed network adapters, wireless service state (WZCSVC on XP, Wlansvc on Vista),
        /// and driver metadata to provide accurate WPA2 and network troubleshooting diagnostics.
        /// </summary>
        public static WirelessDiagnosticReport ScanWirelessCompatibility(Action<string, LogLevel> logger = null)
        {
            var specs = BrowserInstaller.InspectSystem();
            var report = new WirelessDiagnosticReport
            {
                AllAdapters = new List<NetworkAdapterDiagnosticInfo>(),
                WirelessAdapters = new List<NetworkAdapterDiagnosticInfo>()
            };

            // 1. Check Wireless Zero Configuration (XP: WZCSVC) or WLAN AutoConfig (Vista+: Wlansvc)
            string expectedSvc = specs.IsWindowsXP ? "WZCSVC" : "Wlansvc";
            string friendlySvc = specs.IsWindowsXP
                ? "Wireless Zero Configuration (WZCSVC)"
                : "WLAN AutoConfig (Wlansvc)";

            report.WirelessServiceName = friendlySvc;
            report.WirelessServiceState = QueryServiceStartModeFromRegistry(expectedSvc);

            // 2. Load driver version/provider dictionary from Network Class registry key by NetCfgInstanceId (SettingID)
            Dictionary<string, DriverRegMetadata> driverMap = ReadNetworkClassDriverMetadata();

            // 3. Enumerate adapters via NetworkInterface + WMI Win32_NetworkAdapterConfiguration
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface nic in nics)
                {
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    string id = nic.Id ?? string.Empty;
                    var info = new NetworkAdapterDiagnosticInfo
                    {
                        SettingId = id,
                        AdapterName = nic.Name ?? "Bilinmeyen Bağdaştırıcı",
                        Description = nic.Description ?? "Açıklama Yok",
                        OperationalStatus = nic.OperationalStatus.ToString(),
                        DriverVersion = "Bilgi Yok",
                        DriverProvider = "Bilgi Yok",
                        DriverDate = string.Empty
                    };

                    DriverRegMetadata regMeta;
                    if (driverMap.TryGetValue(id, out regMeta))
                    {
                        if (!string.IsNullOrEmpty(regMeta.DriverVersion))
                            info.DriverVersion = regMeta.DriverVersion;
                        if (!string.IsNullOrEmpty(regMeta.ProviderName))
                            info.DriverProvider = regMeta.ProviderName;
                        if (!string.IsNullOrEmpty(regMeta.DriverDate))
                            info.DriverDate = regMeta.DriverDate;
                    }

                    info.IsWireless =
                        nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                        IsDescriptionLikelyWireless(info.Description) ||
                        IsDescriptionLikelyWireless(info.AdapterName) ||
                        (regMeta != null && regMeta.IsWirelessHint);

                    // Read IP, Gateway, DNS, DHCP
                    try
                    {
                        IPInterfaceProperties ipProps = nic.GetIPProperties();
                        if (ipProps != null)
                        {
                            var ipv4List = new List<string>();
                            foreach (UnicastIPAddressInformation uni in ipProps.UnicastAddresses)
                            {
                                if (uni.Address != null && uni.Address.AddressFamily == AddressFamily.InterNetwork)
                                {
                                    ipv4List.Add(uni.Address.ToString());
                                }
                            }
                            info.Ipv4Addresses = ipv4List.Count > 0 ? string.Join(", ", ipv4List.ToArray()) : "Yok";

                            var gwList = new List<string>();
                            foreach (GatewayIPAddressInformation gw in ipProps.GatewayAddresses)
                            {
                                if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork)
                                {
                                    gwList.Add(gw.Address.ToString());
                                }
                            }
                            info.DefaultGateway = gwList.Count > 0 ? string.Join(", ", gwList.ToArray()) : "Yok";

                            var dnsList = new List<string>();
                            foreach (var dns in ipProps.DnsAddresses)
                            {
                                if (dns.AddressFamily == AddressFamily.InterNetwork)
                                {
                                    dnsList.Add(dns.ToString());
                                }
                            }
                            info.DnsServers = dnsList.Count > 0 ? string.Join(", ", dnsList.ToArray()) : "Yok";

                            IPv4InterfaceProperties v4Props = ipProps.GetIPv4Properties();
                            if (v4Props != null)
                            {
                                info.IsIpDhcpEnabled = v4Props.IsDhcpEnabled;
                            }
                        }
                    }
                    catch { }

                    info.IsDnsStatic = DnsManager.IsAdapterUsingStaticDns(id);

                    report.AllAdapters.Add(info);
                    if (info.IsWireless)
                    {
                        report.WirelessAdapters.Add(info);
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Invoke($"[UYARI] Ağ bağdaştırıcıları taranırken uyarı: {ex.Message}", LogLevel.Warning);
            }

            // Build formatted summary
            var sb = new StringBuilder();
            sb.AppendLine($"Kablosuz İstemci Hizmeti: {report.WirelessServiceName} -> {report.WirelessServiceState}");

            if (specs.IsWindowsXP)
            {
                sb.AppendLine("OS WPA2 Durumu: Windows XP SP3, işletim sistemi düzeyinde yerel WPA2 (IEEE 802.11i) protokol desteğine sahiptir (KB917021 yalnızca XP SP2 Grup İlkesi içindir, XP SP3'e kurulmamalıdır).");
            }
            else if (specs.IsWindowsVista)
            {
                sb.AppendLine("OS WPA2 Durumu: Windows Vista SP2 yerel WPA2-Personal / Enterprise (AES-CCMP) desteğine sahiptir.");
            }

            if (report.WirelessAdapters.Count == 0)
            {
                sb.AppendLine("Kablosuz Bağdaştırıcı: Sistemde aktif bir kablosuz (802.11 Wi-Fi) ağ bağdaştırıcısı tespit edilmedi.");
            }
            else
            {
                foreach (var w in report.WirelessAdapters)
                {
                    sb.AppendLine($"[Wi-Fi] {w.Description} | Sürücü: {w.DriverVersion} ({w.DriverProvider}) | Durum: {w.OperationalStatus}");
                }
                sb.AppendLine("Rehber: İşletim sistemi WPA2 desteklese bile bağdaştırıcı donanımının ve NDIS sürücüsünün WPA2/AES (CCMP) şifrelemesini desteklemesi şarttır. Ağları göremiyorsanız veya bağlanamıyorsanız üreticinin WPA2 destekli son XP/Vista sürücüsünü kurun.");
            }

            report.FormattedSummary = sb.ToString().Trim();

            if (logger != null)
            {
                logger($"[AĞ TANILAMA] Toplam {report.AllAdapters.Count} ağ bağdaştırıcısı ({report.WirelessAdapters.Count} kablosuz) incelendi.", LogLevel.Info);
                logger($"[KABLOSUZ] Hizmet: {report.WirelessServiceName} ({report.WirelessServiceState})", LogLevel.Info);
                foreach (var a in report.AllAdapters)
                {
                    string typeTag = a.IsWireless ? "Kablosuz (802.11)" : "Kablolu (Ethernet)";
                    string dnsMode = a.IsDnsStatic ? "Statik DNS" : "DHCP DNS";
                    logger(
                        $"[BAĞDAŞTIRICI] {a.AdapterName} ({typeTag}) — {a.Description} | Sürücü: {a.DriverVersion} ({a.DriverProvider}) | " +
                        $"IP: {a.Ipv4Addresses} (IP DHCP: {(a.IsIpDhcpEnabled ? "Açık" : "Statik")}) | Ağ Geçidi: {a.DefaultGateway} | DNS: {a.DnsServers} ({dnsMode})",
                        LogLevel.Info);
                }
            }

            return report;
        }

        private static string QueryServiceStartModeFromRegistry(string serviceName)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false))
                {
                    if (key == null)
                        return "Kurulu Değil";

                    object startObj = key.GetValue("Start");
                    if (startObj is int)
                    {
                        int start = (int)startObj;
                        switch (start)
                        {
                            case 2: return "Otomatik (Etkin)";
                            case 3: return "Elle (Manuel)";
                            case 4: return "Devre Dışı (Disabled)";
                            default: return $"Kayıtlı (Start={start})";
                        }
                    }
                    return "Kayıtlı";
                }
            }
            catch
            {
                return "Durum Okunamadı";
            }
        }

        private static bool IsDescriptionLikelyWireless(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string[] keywords = { "wireless", "802.11", "wi-fi", "wifi", "wlan", "centrino", "airplus", "broadcom 802", "atheros ar" };
            foreach (string kw in keywords)
            {
                if (text.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private class DriverRegMetadata
        {
            public string DriverVersion;
            public string ProviderName;
            public string DriverDate;
            public bool IsWirelessHint;
        }

        private static Dictionary<string, DriverRegMetadata> ReadNetworkClassDriverMetadata()
        {
            var dict = new Dictionary<string, DriverRegMetadata>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var classKey = Registry.LocalMachine.OpenSubKey(NetworkClassRegistryPath, false))
                {
                    if (classKey == null) return dict;

                    foreach (string subName in classKey.GetSubKeyNames())
                    {
                        if (subName.Equals("Properties", StringComparison.OrdinalIgnoreCase))
                            continue;

                        try
                        {
                            using (var sub = classKey.OpenSubKey(subName, false))
                            {
                                if (sub == null) continue;
                                string netCfgId = sub.GetValue("NetCfgInstanceId") as string;
                                if (string.IsNullOrEmpty(netCfgId)) continue;

                                string drvVer = sub.GetValue("DriverVersion") as string;
                                string provider = sub.GetValue("ProviderName") as string;
                                string drvDate = sub.GetValue("DriverDate") as string;
                                string desc = sub.GetValue("DriverDesc") as string;

                                bool wirelessHint = IsDescriptionLikelyWireless(desc);
                                using (var ndi = sub.OpenSubKey(@"Ndi\Interfaces", false))
                                {
                                    if (ndi != null)
                                    {
                                        string lowerRange = ndi.GetValue("LowerRange") as string;
                                        if (!string.IsNullOrEmpty(lowerRange) &&
                                            (lowerRange.IndexOf("wlan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             lowerRange.IndexOf("wifi", StringComparison.OrdinalIgnoreCase) >= 0))
                                        {
                                            wirelessHint = true;
                                        }
                                    }
                                }

                                dict[netCfgId] = new DriverRegMetadata
                                {
                                    DriverVersion = drvVer,
                                    ProviderName = provider,
                                    DriverDate = drvDate,
                                    IsWirelessHint = wirelessHint
                                };
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return dict;
        }
    }
}
