using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using LegacyLeon.Theme;

namespace LegacyLeon.Modules
{
    /// <summary>
    /// Generates read-only system, network, runtime, and compatibility inventory reports
    /// in Markdown (.md) or plain text (.txt) with PII/network sanitization enabled by default.
    /// </summary>
    public static class SystemReportExporter
    {
        private static readonly HashSet<string> PublicDnsAllowList = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1.1.1.1", "1.0.0.1", "8.8.8.8", "8.8.4.4", "9.9.9.9"
        };

        private static readonly Regex Ipv4Regex = new Regex(@"\b\d{1,3}(?:\.\d{1,3}){3}\b", RegexOptions.Compiled);

        public static string GenerateReport(bool markdownFormat, bool sanitizeSensitiveData)
        {
            var specs = BrowserInstaller.InspectSystem();
            var clock = SystemTimeManager.EvaluateClockStatus();
            var runtimes = RuntimeOrchestrator.ScanInstalledRuntimes();
            var exfat = FileSystemManager.EvaluateExFatStatus();
            var ms17 = SystemUpdateManager.EvaluateMs17_010Status();
            var msi45 = SystemUpdateManager.EvaluateWindowsInstaller45Status();
            var sevenZip = ArchiveUtilityManager.Evaluate7ZipStatus();
            var lav = MediaRuntimeManager.EvaluateLavFiltersStatus();
            var openAl = MediaRuntimeManager.EvaluateOpenALStatus();
            var xna = MediaRuntimeManager.EvaluateXnaFramework40Status();
            var irfan = ImageViewerManager.EvaluateIrfanViewStatus();
            var netReport = NetworkDiagnostics.ScanWirelessCompatibility();
            var smoothing = DisplayTweaks.GetCurrentState();
            bool isAdmin = ProcessRunner.IsAdministrator();
            Tls12StatusInfo tlsStatus = CertManager.EvaluateTls12Status();
            Sha2CodeSigningStatusInfo sha2Status = CertManager.EvaluateSha2CodeSigningStatus();
            List<PciMissingDeviceInfo> missingPci = KernelTweaks.ScanMissingPciDrivers();
            bool posReady = CertManager.IsPosReadyApplied();

            string hostValue = sanitizeSensitiveData ? "<REDACTED-HOST>" : Environment.MachineName;
            string userValue = sanitizeSensitiveData ? "<REDACTED-USER>" : Environment.UserName;

            var sb = new StringBuilder();
            if (markdownFormat)
            {
                sb.AppendLine("# LegacyLeon v1.3.0 System & Compatibility Report");
                sb.AppendLine();
                sb.AppendLine($"- **Generated (UTC):** {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"- **Sanitized:** {(sanitizeSensitiveData ? "Yes" : "No")}");
                sb.AppendLine($"- **Host:** `{hostValue}`");
                sb.AppendLine($"- **User:** `{userValue}`");
                sb.AppendLine();
                sb.AppendLine("## 1. System & OS");
                sb.AppendLine($"- **Operating System:** {specs.OsName} ({specs.ServicePack})");
                string vistaBuildSuffix = specs.IsWindowsVista && specs.OsVersion != null
                    ? $" (Build {specs.OsVersion.Build})"
                    : string.Empty;
                sb.AppendLine($"- **OS Version:** {specs.OsVersion}{vistaBuildSuffix}");
                sb.AppendLine($"- **Architecture:** {(specs.Is64Bit ? "64-bit (x64)" : "32-bit (x86)")}");
                sb.AppendLine($"- **CPU Cores:** {specs.CpuCores}");
                sb.AppendLine($"- **RAM:** {specs.TotalRamGB:N2} GB ({specs.TotalRamMB:N0} MB)");
                sb.AppendLine($"- **Administrator:** {(isAdmin ? "Yes" : "No")}");
                sb.AppendLine($"- **Clock Status:** {(clock.IsSevereClockSkewSuspected ? "WARNING (skew suspected)" : "OK")} (UTC: {clock.UtcNow:yyyy-MM-dd HH:mm:ss})");
                sb.AppendLine($"- **Display Smoothing:** {smoothing.ModeDisplayName}");
                sb.AppendLine($"- **Recommended Browser:** {specs.RecommendedBrowser}");
                sb.AppendLine();
                sb.AppendLine("## 2. Security, TLS & Updates");
                sb.AppendLine($"- **TLS 1.2:** {tlsStatus.StatusBadge} (schannel.dll: {tlsStatus.SchannelDllVersion ?? "N/A"}, {tlsStatus.UpdateDetail})");
                sb.AppendLine($"- **SHA-2 Code Signing:** {sha2Status.StatusBadge} (wintrust.dll: {sha2Status.WintrustVersion}, crypt32.dll: {sha2Status.Crypt32Version})");
                sb.AppendLine($"- **POSReady 2009 Registry:** {(posReady ? "Enabled" : "Disabled / Not Applied")}");
                sb.AppendLine($"- **exFAT (KB955704):** {PackageCatalog.FormatStatusBadge(exfat.Status)} (exfat.sys: {exfat.ExFatDriverVersion ?? "N/A"}, MUI: {(exfat.IsMuiSystem ? "Yes" : "No")})");
                sb.AppendLine($"- **MS17-010 (KB4012598):** {PackageCatalog.FormatStatusBadge(ms17.Status)} (srv.sys: {ms17.CurrentComponentVersion ?? "N/A"})");
                sb.AppendLine($"- **Windows Installer 4.5 (KB942288):** {PackageCatalog.FormatStatusBadge(msi45.Status)} (msi.dll: {msi45.CurrentComponentVersion ?? "N/A"})");
                sb.AppendLine();
                sb.AppendLine("## 3. Runtimes & Utilities");
                sb.AppendLine($"- **DirectX 9.0c (d3dx9_43.dll):** {(runtimes.IsDirectX9Installed ? "Installed" : "Missing")}");
                sb.AppendLine($"- **Visual C++:** 2005={(runtimes.IsVc2005Installed ? "OK" : "Missing")}, 2008={(runtimes.IsVc2008Installed ? "OK" : "Missing")}, 2010={(runtimes.IsVc2010Installed ? "OK" : "Missing")}, 2012={(runtimes.IsVc2012Installed ? "OK" : "Missing")}, 2013={(runtimes.IsVc2013Installed ? "OK" : "Missing")}, 2015-2019={(runtimes.IsVc2015_2019Installed ? "OK" : "Missing")}");
                sb.AppendLine($"- **.NET Framework:** 3.5 SP1={(runtimes.IsNet35Installed ? "OK" : "Missing")}, 4.0={(runtimes.IsNet40Installed ? "OK" : "Missing")}");
                sb.AppendLine($"- **7-Zip:** {PackageCatalog.FormatStatusBadge(sevenZip.Status)} ({sevenZip.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"- **LAV Filters:** {PackageCatalog.FormatStatusBadge(lav.Status)} ({lav.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"- **OpenAL 1.1:** {PackageCatalog.FormatStatusBadge(openAl.Status)} ({openAl.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"- **XNA Framework 4.0:** {PackageCatalog.FormatStatusBadge(xna.Status)}");
                sb.AppendLine($"- **IrfanView:** {PackageCatalog.FormatStatusBadge(irfan.Status)} ({irfan.InstalledVersion ?? "N/A"})");
                sb.AppendLine();
                sb.AppendLine("## 4. Network & Wireless");
                sb.AppendLine($"- **Wireless Service:** {netReport.WirelessServiceName} -> {netReport.WirelessServiceState}");
                sb.AppendLine($"- **Adapters Found:** {netReport.AllAdapters.Count} total, {netReport.WirelessAdapters.Count} wireless");
                if (netReport.AllAdapters.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("| Adapter | Type | Driver | IPv4 | Gateway | DNS | Mode |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- |");
                    foreach (var a in netReport.AllAdapters)
                    {
                        string ip = SanitizeNetworkField(a.Ipv4Addresses, sanitizeSensitiveData, false);
                        string gw = SanitizeNetworkField(a.DefaultGateway, sanitizeSensitiveData, false);
                        string dns = SanitizeNetworkField(a.DnsServers, sanitizeSensitiveData, true);
                        string typeLabel = a.IsWireless ? "Wi-Fi" : "Ethernet";
                        string modeLabel = (a.IsIpDhcpEnabled ? "IP:DHCP" : "IP:Static") + " / " + (a.IsDnsStatic ? "DNS:Static" : "DNS:DHCP");
                        sb.AppendLine($"| {SanitizeTextPath(a.Description, sanitizeSensitiveData)} | {typeLabel} | {a.DriverVersion} | {ip} | {gw} | {dns} | {modeLabel} |");
                    }
                }
                sb.AppendLine();
                sb.AppendLine("## 5. Missing / Errored Hardware Devices (PCI/PnP)");
                if (missingPci.Count == 0)
                {
                    sb.AppendLine("- None detected (`ConfigManagerErrorCode != 0` returned 0 entries).");
                }
                else
                {
                    foreach (var d in missingPci)
                    {
                        string tag = d.IsUsb3Xhci ? " [USB 3.0 xHCI]" : string.Empty;
                        sb.AppendLine($"- `{d.HardwareIdShort}` | {d.Name}{tag} | {d.ErrorDescription}");
                    }
                    if (KernelTweaks.HasMissingUsb3Xhci(missingPci))
                    {
                        sb.AppendLine("- **USB 3.0 / xHCI Note:** Windows XP/Vista have no built-in USB 3.0 driver. Use USB 2.0 ports or install the vendor xHCI driver.");
                    }
                }
            }
            else
            {
                sb.AppendLine("============================================================");
                sb.AppendLine("LegacyLeon v1.3.0 - System & Compatibility Report");
                sb.AppendLine("============================================================");
                sb.AppendLine($"Generated (UTC) : {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Sanitized       : {(sanitizeSensitiveData ? "Yes" : "No")}");
                sb.AppendLine($"Host / User     : {hostValue} / {userValue}");
                sb.AppendLine();
                sb.AppendLine("[1. SYSTEM & OS]");
                string vistaTxtSuffix = specs.IsWindowsVista && specs.OsVersion != null
                    ? $" (Build {specs.OsVersion.Build})"
                    : string.Empty;
                sb.AppendLine($"OS              : {specs.OsName} ({specs.ServicePack}) [{specs.OsVersion}]{vistaTxtSuffix}");
                sb.AppendLine($"Architecture    : {(specs.Is64Bit ? "64-bit (x64)" : "32-bit (x86)")}");
                sb.AppendLine($"CPU / RAM       : {specs.CpuCores} cores / {specs.TotalRamGB:N2} GB ({specs.TotalRamMB:N0} MB)");
                sb.AppendLine($"Administrator   : {(isAdmin ? "Yes" : "No")}");
                sb.AppendLine($"Clock (UTC)     : {clock.UtcNow:yyyy-MM-dd HH:mm:ss} ({(clock.IsSevereClockSkewSuspected ? "WARNING: skew suspected" : "OK")})");
                sb.AppendLine($"Font Smoothing  : {smoothing.ModeDisplayName}");
                sb.AppendLine($"Browser Advice  : {specs.RecommendedBrowser}");
                sb.AppendLine();
                sb.AppendLine("[2. SECURITY, TLS & UPDATES]");
                sb.AppendLine($"TLS 1.2         : {tlsStatus.StatusBadge} (schannel.dll: {tlsStatus.SchannelDllVersion ?? "N/A"}, {tlsStatus.UpdateDetail})");
                sb.AppendLine($"SHA-2 Signing   : {sha2Status.StatusBadge} (wintrust.dll: {sha2Status.WintrustVersion}, crypt32.dll: {sha2Status.Crypt32Version})");
                sb.AppendLine($"POSReady 2009   : {(posReady ? "Enabled" : "Disabled / Not Applied")}");
                sb.AppendLine($"exFAT (KB955704): {PackageCatalog.FormatStatusBadge(exfat.Status)} (exfat.sys: {exfat.ExFatDriverVersion ?? "N/A"}, MUI: {(exfat.IsMuiSystem ? "Yes" : "No")})");
                sb.AppendLine($"MS17-010        : {PackageCatalog.FormatStatusBadge(ms17.Status)} (srv.sys: {ms17.CurrentComponentVersion ?? "N/A"})");
                sb.AppendLine($"MSI 4.5         : {PackageCatalog.FormatStatusBadge(msi45.Status)} (msi.dll: {msi45.CurrentComponentVersion ?? "N/A"})");
                sb.AppendLine();
                sb.AppendLine("[3. RUNTIMES & UTILITIES]");
                sb.AppendLine($"DirectX 9.0c    : {(runtimes.IsDirectX9Installed ? "Installed" : "Missing")}");
                sb.AppendLine($"VC++ Runtimes   : 2005={(runtimes.IsVc2005Installed ? "OK" : "Missing")}, 2008={(runtimes.IsVc2008Installed ? "OK" : "Missing")}, 2010={(runtimes.IsVc2010Installed ? "OK" : "Missing")}, 2012={(runtimes.IsVc2012Installed ? "OK" : "Missing")}, 2013={(runtimes.IsVc2013Installed ? "OK" : "Missing")}, 2015-2019={(runtimes.IsVc2015_2019Installed ? "OK" : "Missing")}");
                sb.AppendLine($".NET Framework  : 3.5 SP1={(runtimes.IsNet35Installed ? "OK" : "Missing")}, 4.0={(runtimes.IsNet40Installed ? "OK" : "Missing")}");
                sb.AppendLine($"7-Zip           : {PackageCatalog.FormatStatusBadge(sevenZip.Status)} ({sevenZip.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"LAV Filters     : {PackageCatalog.FormatStatusBadge(lav.Status)} ({lav.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"OpenAL 1.1      : {PackageCatalog.FormatStatusBadge(openAl.Status)} ({openAl.InstalledVersion ?? "N/A"})");
                sb.AppendLine($"XNA 4.0         : {PackageCatalog.FormatStatusBadge(xna.Status)}");
                sb.AppendLine($"IrfanView       : {PackageCatalog.FormatStatusBadge(irfan.Status)} ({irfan.InstalledVersion ?? "N/A"})");
                sb.AppendLine();
                sb.AppendLine("[4. NETWORK & WIRELESS]");
                sb.AppendLine($"Wireless Service: {netReport.WirelessServiceName} -> {netReport.WirelessServiceState}");
                foreach (var a in netReport.AllAdapters)
                {
                    string ip = SanitizeNetworkField(a.Ipv4Addresses, sanitizeSensitiveData, false);
                    string gw = SanitizeNetworkField(a.DefaultGateway, sanitizeSensitiveData, false);
                    string dns = SanitizeNetworkField(a.DnsServers, sanitizeSensitiveData, true);
                    sb.AppendLine($"- {SanitizeTextPath(a.Description, sanitizeSensitiveData)} | {(a.IsWireless ? "Wi-Fi" : "Ethernet")} | Drv: {a.DriverVersion} | IP: {ip} | GW: {gw} | DNS: {dns}");
                }
                sb.AppendLine();
                sb.AppendLine("[5. MISSING / ERRORED HARDWARE DEVICES (PCI/PnP)]");
                if (missingPci.Count == 0)
                {
                    sb.AppendLine("None detected.");
                }
                else
                {
                    foreach (var d in missingPci)
                    {
                        string tag = d.IsUsb3Xhci ? " [USB 3.0 xHCI]" : string.Empty;
                        sb.AppendLine($"- {d.HardwareIdShort} | {d.Name}{tag} | {d.ErrorDescription}");
                    }
                    if (KernelTweaks.HasMissingUsb3Xhci(missingPci))
                    {
                        sb.AppendLine("NOTE: Missing USB 3.0 (xHCI) controller detected. Use USB 2.0 ports or install vendor xHCI driver.");
                    }
                }
            }

            return SanitizeTextPath(sb.ToString(), sanitizeSensitiveData);
        }

        private static string SanitizeNetworkField(string value, bool sanitize, bool keepPublicDns)
        {
            if (string.IsNullOrEmpty(value)) return "Yok";
            if (!sanitize) return value;

            return Ipv4Regex.Replace(value, m =>
            {
                if (keepPublicDns && PublicDnsAllowList.Contains(m.Value))
                    return m.Value;
                return "<REDACTED-IP>";
            });
        }

        private static string SanitizeTextPath(string text, bool sanitize)
        {
            if (string.IsNullOrEmpty(text) || !sanitize) return text;

            string result = text;
            string userName = Environment.UserName;
            string machineName = Environment.MachineName;

            result = Regex.Replace(result, @"(?i)[A-Z]:\\Users\\[^\\/\r\n""]+", "<USER_PROFILE>");
            result = Regex.Replace(result, @"(?i)[A-Z]:\\Documents and Settings\\[^\\/\r\n""]+", "<USER_PROFILE>");

            if (!string.IsNullOrEmpty(machineName) && machineName.Length >= 2)
            {
                result = Regex.Replace(result, Regex.Escape(machineName), "<REDACTED-HOST>", RegexOptions.IgnoreCase);
            }
            if (!string.IsNullOrEmpty(userName) && userName.Length >= 2)
            {
                result = Regex.Replace(result, Regex.Escape(userName), "<REDACTED-USER>", RegexOptions.IgnoreCase);
            }

            return result;
        }

        public static void ShowExportReportDialog(IWin32Window owner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            using (var dlg = new Form())
            {
                dlg.Text = "LegacyLeon — Sistem, Ağ & Uyumluluk Raporu";
                dlg.Size = new Size(460, 235);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = AeroTheme.BgGradientTop;
                dlg.Font = AeroTheme.GetSafeFont(8.5f);

                var lblInfo = new Label
                {
                    Text = "Salt okunur sistem, TLS/POSReady, çalışma zamanı, paket ve ağ özetini dışa aktarır.",
                    Location = new Point(16, 14),
                    Size = new Size(412, 34),
                    ForeColor = AeroTheme.TextDark
                };
                dlg.Controls.Add(lblInfo);

                var rbMd = new RadioButton
                {
                    Text = "Markdown (.md) — GitHub Issue / dokümantasyon için önerilir",
                    Location = new Point(18, 54),
                    Size = new Size(410, 22),
                    Checked = true,
                    ForeColor = AeroTheme.TextDark
                };
                dlg.Controls.Add(rbMd);

                var rbTxt = new RadioButton
                {
                    Text = "Düz Metin (.txt)",
                    Location = new Point(18, 78),
                    Size = new Size(410, 22),
                    ForeColor = AeroTheme.TextDark
                };
                dlg.Controls.Add(rbTxt);

                var chkSanitize = new CheckBox
                {
                    Text = "Kişisel bilgileri maskele (Bilgisayar adı, kullanıcı adı, yerel IP/ağ geçidi)",
                    Location = new Point(18, 108),
                    Size = new Size(416, 32),
                    Checked = true,
                    ForeColor = AeroTheme.HeaderAccentDark,
                    Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold)
                };
                dlg.Controls.Add(chkSanitize);

                var btnSave = new Button
                {
                    Text = "Raporu Kaydet...",
                    Location = new Point(16, 152),
                    Size = new Size(140, 30),
                    Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold)
                };
                btnSave.Click += (s, e) =>
                {
                    bool isMd = rbMd.Checked;
                    using (var sfd = new SaveFileDialog())
                    {
                        sfd.Filter = isMd ? "Markdown Dosyası (*.md)|*.md" : "Metin Dosyası (*.txt)|*.txt";
                        sfd.FileName = isMd
                            ? $"LegacyLeon_Report_{DateTime.Now:yyyyMMdd_HHmm}.md"
                            : $"LegacyLeon_Report_{DateTime.Now:yyyyMMdd_HHmm}.txt";

                        if (sfd.ShowDialog(dlg) == DialogResult.OK)
                        {
                            try
                            {
                                string report = GenerateReport(isMd, chkSanitize.Checked);
                                File.WriteAllText(sfd.FileName, report, Encoding.UTF8);
                                logger($"[RAPOR] Sistem raporu kaydedildi: '{sfd.FileName}' (Maskeleme: {(chkSanitize.Checked ? "Açık" : "Kapalı")})", LogLevel.Success);
                                dlg.Close();
                            }
                            catch (Exception ex)
                            {
                                logger($"[HATA] Rapor kaydedilemedi: {ex.Message}", LogLevel.Error);
                            }
                        }
                    }
                };
                dlg.Controls.Add(btnSave);

                var btnCopy = new Button
                {
                    Text = "Panoya Kopyala",
                    Location = new Point(166, 152),
                    Size = new Size(132, 30)
                };
                btnCopy.Click += (s, e) =>
                {
                    try
                    {
                        string report = GenerateReport(rbMd.Checked, chkSanitize.Checked);
                        Clipboard.SetText(report, TextDataFormat.UnicodeText);
                        logger($"[RAPOR] Sistem raporu panoya kopyalandı (Maskeleme: {(chkSanitize.Checked ? "Açık" : "Kapalı")}).", LogLevel.Success);
                        dlg.Close();
                    }
                    catch (ExternalException ex)
                    {
                        logger($"[UYARI] Pano kilitli olduğu için rapor kopyalanamadı (0x{ex.ErrorCode:X8}).", LogLevel.Warning);
                    }
                    catch (Exception ex)
                    {
                        logger($"[HATA] Rapor kopyalanamadı: {ex.Message}", LogLevel.Error);
                    }
                };
                dlg.Controls.Add(btnCopy);

                var btnClose = new Button
                {
                    Text = "Kapat",
                    Location = new Point(338, 152),
                    Size = new Size(90, 30),
                    DialogResult = DialogResult.Cancel
                };
                dlg.Controls.Add(btnClose);
                dlg.CancelButton = btnClose;

                dlg.ShowDialog(owner);
            }
        }
    }
}
