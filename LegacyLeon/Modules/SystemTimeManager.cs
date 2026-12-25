using System;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LegacyLeon.Modules
{
    public class ClockStatusInfo
    {
        public DateTime LocalNow { get; set; }
        public DateTime UtcNow { get; set; }
        public bool IsSevereClockSkewSuspected { get; set; }
        public string SummaryText { get; set; }
    }

    /// <summary>
    /// Detects severe CMOS clock skew (common after depleted CR2032 batteries on XP/Vista systems)
    /// and provides a zero-dependency RFC 4330 UDP:123 SNTP query and confirmation-gated UTC sync.
    /// </summary>
    public static class SystemTimeManager
    {
        public const string DefaultSntpServer = "pool.ntp.org";

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetSystemTime(ref SYSTEMTIME st);

        /// <summary>
        /// Performs a read-only sanity check against the local system clock to flag depleted-CMOS date drift.
        /// </summary>
        public static ClockStatusInfo EvaluateClockStatus()
        {
            DateTime localNow = DateTime.Now;
            DateTime utcNow = DateTime.UtcNow;
            bool skewed = utcNow.Year < 2025 || utcNow.Year > 2035;

            string summary = skewed
                ? $"[UYARI] Sistem saati anormal görünüyor (Yerel: {localNow:yyyy-MM-dd HH:mm:ss} | UTC: {utcNow:yyyy-MM-dd HH:mm:ss}). " +
                  "Boşalmış CMOS pili veya yanlış tarih/saat HTTPS/TLS sertifikalarını ve Authenticode doğrulamasını bozar."
                : $"[OK] Sistem saati makul aralıkta (Yerel: {localNow:yyyy-MM-dd HH:mm:ss} | UTC: {utcNow:yyyy-MM-dd HH:mm:ss}). " +
                  "İsterseniz aşağıdaki SNTP kontrolü ile ağ saatine göre sapmayı salt okunur ölçebilirsiniz.";

            return new ClockStatusInfo
            {
                LocalNow = localNow,
                UtcNow = utcNow,
                IsSevereClockSkewSuspected = skewed,
                SummaryText = summary
            };
        }

        /// <summary>
        /// Queries an SNTP server over pure UDP port 123 (RFC 4330, .NET 4.0 compatible) and returns UTC time.
        /// Performs no system modifications.
        /// </summary>
        public static bool QuerySntpUtcTime(
            string ntpServer,
            int timeoutMs,
            out DateTime networkUtc,
            out string error)
        {
            networkUtc = DateTime.MinValue;
            error = null;

            string host = string.IsNullOrEmpty(ntpServer) || string.IsNullOrEmpty(ntpServer.Trim())
                ? DefaultSntpServer
                : ntpServer.Trim();

            if (timeoutMs < 1000) timeoutMs = 1000;
            if (timeoutMs > 15000) timeoutMs = 15000;

            IPAddress targetIp = null;
            try
            {
                IPAddress[] addresses = Dns.GetHostAddresses(host);
                if (addresses == null || addresses.Length == 0)
                {
                    error = $"'{host}' için IP adresi çözümlenemedi.";
                    return false;
                }

                // Prefer IPv4 for legacy Windows XP / Vista network stacks
                foreach (IPAddress ip in addresses)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork)
                    {
                        targetIp = ip;
                        break;
                    }
                }
                if (targetIp == null)
                {
                    targetIp = addresses[0];
                }
            }
            catch (Exception ex)
            {
                error = $"DNS çözümleme hatası ({host}): {ex.Message}";
                return false;
            }

            UdpClient udp = null;
            try
            {
                var ntpData = new byte[48];
                // LI = 0 (no warning), VN = 3 (IPv4/RFC 4330 compatible), Mode = 3 (Client)
                ntpData[0] = 0x1B;

                var endPoint = new IPEndPoint(targetIp, 123);
                udp = new UdpClient(targetIp.AddressFamily);
                udp.Client.SendTimeout = timeoutMs;
                udp.Client.ReceiveTimeout = timeoutMs;

                udp.Send(ntpData, ntpData.Length, endPoint);
                IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                if (targetIp.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    remoteEp = new IPEndPoint(IPAddress.IPv6Any, 0);
                }

                byte[] response = udp.Receive(ref remoteEp);
                if (response == null || response.Length < 48)
                {
                    error = "SNTP sunucusundan eksik veya geçersiz yanıt alındı (< 48 bayt).";
                    return false;
                }

                int mode = response[0] & 0x07;
                int stratum = response[1];
                if (mode != 4 || stratum < 1 || stratum > 15)
                {
                    error = $"SNTP yanıtı geçersiz (Mod: {mode}, Stratum: {stratum}).";
                    return false;
                }

                // Transmit Timestamp (bytes 40..47): seconds since 1900-01-01 00:00:00 UTC
                ulong intPart =
                    ((ulong)response[40] << 24) |
                    ((ulong)response[41] << 16) |
                    ((ulong)response[42] << 8) |
                    response[43];

                ulong fractPart =
                    ((ulong)response[44] << 24) |
                    ((ulong)response[45] << 16) |
                    ((ulong)response[46] << 8) |
                    response[47];

                if (intPart == 0)
                {
                    error = "SNTP sunucusu sıfır zaman damgası döndürdü.";
                    return false;
                }

                ulong milliseconds = (intPart * 1000UL) + ((fractPart * 1000UL) / 0x100000000UL);
                DateTime epoch = new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                networkUtc = epoch.AddMilliseconds(milliseconds);
                return true;
            }
            catch (SocketException ex)
            {
                error = $"SNTP UDP:123 bağlantı hatası ({host} / {targetIp}): {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                error = $"SNTP sorgu hatası ({host}): {ex.Message}";
                return false;
            }
            finally
            {
                if (udp != null)
                {
                    try { udp.Close(); } catch { }
                }
            }
        }

        /// <summary>
        /// Performs a read-only SNTP clock drift check and logs local UTC, network UTC, and drift.
        /// </summary>
        public static bool CheckSntpDrift(string ntpServer, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            string host = string.IsNullOrEmpty(ntpServer) || string.IsNullOrEmpty(ntpServer.Trim())
                ? DefaultSntpServer
                : ntpServer.Trim();

            logger($"[SNTP] Salt okunur zaman sapması sorgulanıyor: {host} (UDP:123)...", LogLevel.Info);

            DateTime netUtc;
            string error;
            if (!QuerySntpUtcTime(host, 4000, out netUtc, out error))
            {
                logger($"[UYARI] SNTP sorgusu başarısız: {error}", LogLevel.Warning);
                return false;
            }

            DateTime localUtc = DateTime.UtcNow;
            TimeSpan drift = netUtc - localUtc;
            double absSec = Math.Abs(drift.TotalSeconds);

            string summary =
                $"[SNTP] Sunucu: {host} | Yerel UTC: {localUtc:yyyy-MM-dd HH:mm:ss} | " +
                $"Ağ UTC: {netUtc:yyyy-MM-dd HH:mm:ss} | Sapma: {(drift.TotalSeconds >= 0 ? "+" : "-")}{Math.Abs(drift.TotalSeconds):F1} sn";

            if (absSec >= 300)
            {
                logger(summary + " (YÜKSEK SAPMA — TLS/Authenticode doğrulaması etkilenebilir!)", LogLevel.Warning);
            }
            else if (absSec >= 5)
            {
                logger(summary + " (Orta düzey sapma tespit edildi.)", LogLevel.Warning);
            }
            else
            {
                logger(summary + " (Saat senkronize.)", LogLevel.Success);
            }

            return true;
        }

        /// <summary>
        /// Synchronizes the Windows UTC system clock with an SNTP server after Administrator verification
        /// and explicit user confirmation. Logs both old and new UTC timestamps and drift.
        /// </summary>
        public static bool SyncSystemClockWithSntp(
            Control uiOwner,
            string ntpServer,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("SNTP Sistem Saati Eşitleme", logger))
                return false;

            string host = string.IsNullOrEmpty(ntpServer) || string.IsNullOrEmpty(ntpServer.Trim())
                ? DefaultSntpServer
                : ntpServer.Trim();

            logger($"[SNTP] Saat eşitleme öncesi {host} (UDP:123) sorgulanıyor...", LogLevel.Info);

            DateTime netUtc;
            string error;
            if (!QuerySntpUtcTime(host, 4000, out netUtc, out error))
            {
                logger($"[HATA] SNTP sunucusuna ulaşılamadığı için sistem saati değiştirilmedi: {error}", LogLevel.Error);
                return false;
            }

            DateTime oldUtc = DateTime.UtcNow;
            TimeSpan drift = netUtc - oldUtc;
            string driftText = $"{(drift.TotalSeconds >= 0 ? "+" : "-")}{Math.Abs(drift.TotalSeconds):F1} saniye";

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "SNTP Sistem Saati Eşitleme (UTC)",
                Version = $"Sunucu: {host} (UDP:123)",
                TargetOs = "Windows Çekirdek Saati (SetSystemTime)",
                Architecture = "Win32 kernel32.dll",
                ChangeSummary =
                    $"Mevcut Yerel UTC: {oldUtc:yyyy-MM-dd HH:mm:ss}\r\n" +
                    $"SNTP Ağ UTC:      {netUtc:yyyy-MM-dd HH:mm:ss}\r\n" +
                    $"Fark (Sapma):     {driftText}\r\n\r\n" +
                    "Onaylarsanız sistem UTC saati güncellenecek ve eski/yeni UTC farkı aktivite günlüğüne kaydedilecektir. Saat dilimi (Time Zone) değiştirilmez.",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı SNTP sistem saati güncellemesini iptal etti.", LogLevel.Info);
                return false;
            }

            var st = new SYSTEMTIME
            {
                wYear = (ushort)netUtc.Year,
                wMonth = (ushort)netUtc.Month,
                wDayOfWeek = (ushort)netUtc.DayOfWeek,
                wDay = (ushort)netUtc.Day,
                wHour = (ushort)netUtc.Hour,
                wMinute = (ushort)netUtc.Minute,
                wSecond = (ushort)netUtc.Second,
                wMilliseconds = (ushort)netUtc.Millisecond
            };

            if (!SetSystemTime(ref st))
            {
                int win32Err = Marshal.GetLastWin32Error();
                logger($"[HATA] SetSystemTime başarısız oldu (Win32 Hata Kodu: {win32Err}).", LogLevel.Error);
                return false;
            }

            DateTime updatedUtc = DateTime.UtcNow;
            logger(
                $"[BAŞARILI] Sistem UTC saati güncellendi | Eski UTC: {oldUtc:yyyy-MM-dd HH:mm:ss} -> " +
                $"Yeni UTC: {updatedUtc:yyyy-MM-dd HH:mm:ss} | Uygulanan Fark: {driftText} (Sunucu: {host})",
                LogLevel.Success);
            return true;
        }
    }
}
