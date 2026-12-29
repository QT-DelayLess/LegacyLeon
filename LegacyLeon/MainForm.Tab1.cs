using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;
using LegacyLeon.Theme;

namespace LegacyLeon
{
    public partial class MainForm
    {
        #region Tab 1: First Aid & Network (1. İlk Yardım & Ağ)

        private void BuildTab1FirstAid(Panel parent)
        {
            _flowTab1 = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(_flowTab1);

            // Card 1: Root Certificates (+ offline .sst import & rollback)
            var cardCert = new AeroCard
            {
                Width = cardWidth,
                Height = 180,
                Title = "Kök Sertifikaları Güncelle (ISRG X1, DigiCert G2, Sectigo & .sst)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblCertDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Windows XP ve Vista'da süresi dolan kök sertifikaları yeniler. Gömülü ISRG Root X1, DigiCert Global Root G2 ve Sectigo USERTrust sertifikalarını aktarır, 'rootsupd.exe' çalıştırır veya çevrimdışı '.sst' deposunu (WindowsRoot.sst / WindowsIntermediate.sst) yedekli olarak içe aktarır.");
            cardCert.Controls.Add(lblCertDesc);

            var btnInstallCerts = new AeroButton
            {
                Text = "Sertifikaları Güncelle",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 30),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallCerts.Click += (s, ev) => RunAsync("Kök Sertifikaları Güncelleme", () =>
                CertManager.ImportEmbeddedRootCertificates(AppendLog));
            RegisterActionButton(btnInstallCerts, true);
            cardCert.Controls.Add(btnInstallCerts);

            var btnRunRootsUpd = new AeroButton
            {
                Text = "rootsupd.exe Paketini Çalıştır",
                Location = new Point(cardWidth - 244, 74),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRunRootsUpd.Click += (s, ev) => RunAsync("rootsupd.exe Paket Kurulumu", () =>
                CertManager.RunRootsUpdatePackage(AppendLog));
            RegisterActionButton(btnRunRootsUpd, true);
            cardCert.Controls.Add(btnRunRootsUpd);

            var btnImportSst = new AeroButton
            {
                Text = ".sst Deposu İçe Aktar",
                Location = new Point(cardWidth - 244, 106),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnImportSst.Click += (s, ev) =>
            {
                if (_isBusy)
                {
                    AppendLog("[UYARI] Halihazırda başka bir sistem işlemi yürütülüyor. Lütfen bitmesini bekleyin.", LogLevel.Warning);
                    return;
                }

                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Microsoft Serileştirilmiş Sertifika Deposu (*.sst)|*.sst|Tüm Dosyalar (*.*)|*.*";
                    ofd.Title = "İçe Aktarılacak .sst Dosyasını Seçin (WindowsRoot.sst / WindowsIntermediate.sst)";
                    if (Directory.Exists(ProcessRunner.ToolsDirectory))
                    {
                        ofd.InitialDirectory = ProcessRunner.ToolsDirectory;
                    }
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedSst = ofd.FileName;
                        string fileName = Path.GetFileName(selectedSst).ToLowerInvariant();
                        StoreName targetStore = (fileName.Contains("intermediate") || fileName.Contains("_ca") || fileName.Contains("ca.sst"))
                            ? StoreName.CertificateAuthority
                            : StoreName.Root;
                        RunAsync($"Çevrimdışı .sst İçe Aktarımı ({Path.GetFileName(selectedSst)})", () =>
                            CertManager.ImportSerializedCertificateStore(this, selectedSst, targetStore, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnImportSst, true);
            cardCert.Controls.Add(btnImportSst);

            var btnRollbackSst = new AeroButton
            {
                Text = "Son .sst Aktarımını Geri Al",
                Location = new Point(cardWidth - 244, 138),
                Size = new Size(230, 26),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRollbackSst.Click += (s, ev) => RunAsync("Son .sst Aktarımını Geri Alma", () =>
                CertManager.RollbackLastSstImport(this, AppendLog));
            RegisterActionButton(btnRollbackSst, true);
            cardCert.Controls.Add(btnRollbackSst);

            RecalculateCardLayout(cardCert);
            _flowTab1.Controls.Add(cardCert);

            // Card 2: CMOS Clock Skew Check & Lightweight SNTP Sync (UDP:123)
            var cardTime = new AeroCard
            {
                Width = cardWidth,
                Height = 160,
                Title = "CMOS Saat Kayması & SNTP Zaman Eşitleme (UDP:123)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblClockDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nBoşalmış CMOS pili nedeniyle oluşan tarih/saat kayması HTTPS/TLS ve Authenticode doğrulamasını bozar. Sorgu salt okunurdur; saat yalnızca yönetici onayıyla güncellenir.",
                hasRightButtons: false);
            cardTime.Controls.Add(_lblClockDesc);

            var lblNtp = new Label
            {
                Text = "SNTP Sunucusu:",
                Location = new Point(16, 90),
                Size = new Size(96, 20),
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold)
            };
            cardTime.Controls.Add(lblNtp);

            _txtNtpServer = new TextBox
            {
                Text = SystemTimeManager.DefaultSntpServer,
                Location = new Point(116, 87),
                Size = new Size(190, 22),
                Font = AeroTheme.GetSafeFont(8.25f)
            };
            cardTime.Controls.Add(_txtNtpServer);

            var btnCheckSntp = new AeroButton
            {
                Text = "Saat Farkını Kontrol Et (SNTP)",
                Location = new Point(16, 118),
                Size = new Size(215, 28),
                IsPrimary = false
            };
            btnCheckSntp.Click += (s, ev) =>
            {
                string srv = _txtNtpServer.Text;
                RunAsync("SNTP Saat Sapması Kontrolü", () =>
                    SystemTimeManager.CheckSntpDrift(srv, AppendLog));
            };
            RegisterActionButton(btnCheckSntp, true);
            cardTime.Controls.Add(btnCheckSntp);

            var btnSyncSntp = new AeroButton
            {
                Text = "Sistem Saatini Eşitle (Yönetici)",
                Location = new Point(237, 118),
                Size = new Size(220, 28),
                IsPrimary = true
            };
            btnSyncSntp.Click += (s, ev) =>
            {
                string srv = _txtNtpServer.Text;
                RunAsync("SNTP Sistem Saati Eşitleme", () =>
                {
                    bool ok = SystemTimeManager.SyncSystemClockWithSntp(this, srv, AppendLog);
                    StartRuntimeScanAsync();
                    return ok;
                });
            };
            RegisterActionButton(btnSyncSntp, true);
            cardTime.Controls.Add(btnSyncSntp);

            RecalculateCardLayout(cardTime);
            _flowTab1.Controls.Add(cardTime);

            // Card 3: TLS 1.2 Activation
            var cardTls = new AeroCard
            {
                Width = cardWidth,
                Height = 104,
                Title = "TLS 1.2 & .NET StrongCrypto Şifreleme Protokollerini Aç",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblTlsDesc = CreateCardDescriptionLabel(
                cardWidth,
                "TLS 1.2 Durumu: Kontrol ediliyor...\r\nSCHANNEL kayıt defteri anahtarları ile işletim sistemi düzeyindeki KB4019276 (XP POSReady 2009 / Vista SP2) güncellemesini ve schannel.dll sürümünü birlikte denetler.");
            cardTls.Controls.Add(_lblTlsDesc);

            var btnEnableTls = new AeroButton
            {
                Text = "TLS 1.2'yi Etkinleştir",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsSuccessVariant = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnEnableTls.Click += (s, ev) => RunAsync("TLS 1.2 Aktivasyonu", () =>
            {
                bool ok = CertManager.EnableTLS12(AppendLog);
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnEnableTls, true);
            cardTls.Controls.Add(btnEnableTls);

            RecalculateCardLayout(cardTls);
            _flowTab1.Controls.Add(cardTls);

            // Card 3b: Read-Only SHA-2 Code-Signing Readiness Badge
            var cardSha2 = new AeroCard
            {
                Width = cardWidth,
                Height = 96,
                Title = "SHA-2 Kod İmzalama Hazırlık Kontrolü (KB4474419 / KB968730-KB4471997)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblSha2Desc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nSalt okunur wintrust.dll / crypt32.dll ve SHA-2 kod imzalama güncellemesi denetimi.",
                hasRightButtons: false);
            cardSha2.Controls.Add(_lblSha2Desc);
            RecalculateCardLayout(cardSha2);
            _flowTab1.Controls.Add(cardSha2);

            // Card 4: POSReady 2009 Registry Injection
            bool posEligible = _systemSpecs.IsPosReadySupportedOs;
            string posDescText = posEligible
                ? "POSReady 2009 Durumu: Kontrol ediliyor...\r\nHKLM\\SYSTEM\\WPA\\PosReady anahtarı ekleyerek 32-bit Windows XP SP3 sisteminizin Windows Embedded POSReady 2009 olarak tanınmasını sağlar. Bu sayede Nisan 2019'a kadar yayınlanan güvenlik yamaları alınabilir."
                : $"HKLM\\SYSTEM\\WPA\\PosReady kaydı yalnızca 32-bit (x86) Windows XP SP3 sistemler için geçerlidir.\r\n[DEVRE DIŞI] Mevcut sistem ({_systemSpecs.OsName} {(_systemSpecs.Is64Bit ? "x64" : "x86")}) bu modül için uygun değildir.";

            var cardPos = new AeroCard
            {
                Width = cardWidth,
                Height = 108,
                Title = "POSReady 2009 Kayıt Defteri Enjeksiyonu (Windows XP SP3 x86)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblPosDesc = CreateCardDescriptionLabel(cardWidth, posDescText);
            cardPos.Controls.Add(_lblPosDesc);

            var btnApplyPosReady = new AeroButton
            {
                Text = posEligible ? "POSReady 2009 Yamasını Uygula" : "Yalnızca XP SP3 x86",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnApplyPosReady.Click += (s, ev) => RunAsync("POSReady 2009 Kayıt Defteri Yaması", () =>
            {
                bool ok = CertManager.ApplyPosReadyHack(AppendLog);
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnApplyPosReady, posEligible);
            cardPos.Controls.Add(btnApplyPosReady);

            RecalculateCardLayout(cardPos);
            _flowTab1.Controls.Add(cardPos);

            // Card 5: Legacy Update
            var cardLu = new AeroCard
            {
                Width = cardWidth,
                Height = 104,
                Title = "Legacy Update Entegrasyonu (Windows Update Onarımı)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblLuDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Eski Windows sürümlerinde çalışmayan resmi Windows Update altyapısını onaran Legacy Update istemcisini başlatır. 'tools\\LegacyUpdate.exe' mevcutsa doğrular ve çalıştırır, aksi takdirde resmi indirme sayfasına yönlendirir.");
            cardLu.Controls.Add(lblLuDesc);

            var btnLaunchLegacyUpdate = new AeroButton
            {
                Text = "Legacy Update Başlat / İndir",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 30),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnLaunchLegacyUpdate.Click += (s, ev) => RunAsync("Legacy Update", () =>
                CertManager.LaunchLegacyUpdate(AppendLog));
            RegisterActionButton(btnLaunchLegacyUpdate, true);
            cardLu.Controls.Add(btnLaunchLegacyUpdate);

            var btnResetWuCache = new AeroButton
            {
                Text = "WU Önbelleğini Sıfırla",
                Location = new Point(cardWidth - 244, 74),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnResetWuCache.Click += (s, ev) => RunAsync("Windows Update Önbellek Sıfırlama", () =>
                CertManager.ResetWindowsUpdateCache(this, AppendLog));
            RegisterActionButton(btnResetWuCache, true);
            cardLu.Controls.Add(btnResetWuCache);

            RecalculateCardLayout(cardLu);
            _flowTab1.Controls.Add(cardLu);

            // Card 6: exFAT File System Support (KB955704)
            var cardExFat = new AeroCard
            {
                Width = cardWidth,
                Height = 120,
                Title = "exFAT Dosya Sistemi Desteği — KB955704 (Windows XP SP3 x86 / MUI Korumalı)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblExFatDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nTemiz Windows XP SP3 kurulumlarına modern exFAT biçimli taşınabilir bellekleri okuma/yazma desteği (exfat.sys / uexfat.dll) kazandırır.");
            cardExFat.Controls.Add(_lblExFatDesc);

            _btnInstallExFat = new AeroButton
            {
                Text = "exFAT Desteğini Kur (KB955704)",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallExFat.Click += (s, ev) => RunAsync("exFAT Dosya Sistemi Desteği (KB955704)", () =>
            {
                var st = FileSystemManager.InstallExFatSupport(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.RebootRequired || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallExFat, false);
            cardExFat.Controls.Add(_btnInstallExFat);

            var btnExFatSource = new AeroButton
            {
                Text = "Microsoft Update Catalog Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnExFatSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("XP_EXFAT_KB955704_ENU"), AppendLog);
            cardExFat.Controls.Add(btnExFatSource);

            RecalculateCardLayout(cardExFat);
            _flowTab1.Controls.Add(cardExFat);

            // Card 7: Microsoft Security Update MS17-010 / KB4012598
            var cardMs17 = new AeroCard
            {
                Width = cardWidth,
                Height = 124,
                Title = "Microsoft Güvenlik Güncellemesi — MS17-010 / KB4012598 (SMBv1 srv.sys Yaması)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblMs17Desc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nEternalBlue / WannaCry (MS17-010) SMB güvenlik açığını gideren resmi Microsoft acil durum yaması. Yalnızca doğrulanmış yerel paketle çalışır.");
            cardMs17.Controls.Add(_lblMs17Desc);

            _btnInstallMs17 = new AeroButton
            {
                Text = "MS17-010 Yamasını Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallMs17.Click += (s, ev) => RunAsync("MS17-010 (KB4012598) Güvenlik Yaması", () =>
            {
                var st = SystemUpdateManager.InstallMs17_010(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.RebootRequired || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallMs17, false);
            cardMs17.Controls.Add(_btnInstallMs17);

            var btnMs17Source = new AeroButton
            {
                Text = "KB4012598 Resmi Katalog Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnMs17Source.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("XP_MS17_010_KB4012598_X86"), AppendLog);
            cardMs17.Controls.Add(btnMs17Source);

            RecalculateCardLayout(cardMs17);
            _flowTab1.Controls.Add(cardMs17);

            // Card 8: Windows Installer 4.5 — KB942288
            var cardMsi45 = new AeroCard
            {
                Width = cardWidth,
                Height = 118,
                Title = "Windows Installer 4.5 — KB942288 (Windows XP SP3 x86 / Vista SP2 Yerleşik)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblMsi45Desc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nWindows XP üzerindeki msi.dll altyapısını 4.5 sürümüne yükseltir. Windows Vista SP2 üzerinde zaten yerleşik olduğundan gereksiz kurulum yapılmaz.");
            cardMsi45.Controls.Add(_lblMsi45Desc);

            _btnInstallMsi45 = new AeroButton
            {
                Text = "Windows Installer 4.5 Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallMsi45.Click += (s, ev) => RunAsync("Windows Installer 4.5 (KB942288)", () =>
            {
                var st = SystemUpdateManager.InstallWindowsInstaller45(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.RebootRequired || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallMsi45, false);
            cardMsi45.Controls.Add(_btnInstallMsi45);

            var btnMsi45Source = new AeroButton
            {
                Text = "KB942288 Resmi Katalog Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnMsi45Source.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("XP_MSI45_KB942288_X86"), AppendLog);
            cardMsi45.Controls.Add(btnMsi45Source);

            RecalculateCardLayout(cardMsi45);
            _flowTab1.Controls.Add(cardMsi45);

            // Card 9: WPA2 Wireless & Advanced Network Diagnostics
            var cardWifi = new AeroCard
            {
                Width = cardWidth,
                Height = 124,
                Title = "WPA2 Kablosuz Uyumluluk & Gelişmiş Ağ Tanılama (WZCSVC / WMI)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblWifiDiagDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Windows XP SP3 yerel olarak WPA2 protokol desteğine sahiptir (KB917021 yalnızca XP SP2 Grup İlkesi içindir); ancak kablosuz ağ kartı sürücüsünün WPA2/AES desteklemesi gerekir. Tüm bağdaştırıcıları, sürücü sürümlerini, IP/Ağ Geçidi/DNS ve kablosuz hizmet durumunu incelemek için tıklayın.");
            cardWifi.Controls.Add(_lblWifiDiagDesc);

            var btnScanWifi = new AeroButton
            {
                Text = "Kablosuz & Ağ Tanılamayı Çalıştır",
                Location = new Point(cardWidth - 244, 44),
                Size = new Size(230, 34),
                IsSuccessVariant = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnScanWifi.Click += (s, ev) => RunAsync("Kablosuz & Ağ Tanılama", () =>
            {
                var rep = NetworkDiagnostics.ScanWirelessCompatibility(AppendLog);
                BeginInvoke(new Action(() =>
                {
                    if (_lblWifiDiagDesc != null && !_lblWifiDiagDesc.IsDisposed && rep != null)
                    {
                        _lblWifiDiagDesc.Text = rep.FormattedSummary;
                        UpdateFlowCardsLayout(_flowTab1);
                    }
                }));
                return true;
            });
            RegisterActionButton(btnScanWifi, true);
            cardWifi.Controls.Add(btnScanWifi);

            RecalculateCardLayout(cardWifi);
            _flowTab1.Controls.Add(cardWifi);

            // Card 10: DNS Profile Manager (IPv4 WMI)
            var cardDns = new AeroCard
            {
                Width = cardWidth,
                Height = 215,
                Title = "DNS Profil Yöneticisi (Cloudflare, Google, Özel IPv4 & DHCP Yedekli)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblDnsDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Seçili ağ bağdaştırıcısının IP adresi, alt ağ maskesi, ağ geçidi ve IP DHCP moduna dokunmadan yalnızca IPv4 DNS sunucularını yapılandırır ve önceki durumu yedekler.",
                hasRightButtons: false);
            cardDns.Controls.Add(lblDnsDesc);

            var lblAdapterSelect = new Label
            {
                Text = "Bağdaştırıcı:",
                Location = new Point(16, 86),
                Size = new Size(80, 20),
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold)
            };
            cardDns.Controls.Add(lblAdapterSelect);

            _cmbDnsAdapters = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(98, 83),
                Size = new Size(Math.Max(240, cardWidth - 220), 23),
                Font = AeroTheme.GetSafeFont(8.25f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            cardDns.Controls.Add(_cmbDnsAdapters);

            var btnRefreshDnsAdapters = new AeroButton
            {
                Text = "Yenile",
                Location = new Point(cardWidth - 112, 81),
                Size = new Size(96, 25),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRefreshDnsAdapters.Click += (s, ev) => PopulateDnsAdaptersCombo();
            cardDns.Controls.Add(btnRefreshDnsAdapters);

            var lblCustomDns = new Label
            {
                Text = "Özel DNS 1 / 2:",
                Location = new Point(16, 115),
                Size = new Size(82, 20),
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8.25f)
            };
            cardDns.Controls.Add(lblCustomDns);

            _txtCustomDns1 = new TextBox
            {
                Text = "1.1.1.1",
                Location = new Point(98, 112),
                Size = new Size(110, 22),
                Font = AeroTheme.GetSafeFont(8.25f)
            };
            cardDns.Controls.Add(_txtCustomDns1);

            _txtCustomDns2 = new TextBox
            {
                Text = "1.0.0.1",
                Location = new Point(214, 112),
                Size = new Size(110, 22),
                Font = AeroTheme.GetSafeFont(8.25f)
            };
            cardDns.Controls.Add(_txtCustomDns2);

            var btnDnsCloudflare = new AeroButton
            {
                Text = "Cloudflare (1.1.1.1)",
                Location = new Point(16, 142),
                Size = new Size(150, 28),
                IsPrimary = true
            };
            btnDnsCloudflare.Click += (s, ev) => TriggerDnsProfileAction("Cloudflare IPv4", DnsManager.CloudflareIpv4Dns);
            RegisterActionButton(btnDnsCloudflare, true);
            cardDns.Controls.Add(btnDnsCloudflare);

            var btnDnsGoogle = new AeroButton
            {
                Text = "Google (8.8.8.8)",
                Location = new Point(172, 142),
                Size = new Size(140, 28),
                IsPrimary = true
            };
            btnDnsGoogle.Click += (s, ev) => TriggerDnsProfileAction("Google Public DNS", DnsManager.GoogleIpv4Dns);
            RegisterActionButton(btnDnsGoogle, true);
            cardDns.Controls.Add(btnDnsGoogle);

            var btnDnsCustom = new AeroButton
            {
                Text = "Özel DNS Uygula",
                Location = new Point(318, 142),
                Size = new Size(140, 28),
                IsSuccessVariant = true
            };
            btnDnsCustom.Click += (s, ev) =>
            {
                string d1 = _txtCustomDns1.Text;
                string d2 = _txtCustomDns2.Text;
                TriggerDnsProfileAction("Özel IPv4 DNS", new[] { d1, d2 });
            };
            RegisterActionButton(btnDnsCustom, true);
            cardDns.Controls.Add(btnDnsCustom);

            var btnDnsDhcp = new AeroButton
            {
                Text = "Otomatik (DHCP)",
                Location = new Point(16, 176),
                Size = new Size(150, 28),
                IsPrimary = false
            };
            btnDnsDhcp.Click += (s, ev) => TriggerDnsDhcpOrRestoreAction(restoreBackup: false);
            RegisterActionButton(btnDnsDhcp, true);
            cardDns.Controls.Add(btnDnsDhcp);

            var btnDnsRestore = new AeroButton
            {
                Text = "Önceki DNS'i Geri Yükle",
                Location = new Point(172, 176),
                Size = new Size(180, 28),
                IsPrimary = false
            };
            btnDnsRestore.Click += (s, ev) => TriggerDnsDhcpOrRestoreAction(restoreBackup: true);
            RegisterActionButton(btnDnsRestore, true);
            cardDns.Controls.Add(btnDnsRestore);

            RecalculateCardLayout(cardDns);
            _flowTab1.Controls.Add(cardDns);
        }

        private void PopulateDnsAdaptersCombo()
        {
            if (_cmbDnsAdapters == null || _cmbDnsAdapters.IsDisposed)
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                var adapters = DnsManager.GetActiveAdapters();
                if (IsDisposed || Disposing || !IsHandleCreated)
                    return;

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (_cmbDnsAdapters == null || _cmbDnsAdapters.IsDisposed)
                            return;

                        _cmbDnsAdapters.Items.Clear();
                        foreach (var item in adapters)
                        {
                            _cmbDnsAdapters.Items.Add(item);
                        }
                        if (_cmbDnsAdapters.Items.Count > 0)
                        {
                            _cmbDnsAdapters.SelectedIndex = 0;
                        }
                    }));
                }
                catch { }
            });
        }

        private void TriggerDnsProfileAction(string profileName, string[] servers)
        {
            var selected = _cmbDnsAdapters?.SelectedItem as DnsAdapterItem;
            if (selected == null)
            {
                AppendLog("[UYARI] Lütfen önce DNS uygulanacak aktif bir ağ bağdaştırıcısı seçin.", LogLevel.Warning);
                return;
            }

            string settingId = selected.SettingId;
            string desc = selected.Description;
            RunAsync($"DNS Profili ({profileName})", () =>
            {
                bool ok = DnsManager.ApplyDnsProfile(this, settingId, desc, profileName, servers, AppendLog);
                PopulateDnsAdaptersCombo();
                return ok;
            });
        }

        private void TriggerDnsDhcpOrRestoreAction(bool restoreBackup)
        {
            var selected = _cmbDnsAdapters?.SelectedItem as DnsAdapterItem;
            if (selected == null)
            {
                AppendLog("[UYARI] Lütfen önce hedef ağ bağdaştırıcısını seçin.", LogLevel.Warning);
                return;
            }

            string settingId = selected.SettingId;
            string desc = selected.Description;
            string opName = restoreBackup ? "Önceki DNS Yapılandırmasını Geri Yükleme" : "DHCP Otomatik DNS";

            RunAsync(opName, () =>
            {
                bool ok = restoreBackup
                    ? DnsManager.RestorePreviousDns(this, settingId, desc, AppendLog)
                    : DnsManager.ApplyDhcpAutomaticDns(this, settingId, desc, AppendLog);
                PopulateDnsAdaptersCombo();
                return ok;
            });
        }

        #endregion
    }
}
