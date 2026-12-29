using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public enum Tls12SupportState
    {
        Passive = 0,
        PartialUpdateMissing = 1,
        Enabled = 2
    }

    public class Sha2CodeSigningStatusInfo
    {
        public bool IsReady { get; set; }
        public string StatusBadge { get; set; }
        public string WintrustVersion { get; set; }
        public string Crypt32Version { get; set; }
        public string DetailSummary { get; set; }
        public string GuidanceText { get; set; }
    }

    public class Tls12StatusInfo
    {
        public Tls12SupportState State { get; set; }
        public bool IsRegistryConfigured { get; set; }
        public bool HasOsTls12Update { get; set; }
        public bool IsKb4019276Required { get; set; }
        public string SchannelDllVersion { get; set; }
        public string UpdateDetail { get; set; }
        public string StatusBadge { get; set; }
        public string DetailSummary { get; set; }
    }

    /// <summary>
    /// Manages modern Root Certificate Authorities, SCHANNEL TLS 1.2/1.1 activation,
    /// and Windows Update restoration (POSReady 2009 & Legacy Update).
    /// Includes Administrator privilege verification, OS eligibility gating, and registry backups.
    /// </summary>
    public static class CertManager
    {
        #region Authentic Embedded Root Certificates (Base64 DER)

        // Let's Encrypt ISRG Root X1 (Thumbprint: CABD2A79A1076A31F21D253635CB039D4329A5E8)
        private const string ISRG_ROOT_X1_B64 =
            "MIIFazCCA1OgAwIBAgIRAIIQz7DSQONZRGPgu2OCiwAwDQYJKoZIhvcNAQELBQAwTzELMAkGA1UE" +
            "BhMCVVMxKTAnBgNVBAoTIEludGVybmV0IFNlY3VyaXR5IFJlc2VhcmNoIEdyb3VwMRUwEwYDVQQD" +
            "EwxJU1JHIFJvb3QgWDEwHhcNMTUwNjA0MTEwNDM4WhcNMzUwNjA0MTEwNDM4WjBPMQswCQYDVQQG" +
            "EwJVUzEpMCcGA1UEChMgSW50ZXJuZXQgU2VjdXJpdHkgUmVzZWFyY2ggR3JvdXAxFTATBgNVBAMT" +
            "DElTUkcgUm9vdCBYMTCCAiIwDQYJKoZIhvcNAQEBBQADggIPADCCAgoCggIBAK3oJHP0FDfzm54r" +
            "Vygch77ct984kIxuPOZXoHj3dcKi/vVqbvYATyjb3miGbESTtrFj/RQSa78f0uoxmyF+0TM8ukj1" +
            "3Xnfs7j/EvEhmkvBioZxaUpmZmyPfjxwv60pIgbz5MDmgK7iS4+3mX6UA5/TR5d8mUgjU+g4rk8K" +
            "b4Mu0UlXjIB0ttov0DiNewNwIRt18jA8+o+u3dpjq+sWT8KOEUt+zwvo/7V3LvSye0rgTBIlDHCNA" +
            "ymg4VMk7BPZ7hm/ELNKjD+Jo2FR3qyHB5T0Y3HsLuJvW5iB4YlcNHlsdu87kGJ55tukmi8mxdAQ4" +
            "Q7e2RCOFvu396j3x+UCB5iPNgiV5+I3lg02dZ77DnKxHZu8A/lJBdiB3QW0KtZB6awBdpUKD9jf1" +
            "b0SHzUvKBds0pjBqAlkd25HN7rOrFleaJ1/ctaJxQZBKT5ZPt0m9STJEadao0xAH0ahmbWnOlFuhj" +
            "uefXKnEgV4We0+UXgVCwOPjdAvBbI+e0ocS3MFEvzG6uBQE3xDk3SzynTnjh8BCNAw1FtxNrQHus" +
            "EwMFxIt4I7mKZ9YIqioymCzLq9gwQbooMDQaHWBfEbwrbwqHyGO0aoSCqI3Haadr8faqU9GY/rOP" +
            "Nk3sgrDQoo//fb4hVC1CLQJ13hef4Y53CIrU7m2Ys6xt0nUW7/vGT1M0NPAgMBAAGjQjBAMA4GA1" +
            "UdDwEB/wQEAwIBBjAPBgNVHRMBAf8EBTADAQH/MB0GA1UdDgQWBBR5tFnme7bl5AFzgAiIyBpY9um" +
            "bbjANBgkqhkiG9w0BAQsFAAOCAgEAVR9YqbyyqFDQDLHYGmkgJykIrGF1XIpu+ILlaS/V9lZLubhz" +
            "EFnTIZd+50xx+7LSYK05qAvqFyFWhfFQDlnrzuBZ6brJFe+GnY+EgPbk6ZGQ3BebYhtF8GaV0nxv" +
            "wuo77x/Py9auJ/GpsMiu/X1+mvoiBOv/2X/qkSsisRcOj/KKNFtY2PwByVS5uCbMiogziUwthDyC" +
            "3+6WVwW6LLv3xLfHTjuCvjHIInNzktHCgKQ5ORAzI4JMPJ+GslWYHb4phowim57iaztXOoJwTdwJ" +
            "x4nLCgdNbOhdjsnvzqvHu7UrTkXWStAmzOVyyghqpZXjFaH3pO3JLF+l+/+sKAIuvtd7u+Nxe5AW" +
            "0wdeRlN8NwdCjNPElpzVmbUq4JUagEiuTDkHzsxHpFKVK7q4+63SM1N95R1NbdWhscdCb+ZAJzVc" +
            "oyi3B43njTOQ5yOf+1CceWxG1bQVs5ZufpsMljq4Ui0/1lvh+wjChP4kqKOJ2qxq4RgqsahDYVvT" +
            "H9w7jXbyLeiNdd8XM2w9U/t7y0Ff/9yi0GE44Za4rF2LN9d11TPAmRGunUHBcnWEvgJBQl9nJEiU" +
            "0Zsnvgc/ubhPgXRR4Xq37Z0j4r7g1SgEEzwxA57demyPxgcYxn/eR44/KJ4EBs+lVDR3veyJm+kX" +
            "Q99b21/+jh5Xos1AnX5iItreGCc=";

        // DigiCert Global Root G2 (Thumbprint: DF3C24F9BFD666761B268073FE06D1CC8D4F82A4)
        private const string DIGICERT_GLOBAL_ROOT_G2_B64 =
            "MIIDjjCCAnagAwIBAgIQAzrx5qcRqaC7KGSxHQn65TANBgkqhkiG9w0BAQsFADBhMQswCQYDVQQG" +
            "EwJVUzEVMBMGA1UEChMMRGlnaUNlcnQgSW5jMRkwFwYDVQQLExB3d3cuZGlnaWNlcnQuY29tMSAw" +
            "HgYDVQQDExdEaWdpQ2VydCBHbG9iYWwgUm9vdCBHMjAeFw0xMzA4MDExMjAwMDBaFw0zODAxMTUx" +
            "MjAwMDBaMGExCzAJBgNVBAYTAlVTMRUwEwYDVQQKEwxEaWdpQ2VydCBJbmMxGTAXBgNVBAsTEHd3" +
            "dy5kaWdpY2VydC5jb20xIDAeBgNVBAMTF0RpZ2lDZXJ0IEdsb2JhbCBSb290IEcyMIIBIjANBgkq" +
            "hkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAuzfNNNx7a8myaJCtSnX/RrohCgiN9RlUyfuI2/Ou8jqJ" +
            "kTx65qsGGmvPrC3oXgkkRLpimn7Wo6h+4FR1IAWsULecYxpsMNzaHxmx1x7e/dfgy5SDN67sH0NO" +
            "3Xss0r0upS/kqbitOtSZpLYl6ZtrAGCSYP9PIUkY92eQq2EGnI/yuum06ZIya7XzV+hdG82MHauV" +
            "BJVJ8zUtluNJbd134/tJS7SsVQepj5WztCO7TG1F8PapspUwtP1MVYwnSlcUfIKdzXOS0xZKBgyM" +
            "UNGPHgm+F6HmIcr9g+UQvIOlCsRnKPZzFBQ9RnbDhxSJITRNrw9FDKZJobq7nMWxM4MphQIDAQAB" +
            "o0IwQDAPBgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwIBhjAdBgNVHQ4EFgQUTiJUIBiV5uNu" +
            "5g/6+rkS7QYXjzkwDQYJKoZIhvcNAQELBQADggEBAGBnKJRvDkhj6zHd6mcY1Yl9PMWLSn/pvtsr" +
            "F9+wX3N3KjITOYFnQoQj8kVnNeyIv/iPsGEMNKSuIEyExtv4NeF22d+mQrvHRAiGfzZ0JFrabA0U" +
            "WTW98kndth/Jsw1HKj2ZL7tcu7XUIOGZX1NGFdtom/DzMNU+MeKNhJ7jitralj41E6Vf8PlwUHBH" +
            "QRFXGU7Aj64GxJUTFy8bJZ918rGOmaFvE7FBcf6IKshPECBV1/MUReXgRPTqh5Uykw7+U0b6LJ3/" +
            "iyK5S9kJRaTepLiaWN0bfVKfjllDiIGknibVb63dDcY3fe0Dkhvld1927jyNxF1WW6LZZm6zNTfl" +
            "MrY=";

        // USERTrust RSA Certification Authority (Sectigo Primary Root, Thumbprint: 2B8F1B57330DBBA2D07A6C51F70EE90DDAB9AD8E)
        private const string SECTIGO_USERTRUST_RSA_B64 =
            "MIIF3jCCA8agAwIBAgIQAf1tMPyjylGoG7xkDjUDLTANBgkqhkiG9w0BAQwFADCBiDELMAkGA1UE" +
            "BhMCVVMxEzARBgNVBAgTCk5ldyBKZXJzZXkxFDASBgNVBAcTC0plcnNleSBDaXR5MR4wHAYDVQQK" +
            "ExVUaGUgVVNFUlRSVVNUIE5ldHdvcmsxLjAsBgNVBAMTJVVTRVJUcnVzdCBSU0EgQ2VydGlmaWNh" +
            "dGlvbiBBdXRob3JpdHkwHhcNMTAwMjAxMDAwMDAwWhcNMzgwMTE4MjM1OTU5WjCBiDELMAkGA1UE" +
            "BhMCVVMxEzARBgNVBAgTCk5ldyBKZXJzZXkxFDASBgNVBAcTC0plcnNleSBDaXR5MR4wHAYDVQQK" +
            "ExVUaGUgVVNFUlRSVVNUIE5ldHdvcmsxLjAsBgNVBAMTJVVTRVJUcnVzdCBSU0EgQ2VydGlmaWNh" +
            "dGlvbiBBdXRob3JpdHkwggIiMA0GCSqGSIb3DQEBAQUAA4ICDwAwggIKAoICAQCAEmUXNg7D2wiz" +
            "0KxXDXbtzSfTTK1Qg2HiqiBNCS1kCdzOiZ/MPans9s/B3PHTsdZ7NygRK0faOca8Ohm0X6a9fZ2j" +
            "Y0K2dvKpOyuR+OJv0OwWIJAJPuLodMkYtJHUYmTbf6MG8YgYapAiPLz+E/CHFHv25B+O1ORRxhFn" +
            "RghRy4YUVD+8M/5+bJz/Fp0YvVGONaanZshyZ9shZrHUm3gDwFA66Mzw3LyeTP6vBZY1H1dat//O" +
            "+T23LLb2VN3I5xI6Ta5MirdcmrS3ID3KfyI0rn47aGYBROcBTkZTmzNg95S+UzeQc0PzMsNT79uq" +
            "/nROacdrjGCT3sTHDN/hMq7MkztReJVni+49Vv4M0GkPGw/zJSZrM233bkf6c0Plfg6lZrEpfDKE" +
            "Y1WJxA3Bk1QwGROs0303p+tdOmw1XNtB1xLaqUkL39iAigmTYo61Zs8liM2EuLE/pDkP2QKe6xJM" +
            "lXzzawWpXhaDzLhn4ugTncxbgtNMs+1b/97lc6wjOy0AvzVVdAlJ2ElYGn+SNuZRkg7zJn0cTRe8" +
            "yexDJtC/QV9AqURE9JnnV4eeUB9XVKg+/XRjL7FQZQnmWEIuQxpMtPAlR1n6BB6T1CZGSlCBst6+" +
            "eLf8ZxXhyVeEHg9j1uliutZfVS7qXMYoCAQlObgOK6nyTJccBz8NUvXt7y+CDwIDAQABo0IwQDAd" +
            "BgNVHQ4EFgQUU3m/WqorSs9UgOHYm8Cd8rIDZsswDgYDVR0PAQH/BAQDAgEGMA8GA1UdEwEB/wQF" +
            "MAMBAf8wDQYJKoZIhvcNAQEMBQADggIBAFzUfA3P9wF9QZllDHPFUp/L+M+ZBn8b2kMVn54CVVeW" +
            "FPFSPCeHlCjtHzoBN6J2/FNQwISbxmtOuowhT6KOVWKR82kV2LyI48SqC/3vqOlLVSoGIG1VeCkZ" +
            "7l8wXEskEVX/JJpuXior7gtNn3/3ATiUFJVDBwn7YKnuHKsSjKCaXqeYalltiz8I+8jRRa8YFWSQ" +
            "Eg9zKC7F4iRO/Fjs8PRF/iKz6y+O0tlFYQXBl2+odnKPi4w2r78NBc5xjeambx9spnFixdjQg3IM" +
            "8WcRiQycE0xyNN+81XHfqnHd4blsjDwSXWXavVcStkNr/+XeTWYRUc+ZruwXtuhxkYzeSf7dNXGi" +
            "FSeUHM9h4ya7b6NnJSFd5t0dCy5oGzuCr+yDZ4XUmFF0sbmZgIn/f3gZXHlKYC6SQK5MNyosycdi" +
            "yA5d9zZbyuAlJQG03RoHnHcAP9Dc1ew91Pq7P8yF1m9/qS3fuQL39ZeatTXaw2ewh0qpKJ4jjv9c" +
            "J2vhsE/zB+4ALtRZh8tSQZXq9EfX7mRBVXyNWQKV3WKdwrnuWih0hKWbt5DHDAff9Yk2dDLWKMGw" +
            "sAvgnEzDHNb842m1R0aBL6KCq9NjRHDEjf8tM7qtj3u1cIiuPhnPQCjY/MiQu12ZIvVS5ljFH4gx" +
            "Q+6IHdfGjjxDah2nGN59PRbxYvnKkKj9";

        #endregion

        /// <summary>
        /// Imports modern Root CA certificates (Let's Encrypt ISRG Root X1, DigiCert Global Root G2,
        /// and Sectigo USERTrust RSA) directly into the Windows LocalMachine\Root store.
        /// </summary>
        public static bool ImportEmbeddedRootCertificates(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Kök Sertifikaları Güncelleme", logger))
                return false;

            logger("[SERTİFİKA] LocalMachine\\Root sertifika deposu açılıyor...", LogLevel.Info);

            X509Store store = null;
            try
            {
                store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
                store.Open(OpenFlags.ReadWrite);

                var certsToInstall = new[]
                {
                    new { Name = "Let's Encrypt ISRG Root X1", B64 = ISRG_ROOT_X1_B64 },
                    new { Name = "DigiCert Global Root G2", B64 = DIGICERT_GLOBAL_ROOT_G2_B64 },
                    new { Name = "Sectigo USERTrust RSA Root CA", B64 = SECTIGO_USERTRUST_RSA_B64 }
                };

                int successCount = 0;

                foreach (var item in certsToInstall)
                {
                    try
                    {
                        byte[] rawBytes = Convert.FromBase64String(item.B64);
                        var cert = new X509Certificate2(rawBytes);

                        // Check if already present by thumbprint
                        bool alreadyExists = false;
                        foreach (var existing in store.Certificates)
                        {
                            if (string.Equals(existing.Thumbprint, cert.Thumbprint, StringComparison.OrdinalIgnoreCase))
                            {
                                alreadyExists = true;
                                break;
                            }
                        }

                        if (alreadyExists)
                        {
                            logger($"[SERTİFİKA] Zaten mevcut: {item.Name} ({cert.Thumbprint})", LogLevel.Info);
                            successCount++;
                        }
                        else
                        {
                            store.Add(cert);
                            logger($"[BAŞARILI] Kök sertifika eklendi: {item.Name} ({cert.Thumbprint})", LogLevel.Success);
                            successCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        logger($"[HATA] '{item.Name}' içe aktarılamadı: {ex.Message}", LogLevel.Error);
                    }
                }

                if (successCount == certsToInstall.Length)
                {
                    logger($"[BAŞARILI] Sertifika güncellemesi tamamlandı ({successCount}/{certsToInstall.Length} kök sertifika doğrulandı).", LogLevel.Success);
                    return true;
                }
                else if (successCount > 0)
                {
                    logger($"[UYARI] Sertifika güncellemesi kısmen tamamlandı ({successCount}/{certsToInstall.Length}).", LogLevel.Warning);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Kök sertifika deposuna erişilemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
            finally
            {
                store?.Close();
            }
        }

        /// <summary>
        /// Executes rootsupd.exe (Microsoft Root Certificates Update package for legacy OS) if present.
        /// </summary>
        public static bool RunRootsUpdatePackage(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("rootsupd.exe Paket Kurulumu", logger))
                return false;

            string rootsupdPath = ProcessRunner.ResolveToolPath("rootsupd.exe");
            if (string.IsNullOrEmpty(rootsupdPath))
            {
                rootsupdPath = ProcessRunner.ResolveToolPath(@"rootsupd\rootsupd.exe");
            }

            if (!string.IsNullOrEmpty(rootsupdPath) && File.Exists(rootsupdPath))
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "rootsupd_ext_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(tempDir);
                try
                {
                    // Extract first so we can explicitly invoke updroots.exe or import extracted .sst stores
                    string extractArgs = $"/Q /C /T:\"{tempDir}\"";
                    bool extracted = ProcessRunner.ExecuteTool(rootsupdPath, extractArgs, "Microsoft Root Certificates Extraction (rootsupd.exe)", logger);
                    if (!extracted)
                    {
                        logger("[HATA] rootsupd.exe içeriği çıkarılamadı; sertifikalar güncellenmedi.", LogLevel.Error);
                        return false;
                    }

                    string updrootsExe = Path.Combine(tempDir, "updroots.exe");
                    string[] knownSst = { "authroots.sst", "updroots.sst", "roots.sst", "delroots.sst" };
                    var existingSsts = new List<string>();
                    foreach (string s in knownSst)
                    {
                        string p = Path.Combine(tempDir, s);
                        if (File.Exists(p)) existingSsts.Add(s);
                    }

                    if (File.Exists(updrootsExe) && existingSsts.Count > 0)
                    {
                        int applied = 0;
                        bool anyFailed = false;
                        foreach (string sstName in existingSsts)
                        {
                            string sstPath = Path.Combine(tempDir, sstName);
                            string updArgs = sstName.Equals("roots.sst", StringComparison.OrdinalIgnoreCase)
                                ? $"-l \"{sstPath}\""
                                : sstName.Equals("delroots.sst", StringComparison.OrdinalIgnoreCase)
                                    ? $"-d \"{sstPath}\""
                                    : $"\"{sstPath}\"";

                            if (ProcessRunner.ExecuteTool(updrootsExe, updArgs, $"updroots.exe ({sstName})", logger))
                            {
                                applied++;
                            }
                            else
                            {
                                anyFailed = true;
                            }
                        }

                        if (applied > 0 && !anyFailed)
                        {
                            logger($"[BAŞARILI] rootsupd.exe içinden {applied} sertifika deposu updroots.exe ile uygulandı.", LogLevel.Success);
                            return true;
                        }

                        logger($"[UYARI] updroots.exe işlemi kısmen veya tamamen başarısız oldu (Uygulanan: {applied}/{existingSsts.Count}).", LogLevel.Warning);
                        return false;
                    }

                    // Allowlist strictly trusted root stores — never import delroots.sst or disallowed*.sst into Root
                    string[] allowedRootSsts = { "roots.sst", "authroots.sst" };
                    var safeSstFiles = new List<string>();
                    foreach (string allowed in allowedRootSsts)
                    {
                        string candidate = Path.Combine(tempDir, allowed);
                        if (File.Exists(candidate)) safeSstFiles.Add(candidate);
                    }

                    if (safeSstFiles.Count > 0)
                    {
                        int totalAdded = 0;
                        X509Store rootStore = null;
                        try
                        {
                            rootStore = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
                            rootStore.Open(OpenFlags.ReadWrite);
                            foreach (string sstFile in safeSstFiles)
                            {
                                var coll = new X509Certificate2Collection();
                                coll.Import(sstFile);
                                foreach (X509Certificate2 cert in coll)
                                {
                                    rootStore.Add(cert);
                                    totalAdded++;
                                }
                            }
                            logger($"[BAŞARILI] Çıkarılan güvenilen .sst dosyalarından (roots.sst / authroots.sst) {totalAdded} sertifika LocalMachine\\Root deposuna aktarıldı.", LogLevel.Success);
                            return totalAdded > 0;
                        }
                        finally
                        {
                            rootStore?.Close();
                        }
                    }

                    // Fallback: run package directly without /C if it is a self-installing wrapper
                    logger("[BİLGİ] Çıkarılan klasörde updroots.exe veya .sst bulunamadı; rootsupd.exe doğrudan /Q /R:N ile çalıştırılıyor...", LogLevel.Info);
                    return ProcessRunner.ExecuteTool(rootsupdPath, "/Q /R:N", "Microsoft Root Certificates Update (rootsupd.exe)", logger);
                }
                catch (Exception ex)
                {
                    logger($"[HATA] rootsupd.exe uygulanırken hata oluştu: {ex.Message}", LogLevel.Error);
                    return false;
                }
                finally
                {
                    try
                    {
                        if (Directory.Exists(tempDir))
                            Directory.Delete(tempDir, true);
                    }
                    catch { }
                }
            }
            else
            {
                logger("[UYARI] 'tools\\' klasöründe 'rootsupd.exe' bulunamadı.", LogLevel.Warning);
                logger("[BİLGİ] Dahili gömülü sertifika paketleri yükleniyor...", LogLevel.Info);
                return ImportEmbeddedRootCertificates(logger);
            }
        }

        /// <summary>
        /// Applies the POSReady 2009 registry hack strictly on 32-bit Windows XP SP3 systems,
        /// allowing Windows Update to deliver security patches released up to April 2019.
        /// </summary>
        public static bool ApplyPosReadyHack(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("POSReady 2009 Kayıt Defteri Yaması", logger))
                return false;

            try
            {
                logger("[KAYIT DEFTERİ] POSReady 2009 uygunluğu için işletim sistemi doğrulanıyor...", LogLevel.Info);
                var specs = BrowserInstaller.InspectSystem();

                if (!specs.IsPosReadySupportedOs)
                {
                    logger(
                        $"[HATA] POSReady 2009 yaması yalnızca 32-bit Windows XP SP3 sistemlerde desteklenir. Mevcut sistem ({specs.OsName} {specs.ServicePack}) uygun olmadığından işlem reddedildi.",
                        LogLevel.Error);
                    return false;
                }

                ProcessRunner.BackupRegistryKey(@"HKLM\SYSTEM\WPA\PosReady", "WPA_PosReady", logger);

                logger("[KAYIT DEFTERİ] 32-bit Windows XP SP3 doğrulandı. HKLM\\SYSTEM\\WPA\\PosReady anahtarı yazılıyor...", LogLevel.Info);
                using (var key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\WPA\PosReady"))
                {
                    if (key != null)
                    {
                        key.SetValue("Installed", 1, RegistryValueKind.DWord);
                        logger("[BAŞARILI] POSReady 2009 kayıt defteri yaması uygulandı (HKLM\\SYSTEM\\WPA\\PosReady -> Installed=1).", LogLevel.Success);
                        return true;
                    }
                }

                logger("[HATA] HKLM\\SYSTEM\\WPA\\PosReady anahtarı oluşturulamadı.", LogLevel.Error);
                return false;
            }
            catch (Exception ex)
            {
                logger($"[HATA] POSReady yaması uygulanırken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        /// <summary>
        /// Checks whether POSReady 2009 hack is already applied in registry.
        /// </summary>
        public static bool IsPosReadyApplied()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\WPA\PosReady"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("Installed");
                        return val is int && (int)val == 1;
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Enables TLS 1.2 and TLS 1.1 in SCHANNEL registry and enables strong cryptography
        /// for .NET Framework 2.0 / 3.5 / 4.x runtimes after backing up existing keys.
        /// </summary>
        public static bool EnableTLS12(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("TLS 1.2 Aktivasyonu", logger))
                return false;

            bool allOk = true;
            logger("[TLS] Mevcut SCHANNEL ve .NET kayıt defteri anahtarları yedekleniyor...", LogLevel.Info);

            ProcessRunner.BackupRegistryKey(
                @"HKLM\SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols",
                "SCHANNEL_Protocols",
                logger);

            logger("[TLS] SCHANNEL üzerinde TLS 1.2 ve TLS 1.1 protokolleri yapılandırılıyor...", LogLevel.Info);

            try
            {
                string[] protocols = { "TLS 1.2", "TLS 1.1" };
                string[] subKeys = { "Client", "Server" };

                foreach (var proto in protocols)
                {
                    foreach (var sub in subKeys)
                    {
                        string path = $@"SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols\{proto}\{sub}";
                        using (var key = Registry.LocalMachine.CreateSubKey(path))
                        {
                            if (key != null)
                            {
                                key.SetValue("DisabledByDefault", 0, RegistryValueKind.DWord);
                                key.SetValue("Enabled", 1, RegistryValueKind.DWord);
                            }
                            else
                            {
                                allOk = false;
                            }
                        }
                    }
                }

                logger("[KAYIT DEFTERİ] SCHANNEL TLS 1.2 / TLS 1.1 protokol anahtarları yazıldı.", LogLevel.Info);

                // Configure .NET Framework Strong Cryptography and SystemDefaultTlsVersions
                logger("[TLS] .NET Framework SchUseStrongCrypto ve SystemDefaultTlsVersions anahtarları yazılıyor...", LogLevel.Info);

                var specs = BrowserInstaller.InspectSystem();
                string[] netFrameworkPaths = specs.Is64Bit
                    ? new[]
                    {
                        @"SOFTWARE\Microsoft\.NETFramework\v2.0.50727",
                        @"SOFTWARE\Microsoft\.NETFramework\v4.0.30319",
                        @"SOFTWARE\Wow6432Node\Microsoft\.NETFramework\v2.0.50727",
                        @"SOFTWARE\Wow6432Node\Microsoft\.NETFramework\v4.0.30319"
                    }
                    : new[]
                    {
                        @"SOFTWARE\Microsoft\.NETFramework\v2.0.50727",
                        @"SOFTWARE\Microsoft\.NETFramework\v4.0.30319"
                    };

                foreach (var path in netFrameworkPaths)
                {
                    try
                    {
                        ProcessRunner.BackupRegistryKey(@"HKLM\" + path, path, logger);
                        using (var key = Registry.LocalMachine.CreateSubKey(path))
                        {
                            if (key != null)
                            {
                                key.SetValue("SchUseStrongCrypto", 1, RegistryValueKind.DWord);
                                key.SetValue("SystemDefaultTlsVersions", 1, RegistryValueKind.DWord);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logger($"[UYARI] '{path}' yapılandırılamadı: {ex.Message}", LogLevel.Warning);
                    }
                }

                logger("[BAŞARILI] .NET StrongCrypto anahtarları yapılandırıldı.", LogLevel.Success);

                // Configure WinHTTP DefaultSecureProtocols (TLS 1.1 = 0x200 | TLS 1.2 = 0x800 => 0x00000A80)
                string[] winHttpPaths = specs.Is64Bit
                    ? new[]
                    {
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings\WinHttp",
                        @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Internet Settings\WinHttp"
                    }
                    : new[]
                    {
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings\WinHttp"
                    };

                foreach (var whPath in winHttpPaths)
                {
                    try
                    {
                        ProcessRunner.BackupRegistryKey(@"HKLM\" + whPath, "winhttp_tls", logger);
                        using (var whKey = Registry.LocalMachine.CreateSubKey(whPath))
                        {
                            if (whKey != null)
                            {
                                whKey.SetValue("DefaultSecureProtocols", 0x00000A80, RegistryValueKind.DWord);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logger($"[UYARI] WinHTTP '{whPath}' yapılandırılamadı: {ex.Message}", LogLevel.Warning);
                    }
                }
                logger("[TLS] WinHTTP DefaultSecureProtocols (0x00000A80 — TLS 1.1/1.2) yedeklenerek yazıldı.", LogLevel.Info);

                Tls12StatusInfo postStatus = EvaluateTls12Status();
                if (postStatus.State == Tls12SupportState.Enabled)
                {
                    logger($"[BAŞARILI] TLS 1.2 etkinleştirildi ({postStatus.UpdateDetail}, schannel.dll: {postStatus.SchannelDllVersion ?? "N/A"}).", LogLevel.Success);
                }
                else if (postStatus.State == Tls12SupportState.PartialUpdateMissing)
                {
                    logger($"[UYARI] SCHANNEL kayıt defteri anahtarları yazıldı; ancak gerçek TLS 1.2 desteği için KB4019276 (XP'de POSReady 2009 sürümü) gereklidir (schannel.dll: {postStatus.SchannelDllVersion ?? "N/A"}).", LogLevel.Warning);
                }
                else
                {
                    logger($"[UYARI] TLS 1.2 yapılandırması doğrulanamadı (schannel.dll: {postStatus.SchannelDllVersion ?? "N/A"}).", LogLevel.Warning);
                }

                return allOk;
            }
            catch (Exception ex)
            {
                logger($"[HATA] TLS 1.2 aktivasyon hatası: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        /// <summary>
        /// Evaluates honest TLS 1.2 readiness by combining SCHANNEL registry configuration
        /// with OS-level TLS 1.2 support (KB4019276 / schannel.dll on XP POSReady 2009 and Vista SP2).
        /// </summary>
        public static Tls12StatusInfo EvaluateTls12Status()
        {
            var info = new Tls12StatusInfo();

            // 1. Check SCHANNEL Client registry state
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols\TLS 1.2\Client"))
                {
                    if (key != null)
                    {
                        object enabled = key.GetValue("Enabled");
                        object disabledByDefault = key.GetValue("DisabledByDefault");
                        bool isEnabled = enabled is int && (int)enabled == 1;
                        bool isDisabledByDefault = disabledByDefault is int && (int)disabledByDefault == 1;
                        info.IsRegistryConfigured = isEnabled && !isDisabledByDefault;
                    }
                }
            }
            catch { }

            // 2. Inspect schannel.dll version numerically
            FileVersionInfo schannelFvi = null;
            try
            {
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                if (!string.IsNullOrEmpty(sysDir))
                {
                    string schannelPath = Path.Combine(sysDir, "schannel.dll");
                    if (File.Exists(schannelPath))
                    {
                        schannelFvi = FileVersionInfo.GetVersionInfo(schannelPath);
                        info.SchannelDllVersion =
                            $"{schannelFvi.FileMajorPart}.{schannelFvi.FileMinorPart}.{schannelFvi.FileBuildPart}.{schannelFvi.FilePrivatePart}";
                    }
                }
            }
            catch { }

            // 3. Check OS-level TLS 1.2 support / KB4019276
            var specs = BrowserInstaller.InspectSystem();
            if (specs.OsKind == WindowsOsKind.Windows7 ||
                specs.OsKind == WindowsOsKind.Windows8 ||
                specs.OsKind == WindowsOsKind.Windows8_1 ||
                specs.OsKind == WindowsOsKind.Windows10OrLater)
            {
                info.IsKb4019276Required = false;
                info.HasOsTls12Update = true;
                info.UpdateDetail = "Yerleşik OS TLS 1.2 desteği (KB4019276 gerekmez)";
            }
            else if (specs.OsKind == WindowsOsKind.WindowsXP && !specs.Is64Bit)
            {
                info.IsKb4019276Required = true;
                bool dllPatched = schannelFvi != null &&
                    CompareVersionParts(
                        schannelFvi.FileMajorPart, schannelFvi.FileMinorPart, schannelFvi.FileBuildPart, schannelFvi.FilePrivatePart,
                        5, 1, 2600, 7453) >= 0;
                bool hotfixFound = dllPatched || IsKb4019276InstalledXp() || IsKb4019276InstalledWmi();
                info.HasOsTls12Update = hotfixFound;
                info.UpdateDetail = info.HasOsTls12Update
                    ? "KB4019276 / POSReady 2009 TLS 1.2 güncellemesi tespit edildi"
                    : "KB4019276 (XP POSReady 2009 TLS 1.2 güncellemesi) eksik";
            }
            else if (specs.OsKind == WindowsOsKind.WindowsXP && specs.Is64Bit)
            {
                info.IsKb4019276Required = true;
                bool hotfixFound = IsKb4019276InstalledXp() || IsKb4019276InstalledWmi();
                info.HasOsTls12Update = hotfixFound;
                info.UpdateDetail = hotfixFound
                    ? "KB4019276 güncellemesi tespit edildi"
                    : "XP x64 / Server 2003 için KB4019276 tespit edilemedi";
            }
            else if (specs.OsKind == WindowsOsKind.WindowsVista)
            {
                info.IsKb4019276Required = true;
                bool dllPatched = false;
                if (schannelFvi != null && schannelFvi.FileMajorPart == 6 && schannelFvi.FileMinorPart == 0)
                {
                    if (schannelFvi.FileBuildPart > 6002)
                    {
                        dllPatched = true;
                    }
                    else if (schannelFvi.FileBuildPart == 6002)
                    {
                        dllPatched = schannelFvi.FilePrivatePart >= 20000
                            ? schannelFvi.FilePrivatePart >= 24086
                            : schannelFvi.FilePrivatePart >= 19762;
                    }
                }
                bool cbsFound = dllPatched || IsKb4019276InstalledVistaCbs() || IsKb4019276InstalledWmi();
                info.HasOsTls12Update = cbsFound;
                info.UpdateDetail = info.HasOsTls12Update
                    ? "KB4019276 (Vista SP2 TLS 1.2 güncellemesi) tespit edildi"
                    : "KB4019276 (Vista SP2 TLS 1.2 güncellemesi) eksik";
            }
            else
            {
                info.IsKb4019276Required = true;
                info.HasOsTls12Update = IsKb4019276InstalledWmi();
                info.UpdateDetail = info.HasOsTls12Update
                    ? "KB4019276 tespit edildi"
                    : "OS TLS 1.2 desteği doğrulanamadı";
            }

            // 4. Determine 3-state honest status
            if (info.HasOsTls12Update && info.IsRegistryConfigured)
            {
                info.State = Tls12SupportState.Enabled;
                info.StatusBadge = "[ETKİN]";
                info.DetailSummary =
                    $"TLS 1.2 Durumu: {info.StatusBadge} (schannel.dll: {info.SchannelDllVersion ?? "N/A"} | {info.UpdateDetail})";
            }
            else if (!info.HasOsTls12Update && info.IsRegistryConfigured)
            {
                info.State = Tls12SupportState.PartialUpdateMissing;
                info.StatusBadge = "[KISMİ — KB4019276 GEREKLİ]";
                info.DetailSummary =
                    $"TLS 1.2 Durumu: {info.StatusBadge} (schannel.dll: {info.SchannelDllVersion ?? "N/A"})\r\n" +
                    "SCHANNEL kayıt defteri anahtarları yazıldı; ancak gerçek TLS 1.2 desteği için KB4019276 (XP'de POSReady 2009 sürümü) gereklidir.";
            }
            else
            {
                info.State = Tls12SupportState.Passive;
                info.StatusBadge = "[PASİF]";
                info.DetailSummary =
                    $"TLS 1.2 Durumu: {info.StatusBadge} (schannel.dll: {info.SchannelDllVersion ?? "N/A"} | {info.UpdateDetail})";
            }

            return info;
        }

        private static int CompareVersionParts(
            int aMaj, int aMin, int aBld, int aPriv,
            int bMaj, int bMin, int bBld, int bPriv)
        {
            if (aMaj != bMaj) return aMaj.CompareTo(bMaj);
            if (aMin != bMin) return aMin.CompareTo(bMin);
            if (aBld != bBld) return aBld.CompareTo(bBld);
            return aPriv.CompareTo(bPriv);
        }

        private static bool IsKb4019276InstalledXp()
        {
            string[] paths =
            {
                @"SOFTWARE\Microsoft\Updates\Windows XP\SP4\KB4019276",
                @"SOFTWARE\Microsoft\Updates\Windows XP\SP3\KB4019276",
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\HotFix\KB4019276"
            };
            foreach (string path in paths)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(path, false))
                    {
                        if (key != null) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool IsKb4019276InstalledVistaCbs()
        {
            try
            {
                using (var pkgs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\Packages", false))
                {
                    if (pkgs == null) return false;
                    foreach (string name in pkgs.GetSubKeyNames())
                    {
                        if (name.IndexOf("KB4019276", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            using (var pkgKey = pkgs.OpenSubKey(name, false))
                            {
                                if (pkgKey != null)
                                {
                                    object stateObj = pkgKey.GetValue("CurrentState");
                                    if (stateObj is int)
                                    {
                                        int state = (int)stateObj;
                                        // 0x70 = Installed, 0x50 = InstallPending / Superseded
                                        if (state == 0x70 || state == 0x50)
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

        private static bool IsKb4019276InstalledWmi()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT HotFixID FROM Win32_QuickFixEngineering WHERE HotFixID = 'KB4019276'"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Returns true only when BOTH SCHANNEL TLS 1.2 registry keys and OS-level TLS 1.2 support
        /// (native on Windows 7+ or KB4019276 on XP POSReady 2009 / Vista SP2) are present.
        /// </summary>
        public static bool IsTLS12Configured()
        {
            return EvaluateTls12Status().State == Tls12SupportState.Enabled;
        }

        /// <summary>
        /// Performs a read-only check for OS-level SHA-2 (SHA-256) code-signing support:
        /// Vista SP2 (KB4474419 / wintrust.dll build >= 6003), XP SP3 (KB4471997 / KB968730),
        /// Windows 7 (KB4474419 / wintrust.dll >= 6.1.7601.24382), Windows 8+ (native).
        /// </summary>
        public static Sha2CodeSigningStatusInfo EvaluateSha2CodeSigningStatus()
        {
            var info = new Sha2CodeSigningStatusInfo();
            var specs = BrowserInstaller.InspectSystem();

            FileVersionInfo wtFvi = ReadSystemDllVersion("wintrust.dll");
            FileVersionInfo crFvi = ReadSystemDllVersion("crypt32.dll");
            info.WintrustVersion = wtFvi != null ? $"{wtFvi.FileMajorPart}.{wtFvi.FileMinorPart}.{wtFvi.FileBuildPart}.{wtFvi.FilePrivatePart}" : "N/A";
            info.Crypt32Version = crFvi != null ? $"{crFvi.FileMajorPart}.{crFvi.FileMinorPart}.{crFvi.FileBuildPart}.{crFvi.FilePrivatePart}" : "N/A";

            if (specs.OsKind == WindowsOsKind.Windows8 ||
                specs.OsKind == WindowsOsKind.Windows8_1 ||
                specs.OsKind == WindowsOsKind.Windows10OrLater)
            {
                info.IsReady = true;
                info.StatusBadge = "[SHA-2 HAZIR]";
                info.GuidanceText = "İşletim sistemi yerleşik SHA-2 kod imzalama desteğine sahiptir.";
                info.DetailSummary =
                    $"{info.StatusBadge} Yerleşik SHA-2 desteği mevcut (wintrust.dll: {info.WintrustVersion}, crypt32.dll: {info.Crypt32Version}).";
                return info;
            }

            if (specs.OsKind == WindowsOsKind.Windows7)
            {
                bool dllOk = wtFvi != null && CompareVersionParts(
                    wtFvi.FileMajorPart, wtFvi.FileMinorPart, wtFvi.FileBuildPart, wtFvi.FilePrivatePart,
                    6, 1, 7601, 24382) >= 0;
                bool kbOk = dllOk || IsKbInstalledVistaCbs("KB4474419") || IsKbInstalledWmi("KB4474419");
                info.IsReady = kbOk;
                info.StatusBadge = kbOk ? "[SHA-2 HAZIR]" : "[SHA-2 EKSİK]";
                info.GuidanceText = kbOk
                    ? "Windows 7 KB4474419 SHA-2 desteği tespit edildi."
                    : "SHA-256 imzalı modern kurulumlar için Windows 7 KB4474419 güncellemesi gereklidir.";
                info.DetailSummary = $"{info.StatusBadge} {info.GuidanceText} (wintrust.dll: {info.WintrustVersion}, crypt32.dll: {info.Crypt32Version})";
                return info;
            }

            if (specs.OsKind == WindowsOsKind.WindowsVista)
            {
                int vistaBuild = specs.OsVersion != null ? specs.OsVersion.Build : 6002;
                bool dllOk = wtFvi != null && wtFvi.FileMajorPart == 6 && wtFvi.FileMinorPart == 0 && wtFvi.FileBuildPart >= 6003;
                bool kbOk = dllOk || IsKbInstalledVistaCbs("KB4474419") || IsKbInstalledWmi("KB4474419");
                bool kbBlueKeep = IsKbInstalledVistaCbs("KB4499180") || IsKbInstalledWmi("KB4499180");
                info.IsReady = kbOk;
                info.StatusBadge = kbOk ? "[SHA-2 HAZIR]" : "[SHA-2 EKSİK]";
                string buildNote = vistaBuild >= 6003
                    ? $"Build {vistaBuild} (Server 2008 SP2 SHA-2 rollup)"
                    : $"Build {vistaBuild} (stok Vista SP2)";
                string bkNote = kbBlueKeep ? "KB4499180: Kurulu" : "KB4499180: Eksik";
                info.GuidanceText = kbOk
                    ? $"Windows Vista SP2 {buildNote} üzerinde KB4474419 SHA-2 kod imzalama desteği tespit edildi."
                    : $"Stok Vista SP2 ({buildNote}) SHA-256 kod imzalarını doğrulayamaz. Server 2008 SP2 uyumlu KB4474419 güncellemesi gereklidir.";
                info.DetailSummary = $"{info.StatusBadge} {info.GuidanceText} ({bkNote} | wintrust.dll: {info.WintrustVersion}, crypt32.dll: {info.Crypt32Version})";
                return info;
            }

            if (specs.OsKind == WindowsOsKind.WindowsXP)
            {
                bool kb4471997 = IsKbInstalledXp("KB4471997");
                bool kb968730 = IsKbInstalledXp("KB968730");
                if (!kb4471997 && !kb968730)
                {
                    kb4471997 = IsKbInstalledWmi("KB4471997");
                    if (!kb4471997) kb968730 = IsKbInstalledWmi("KB968730");
                }

                info.IsReady = kb4471997;
                info.StatusBadge = kb4471997 ? "[SHA-2 HAZIR]" : "[SHA-2 EKSİK]";
                info.GuidanceText = kb4471997
                    ? "Windows XP KB4471997 SHA-2 güncellemesi tespit edildi."
                    : kb968730
                        ? "KB968730 (kısmi SHA-2 sertifika zinciri) tespit edildi ancak tam SHA-2 kod imzalama için KB4471997 önerilir."
                        : "Stok Windows XP SP3 modern SHA-256 kod imzalarını doğrulayamaz. KB968730 / KB4471997 SHA-2 güncellemeleri gereklidir.";
                info.DetailSummary = $"{info.StatusBadge} {info.GuidanceText} (wintrust.dll: {info.WintrustVersion}, crypt32.dll: {info.Crypt32Version})";
                return info;
            }

            info.IsReady = false;
            info.StatusBadge = "[SHA-2 EKSİK]";
            info.GuidanceText = "Bu işletim sisteminde SHA-2 kod imzalama desteği doğrulanamadı.";
            info.DetailSummary = $"{info.StatusBadge} {info.GuidanceText} (wintrust.dll: {info.WintrustVersion}, crypt32.dll: {info.Crypt32Version})";
            return info;
        }

        private static FileVersionInfo ReadSystemDllVersion(string dllName)
        {
            try
            {
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                if (string.IsNullOrEmpty(sysDir)) return null;
                string full = Path.Combine(sysDir, dllName);
                return File.Exists(full) ? FileVersionInfo.GetVersionInfo(full) : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsKbInstalledXp(string kbId)
        {
            string[] paths =
            {
                $@"SOFTWARE\Microsoft\Updates\Windows XP\SP4\{kbId}",
                $@"SOFTWARE\Microsoft\Updates\Windows XP\SP3\{kbId}",
                $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\HotFix\{kbId}"
            };
            foreach (string path in paths)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(path, false))
                    {
                        if (key != null) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool IsKbInstalledVistaCbs(string kbId)
        {
            try
            {
                using (var pkgs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\Packages", false))
                {
                    if (pkgs == null) return false;
                    foreach (string name in pkgs.GetSubKeyNames())
                    {
                        if (name.IndexOf(kbId, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            using (var pkgKey = pkgs.OpenSubKey(name, false))
                            {
                                if (pkgKey != null)
                                {
                                    object stateObj = pkgKey.GetValue("CurrentState");
                                    if (stateObj is int)
                                    {
                                        int state = (int)stateObj;
                                        if (state == 0x70 || state == 0x50)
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

        private static bool IsKbInstalledWmi(string kbId)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher($"SELECT HotFixID FROM Win32_QuickFixEngineering WHERE HotFixID = '{kbId}'"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Stops wuauserv and BITS, clears %SystemRoot%\SoftwareDistribution\Download cache to fix
        /// stuck Windows Update searches on XP/Vista, and restarts both services.
        /// </summary>
        public static bool ResetWindowsUpdateCache(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Windows Update Önbellek Sıfırlama", logger))
                return false;

            string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
            string downloadDir = Path.Combine(sysRoot, @"SoftwareDistribution\Download");

            var confirm = new PackageConfirmationInfo
            {
                PackageName = "Windows Update Önbellek Sıfırlama (SoftwareDistribution\\Download)",
                Version = "XP / Vista",
                TargetOs = downloadDir,
                Architecture = "wuauserv + BITS",
                ChangeSummary =
                    "Takılan veya sonsuz döngüye giren Windows Update aramalarını düzeltmek için:\r\n" +
                    "1. wuauserv ve BITS servisleri durdurulacaktır.\r\n" +
                    "2. SoftwareDistribution\\Download altındaki geçici indirme dosyaları silinecektir.\r\n" +
                    "3. BITS ve wuauserv servisleri yeniden başlatılacaktır.\r\n\r\n" +
                    "Yüklü güncelleme geçmişi veya kullanıcı dosyaları silinmez.",
                RequiresRestart = false,
                BackupAvailable = false,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı Windows Update önbellek sıfırlama işlemini iptal etti.", LogLevel.Info);
                return false;
            }

            logger("[WU] wuauserv ve BITS servisleri durduruluyor...", LogLevel.Info);
            ProcessRunner.ExecuteSystemCommand("net.exe", "stop wuauserv", "Stop wuauserv", logger, 30000);
            ProcessRunner.ExecuteSystemCommand("net.exe", "stop bits", "Stop BITS", logger, 30000);

            int deletedFiles = 0;
            int skippedFiles = 0;
            long freedBytes = 0;

            try
            {
                if (Directory.Exists(downloadDir))
                {
                    foreach (string file in Directory.GetFiles(downloadDir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.SetAttributes(file, FileAttributes.Normal);
                            File.Delete(file);
                            deletedFiles++;
                            freedBytes += len;
                        }
                        catch
                        {
                            skippedFiles++;
                        }
                    }

                    foreach (string sub in Directory.GetDirectories(downloadDir))
                    {
                        try { Directory.Delete(sub, true); } catch { }
                    }
                }
                else
                {
                    Directory.CreateDirectory(downloadDir);
                }
            }
            catch (Exception ex)
            {
                logger($"[UYARI] SoftwareDistribution\\Download temizlenirken hata: {ex.Message}", LogLevel.Warning);
            }

            logger($"[WU] Temizlik tamamlandı: {deletedFiles} dosya silindi ({freedBytes / (1024.0 * 1024.0):N1} MB), atlanan: {skippedFiles}.", LogLevel.Info);

            logger("[WU] BITS ve wuauserv servisleri yeniden başlatılıyor...", LogLevel.Info);
            ProcessRunner.ExecuteSystemCommand("net.exe", "start bits", "Start BITS", logger, 30000);
            ProcessRunner.ExecuteSystemCommand("net.exe", "start wuauserv", "Start wuauserv", logger, 30000);

            logger("[BAŞARILI] Windows Update indirme önbelleği sıfırlandı ve servisler başlatıldı.", LogLevel.Success);
            return true;
        }

        /// <summary>
        /// Checks for Legacy Update setup or executable, launching it if present or opening legacyupdate.net.
        /// </summary>
        public static void LaunchLegacyUpdate(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            string toolPath = ProcessRunner.ResolveToolPath("LegacyUpdate.exe");
            if (string.IsNullOrEmpty(toolPath))
                toolPath = ProcessRunner.ResolveToolPath("LegacyUpdateSetup.exe");
            if (string.IsNullOrEmpty(toolPath))
                toolPath = ProcessRunner.ResolveToolPath(@"legacyupdate\LegacyUpdateSetup.exe");

            if (!string.IsNullOrEmpty(toolPath) && File.Exists(toolPath))
            {
                if (!ProcessRunner.RequireAdministrator("Legacy Update Kurulumu", logger))
                    return;

                logger("[LEGACY UPDATE] Legacy Update kurulum paketi bulundu. Başlatılıyor...", LogLevel.Info);
                ProcessRunner.ExecuteTool(toolPath, "", "Legacy Update Kurulumu", logger);
            }
            else
            {
                logger("[BİLGİ] 'tools\\' dizininde Legacy Update ikili dosyası bulunamadı. https://legacyupdate.net açılıyor...", LogLevel.Info);
                try
                {
                    Process.Start("https://legacyupdate.net");
                }
                catch (Exception ex)
                {
                    logger($"[HATA] Tarayıcı başlatılamadı: {ex.Message}", LogLevel.Error);
                }
            }
        }

        private static string SstLastImportBackupPath =>
            Path.Combine(ProcessRunner.BackupsDirectory, "sst_last_import.xml");

        /// <summary>
        /// Imports certificates from an offline Microsoft Serialized Certificate Store (.sst) file
        /// into LocalMachine\Root or LocalMachine\CertificateAuthority using .NET 4.0 X509Certificate2Collection.Import.
        /// Backs up pre-existing thumbprints and tracks only newly added certificates for rollback.
        /// </summary>
        public static bool ImportSerializedCertificateStore(
            Control uiOwner,
            string sstFilePath,
            StoreName targetStore,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Çevrimdışı .sst Sertifika İçe Aktarımı", logger))
                return false;

            if (targetStore != StoreName.Root && targetStore != StoreName.CertificateAuthority)
            {
                logger($"[HATA] Desteklenmeyen hedef sertifika deposu: {targetStore}. Yalnızca Root veya CertificateAuthority desteklenir.", LogLevel.Error);
                return false;
            }

            if (string.IsNullOrEmpty(sstFilePath) || !File.Exists(sstFilePath))
            {
                logger("[HATA] Geçerli bir '.sst' sertifika deposu dosyası seçilmedi.", LogLevel.Error);
                return false;
            }

            var fi = new FileInfo(sstFilePath);
            if (!string.Equals(fi.Extension, ".sst", StringComparison.OrdinalIgnoreCase) || fi.Length < 32)
            {
                logger($"[HATA] Seçilen dosya geçerli bir '.sst' dosyası değil veya boyutu çok küçük: '{fi.Name}'.", LogLevel.Error);
                return false;
            }

            var imported = new X509Certificate2Collection();
            try
            {
                imported.Import(sstFilePath);
            }
            catch (Exception ex)
            {
                logger($"[HATA] '.sst' dosyası okunamadı ({fi.Name}): {ex.Message}", LogLevel.Error);
                return false;
            }

            if (imported.Count == 0)
            {
                logger($"[UYARI] '{fi.Name}' içerisinde içe aktarılacak sertifika bulunamadı.", LogLevel.Warning);
                return false;
            }

            string storeLabel = targetStore == StoreName.Root
                ? "LocalMachine\\Root (Güvenilen Kök Sertifika Yetkilileri)"
                : "LocalMachine\\CA (Ara Sertifika Yetkilileri)";

            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"Çevrimdışı .sst Sertifika Deposu İçe Aktarımı ({fi.Name})",
                Version = $"{imported.Count} sertifika",
                TargetOs = storeLabel,
                Architecture = ".NET 4.0 X509Certificate2Collection",
                ChangeSummary =
                    $"'{fi.Name}' dosyasındaki {imported.Count} sertifika incelenecek ve yalnızca depoda henüz mevcut olmayan sertifikalar '{storeLabel}' deposuna eklenecektir.\r\n" +
                    "İşlem öncesinde mevcut sertifika parmak izleri (thumbprint) 'tools\\backups\\' dizinine yedeklenir ve son içe aktarma tek tıkla geri alınabilir.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Kullanıcı '.sst' sertifika içe aktarma işlemini iptal etti.", LogLevel.Info);
                return false;
            }

            X509Store store = null;
            try
            {
                store = new X509Store(targetStore, StoreLocation.LocalMachine);
                store.Open(OpenFlags.ReadWrite);

                var existingThumbprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (X509Certificate2 existing in store.Certificates)
                {
                    if (!string.IsNullOrEmpty(existing.Thumbprint))
                        existingThumbprints.Add(existing.Thumbprint);
                }

                var added = new List<X509Certificate2>();
                int skipped = 0;

                foreach (X509Certificate2 cert in imported)
                {
                    if (string.IsNullOrEmpty(cert.Thumbprint) || existingThumbprints.Contains(cert.Thumbprint))
                    {
                        skipped++;
                        continue;
                    }

                    store.Add(cert);
                    added.Add(cert);
                    existingThumbprints.Add(cert.Thumbprint);
                }

                SaveSstBackupManifest(targetStore, fi.Name, store.Certificates, added, logger);
                logger(
                    $"[BAŞARILI] '{fi.Name}' içe aktarıldı -> {storeLabel} | Yeni eklenen: {added.Count}, Zaten mevcut: {skipped}.",
                    LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] '.sst' sertifikaları '{storeLabel}' deposuna eklenemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
            finally
            {
                store?.Close();
            }
        }

        private static void SaveSstBackupManifest(
            StoreName storeName,
            string sourceFileName,
            X509Certificate2Collection allCurrentAfterImport,
            List<X509Certificate2> addedCerts,
            Action<string, LogLevel> logger)
        {
            try
            {
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                var addedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in addedCerts)
                {
                    if (!string.IsNullOrEmpty(c.Thumbprint))
                        addedSet.Add(c.Thumbprint);
                }

                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("SstImportBackup");
                root.SetAttribute("StoreName", storeName.ToString());
                root.SetAttribute("SourceFile", sourceFileName ?? string.Empty);
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                XmlElement existingNode = doc.CreateElement("ExistingThumbprints");
                foreach (X509Certificate2 c in allCurrentAfterImport)
                {
                    if (!string.IsNullOrEmpty(c.Thumbprint) && !addedSet.Contains(c.Thumbprint))
                    {
                        XmlElement tp = doc.CreateElement("Thumbprint");
                        tp.InnerText = c.Thumbprint;
                        existingNode.AppendChild(tp);
                    }
                }
                root.AppendChild(existingNode);

                XmlElement addedNode = doc.CreateElement("AddedCertificates");
                foreach (X509Certificate2 c in addedCerts)
                {
                    XmlElement item = doc.CreateElement("Certificate");
                    item.SetAttribute("Thumbprint", c.Thumbprint ?? string.Empty);
                    item.SetAttribute("Subject", c.Subject ?? string.Empty);
                    addedNode.AppendChild(item);
                }
                root.AppendChild(addedNode);
                doc.AppendChild(root);

                string archivePath = Path.Combine(
                    ProcessRunner.BackupsDirectory,
                    $"sst_import_{storeName}_{DateTime.Now:yyyyMMdd_HHmmss}.xml");
                doc.Save(archivePath);
                doc.Save(SstLastImportBackupPath);

                logger($"[YEDEK] Sertifika deposu parmak izi yedeği kaydedildi: '{archivePath}'", LogLevel.Info);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] '.sst' yedeği kaydedilemedi: {ex.Message}", LogLevel.Warning);
            }
        }

        /// <summary>
        /// Rolls back only the newly added certificates from the most recent offline .sst import.
        /// Never removes pre-existing certificates recorded in ExistingThumbprints.
        /// </summary>
        public static bool RollbackLastSstImport(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("Son .sst Sertifika Aktarımını Geri Alma", logger))
                return false;

            if (!File.Exists(SstLastImportBackupPath))
            {
                logger("[UYARI] Geri alınacak kayıtlı bir '.sst' sertifika aktarımı bulunamadı.", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(SstLastImportBackupPath);
                XmlNode root = doc.SelectSingleNode("/SstImportBackup");
                if (root == null || root.Attributes == null)
                {
                    logger("[HATA] '.sst' yedek dosyası okunamadı.", LogLevel.Error);
                    return false;
                }

                string storeNameRaw = root.Attributes["StoreName"]?.Value ?? "Root";
                StoreName targetStore = string.Equals(storeNameRaw, "CertificateAuthority", StringComparison.OrdinalIgnoreCase)
                    ? StoreName.CertificateAuthority
                    : StoreName.Root;
                string sourceFile = root.Attributes["SourceFile"]?.Value ?? "dosya";

                var existingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                XmlNodeList existingNodes = root.SelectNodes("ExistingThumbprints/Thumbprint");
                if (existingNodes != null)
                {
                    foreach (XmlNode n in existingNodes)
                    {
                        if (!string.IsNullOrEmpty(n.InnerText))
                            existingSet.Add(n.InnerText.Trim());
                    }
                }

                var toRemove = new List<string>();
                XmlNodeList addedNodes = root.SelectNodes("AddedCertificates/Certificate");
                if (addedNodes != null)
                {
                    foreach (XmlNode n in addedNodes)
                    {
                        string tp = n.Attributes?["Thumbprint"]?.Value;
                        if (!string.IsNullOrEmpty(tp) && !existingSet.Contains(tp))
                        {
                            toRemove.Add(tp);
                        }
                    }
                }

                if (toRemove.Count == 0)
                {
                    logger("[BİLGİ] Son '.sst' aktarımında geri alınacak yeni sertifika kaydı yok.", LogLevel.Info);
                    File.Delete(SstLastImportBackupPath);
                    return true;
                }

                var confirm = new PackageConfirmationInfo
                {
                    PackageName = $"Son .sst Aktarımını Geri Al ({sourceFile})",
                    Version = $"{toRemove.Count} sertifika",
                    TargetOs = $"LocalMachine\\{targetStore}",
                    Architecture = "X509Store",
                    ChangeSummary =
                        $"Yalnızca '{sourceFile}' aktarımıyla yeni eklenen {toRemove.Count} sertifika kaldırılacaktır. " +
                        "İşlem öncesinde zaten mevcut olan hiçbir sertifikaya dokunulmaz.",
                    RequiresRestart = false,
                    BackupAvailable = true,
                    IsReversible = true
                };

                if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
                {
                    logger("[İPTAL] '.sst' geri alma işlemi iptal edildi.", LogLevel.Info);
                    return false;
                }

                X509Store store = null;
                int removedCount = 0;
                try
                {
                    store = new X509Store(targetStore, StoreLocation.LocalMachine);
                    store.Open(OpenFlags.ReadWrite);

                    var removeSet = new HashSet<string>(toRemove, StringComparer.OrdinalIgnoreCase);
                    var matching = new List<X509Certificate2>();
                    foreach (X509Certificate2 cert in store.Certificates)
                    {
                        if (!string.IsNullOrEmpty(cert.Thumbprint) && removeSet.Contains(cert.Thumbprint))
                        {
                            matching.Add(cert);
                        }
                    }

                    foreach (X509Certificate2 cert in matching)
                    {
                        store.Remove(cert);
                        removedCount++;
                    }
                }
                finally
                {
                    store?.Close();
                }

                File.Delete(SstLastImportBackupPath);
                logger($"[BAŞARILI] Son '.sst' aktarımı geri alındı: {removedCount} sertifika kaldırıldı (LocalMachine\\{targetStore}).", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] '.sst' aktarımı geri alınırken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }
    }
}
