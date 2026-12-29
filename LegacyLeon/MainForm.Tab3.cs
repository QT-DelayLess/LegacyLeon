using System.Drawing;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;
using LegacyLeon.Theme;

namespace LegacyLeon
{
    public partial class MainForm
    {
        #region Tab 3: Libraries & Multimedia (3. Kütüphaneler & Multimedya)

        private void BuildTab3Runtimes(Panel parent)
        {
            _flowTab3 = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(_flowTab3);

            // Card 1: DirectX 9.0c
            _cardDx = new AeroCard
            {
                Width = cardWidth,
                Height = 108,
                Title = "DirectX 9.0c June 2010 Redistributable (d3dx9_43.dll)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblDxDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\n'tools\\directx\\DXSETUP.exe' veya 'tools\\directx_jun2010_redist.exe' paketini sessizce (/silent) kurar.");
            _cardDx.Controls.Add(_lblDxDesc);

            var btnInstallDx9 = new AeroButton
            {
                Text = "DirectX 9.0c Kur (Sessiz)",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallDx9.Click += (s, ev) => RunAsync("DirectX 9.0c Kurulumu", () =>
            {
                bool ok = RuntimeOrchestrator.InstallDirectX9(AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnInstallDx9, true);
            _cardDx.Controls.Add(btnInstallDx9);

            RecalculateCardLayout(_cardDx);
            _flowTab3.Controls.Add(_cardDx);

            // Card 2: VC++ AIO
            _cardVc = new AeroCard
            {
                Width = cardWidth,
                Height = 116,
                Title = "Visual C++ Runtimes All-In-One (2005, 2008, 2010, 2012, 2013, 2015-2019)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblVcDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nVisual C++ çalışma zamanı paketlerini sırayla sessiz parametrelerle (/passive /norestart) kurar. Önemli: Windows XP SP3 için son uyumlu sürüm VC++ 2019 (14.28.29213) sürümüdür; 14.30+ (2022) XP'de çalışmaz.");
            _cardVc.Controls.Add(_lblVcDesc);

            var btnInstallVcAio = new AeroButton
            {
                Text = "VC++ AIO Paketini Kur",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallVcAio.Click += (s, ev) => RunAsync("Visual C++ AIO Kurulumu", () =>
            {
                bool ok = RuntimeOrchestrator.InstallVisualCppAio(AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnInstallVcAio, true);
            _cardVc.Controls.Add(btnInstallVcAio);

            RecalculateCardLayout(_cardVc);
            _flowTab3.Controls.Add(_cardVc);

            // Card 3: .NET Framework Chain
            _cardNet = new AeroCard
            {
                Width = cardWidth,
                Height = 116,
                Title = ".NET Framework Çevrimdışı Zinciri (.NET 3.5 SP1 & .NET 4.0 Full)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblNetDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nLegacyLeon ve modern C# araçlarının çalışması için gereken temel .NET çalışma zamanlarını 'tools\\dotnetfx35.exe' ve 'tools\\dotNetFx40_Full_x86_x64.exe' üzerinden sessizce dağıtır.");
            _cardNet.Controls.Add(_lblNetDesc);

            var btnInstallNet35 = new AeroButton
            {
                Text = ".NET 3.5 SP1 Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 30),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallNet35.Click += (s, ev) => RunAsync(".NET 3.5 Kurulumu", () =>
            {
                bool ok = RuntimeOrchestrator.InstallDotNet35(AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnInstallNet35, true);
            _cardNet.Controls.Add(btnInstallNet35);

            var btnInstallNet40 = new AeroButton
            {
                Text = ".NET 4.0 Full Kur",
                Location = new Point(cardWidth - 244, 74),
                Size = new Size(230, 30),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallNet40.Click += (s, ev) => RunAsync(".NET 4.0 Kurulumu", () =>
            {
                bool ok = RuntimeOrchestrator.InstallDotNet40(AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(btnInstallNet40, true);
            _cardNet.Controls.Add(btnInstallNet40);

            RecalculateCardLayout(_cardNet);
            _flowTab3.Controls.Add(_cardNet);

            // Card 4: 7-Zip File Archiver
            var card7Zip = new AeroCard
            {
                Width = cardWidth,
                Height = 152,
                Title = "7-Zip Arşiv Yöneticisi (7z, ZIP, RAR, XZ — LGPL v2.1+)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lbl7ZipDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nResmi 7-Zip paketi ile 7z ve yaygın arşiv biçimleri için yerel destek sağlar.");
            card7Zip.Controls.Add(_lbl7ZipDesc);

            _chk7ZipAssoc = new CheckBox
            {
                Text = ".7z, .zip ve .rar uzantılarını yedek alarak 7-Zip ile ilişkilendir (İsteğe bağlı)",
                Location = new Point(18, 98),
                Size = new Size(cardWidth - 280, 22),
                Checked = false,
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            card7Zip.Controls.Add(_chk7ZipAssoc);

            _chk7ZipInteractive = new CheckBox
            {
                Text = "Etkileşimli kurulum penceresi kullan (/S yerine)",
                Location = new Point(18, 122),
                Size = new Size(cardWidth - 280, 22),
                Checked = false,
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            card7Zip.Controls.Add(_chk7ZipInteractive);

            _btnInstall7ZipSilent = new AeroButton
            {
                Text = "7-Zip Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstall7ZipSilent.Click += (s, ev) =>
            {
                bool assoc = _chk7ZipAssoc.Checked;
                bool interactive = _chk7ZipInteractive.Checked;
                RunAsync("7-Zip Kurulumu", () =>
                {
                    var st = ArchiveUtilityManager.Install7Zip(this, interactiveMode: interactive, associateExtensions: assoc, logger: AppendLog, progressCallback: p => SetProgress(p));
                    StartRuntimeScanAsync();
                    return st == PackageStatus.InstallationSucceeded || st == PackageStatus.AlreadyInstalled;
                });
            };
            RegisterActionButton(_btnInstall7ZipSilent, false);
            card7Zip.Controls.Add(_btnInstall7ZipSilent);

            var btn7ZipSource = new AeroButton
            {
                Text = "Resmi 7-Zip İndirme Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btn7ZipSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage(_systemSpecs.Is64Bit ? "SEVENZIP_X64" : "SEVENZIP_X86"), AppendLog);
            card7Zip.Controls.Add(btn7ZipSource);

            RecalculateCardLayout(card7Zip);
            _flowTab3.Controls.Add(card7Zip);

            // Card 5: LAV Filters
            var cardLav = new AeroCard
            {
                Width = cardWidth,
                Height = 122,
                Title = "LAV DirectShow Filters (MP4, MKV, H.264 — XP SP3 İçin 0.70.2 Politikası)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblLavDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nWindows XP SP3 için son uyumlu sürüm olan 0.70.2 politikasını uygular (0.71.0+ XP üzerinde engellenir).");
            cardLav.Controls.Add(_lblLavDesc);

            _btnInstallLav = new AeroButton
            {
                Text = "LAV Filters Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(112, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallLav.Click += (s, ev) => RunAsync("LAV Filters Kurulumu", () =>
            {
                var st = MediaRuntimeManager.InstallLavFilters(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallLav, false);
            cardLav.Controls.Add(_btnInstallLav);

            _btnUninstallLav = new AeroButton
            {
                Text = "LAV Kaldır",
                Location = new Point(cardWidth - 126, 40),
                Size = new Size(112, 32),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnUninstallLav.Click += (s, ev) => RunAsync("LAV Filters Kaldırma", () =>
            {
                bool ok = MediaRuntimeManager.UninstallLavFilters(this, AppendLog);
                StartRuntimeScanAsync();
                return ok;
            });
            RegisterActionButton(_btnUninstallLav, false);
            cardLav.Controls.Add(_btnUninstallLav);

            var btnLavSource = new AeroButton
            {
                Text = "LAV Filters 0.70.2 GitHub",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnLavSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("LAV_FILTERS_XP_0702"), AppendLog);
            cardLav.Controls.Add(btnLavSource);

            RecalculateCardLayout(cardLav);
            _flowTab3.Controls.Add(cardLav);

            // Card 6: OpenAL 1.1
            var cardOpenAl = new AeroCard
            {
                Width = cardWidth,
                Height = 118,
                Title = "OpenAL 1.1 Ses Çalışma Zamanı (oalinst.exe)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblOpenAlDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nEski oyunlar ve multimedya uygulamaları için resmi OpenAL 1.1 çalışma zamanını (OpenAL32.dll) sağlar.");
            cardOpenAl.Controls.Add(_lblOpenAlDesc);

            _btnInstallOpenAl = new AeroButton
            {
                Text = "OpenAL 1.1 Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallOpenAl.Click += (s, ev) => RunAsync("OpenAL 1.1 Kurulumu", () =>
            {
                var st = MediaRuntimeManager.InstallOpenAL(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallOpenAl, false);
            cardOpenAl.Controls.Add(_btnInstallOpenAl);

            var btnOpenAlSource = new AeroButton
            {
                Text = "Resmi OpenAL İndirme Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnOpenAlSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("OPENAL_11"), AppendLog);
            cardOpenAl.Controls.Add(btnOpenAlSource);

            RecalculateCardLayout(cardOpenAl);
            _flowTab3.Controls.Add(cardOpenAl);

            // Card 7: Microsoft XNA Framework 4.0
            var cardXna = new AeroCard
            {
                Width = cardWidth,
                Height = 118,
                Title = "Microsoft XNA Framework Redistributable 4.0 (xnafx40_redist.msi)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblXnaDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nWindows XP ve Vista üzerinde XNA 4.0 tabanlı oyunların çalışması için resmi Microsoft MSI paketini doğrular ve kurar.");
            cardXna.Controls.Add(_lblXnaDesc);

            _btnInstallXna = new AeroButton
            {
                Text = "XNA Framework 4.0 Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallXna.Click += (s, ev) => RunAsync("XNA Framework 4.0 Kurulumu", () =>
            {
                var st = MediaRuntimeManager.InstallXnaFramework40(this, AppendLog, p => SetProgress(p));
                StartRuntimeScanAsync();
                return st == PackageStatus.InstallationSucceeded || st == PackageStatus.RebootRequired || st == PackageStatus.AlreadyInstalled;
            });
            RegisterActionButton(_btnInstallXna, false);
            cardXna.Controls.Add(_btnInstallXna);

            var btnXnaSource = new AeroButton
            {
                Text = "Microsoft XNA 4.0 İndir",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnXnaSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("XNA_FRAMEWORK_40"), AppendLog);
            cardXna.Controls.Add(btnXnaSource);

            RecalculateCardLayout(cardXna);
            _flowTab3.Controls.Add(cardXna);

            // Card 8: IrfanView Image Viewer
            var cardIrfan = new AeroCard
            {
                Width = cardWidth,
                Height = 134,
                Title = "IrfanView Hafif Resim Görüntüleyici (Freeware — Kullanıcı Paketi)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblIrfanDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nEski Windows kurulumları için hızlı resim görüntüleyici. Kişisel kullanım için ücretsizdir (Freeware); sistem resim görüntüleyicisini zorla değiştirmez.");
            cardIrfan.Controls.Add(_lblIrfanDesc);

            _chkIrfanAssoc = new CheckBox
            {
                Text = "JPEG/PNG/BMP uzantılarını yedek alarak IrfanView ile ilişkilendir (İsteğe bağlı)",
                Location = new Point(18, 98),
                Size = new Size(cardWidth - 280, 22),
                Checked = false,
                ForeColor = AeroTheme.TextDark,
                Font = AeroTheme.GetSafeFont(8f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            cardIrfan.Controls.Add(_chkIrfanAssoc);

            _btnInstallIrfan = new AeroButton
            {
                Text = "IrfanView Kur",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(112, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstallIrfan.Click += (s, ev) =>
            {
                bool assoc = _chkIrfanAssoc.Checked;
                RunAsync("IrfanView Kurulumu", () =>
                {
                    var st = ImageViewerManager.InstallIrfanView(this, associateImages: assoc, logger: AppendLog, progressCallback: p => SetProgress(p));
                    StartRuntimeScanAsync();
                    return st == PackageStatus.InstallationSucceeded || st == PackageStatus.AlreadyInstalled;
                });
            };
            RegisterActionButton(_btnInstallIrfan, false);
            cardIrfan.Controls.Add(_btnInstallIrfan);

            var btnRestoreIrfanAssoc = new AeroButton
            {
                Text = "İlişkiyi Geri Al",
                Location = new Point(cardWidth - 126, 40),
                Size = new Size(112, 32),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRestoreIrfanAssoc.Click += (s, ev) => RunAsync("Resim İlişkilendirmelerini Geri Yükleme", () =>
                ImageViewerManager.RestoreImageAssociations(this, AppendLog));
            RegisterActionButton(btnRestoreIrfanAssoc, true);
            cardIrfan.Controls.Add(btnRestoreIrfanAssoc);

            var btnIrfanSource = new AeroButton
            {
                Text = "Resmi IrfanView Sitesi",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnIrfanSource.Click += (s, ev) =>
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage(_systemSpecs.Is64Bit ? "IRFANVIEW_X64" : "IRFANVIEW_X86"), AppendLog);
            cardIrfan.Controls.Add(btnIrfanSource);

            RecalculateCardLayout(cardIrfan);
            _flowTab3.Controls.Add(cardIrfan);

            // Card 9: DSOAL — DirectSound3D / EAX Compatibility (Per-Game)
            var cardDsoal = new AeroCard
            {
                Width = cardWidth,
                Height = 148,
                Title = "DirectSound3D / EAX Uyumluluğu (DSOAL)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblDsoalDesc = CreateCardDescriptionLabel(
                cardWidth,
                "XP döneminden kalan DirectSound3D ve EAX kullanan oyunlarda gelişmiş ses desteği sağlamayı amaçlar. Yalnızca seçilen oyun klasörüne uygulanır.");
            cardDsoal.Controls.Add(_lblDsoalDesc);

            var btnDeployDsoal = new AeroButton
            {
                Text = "Oyun Seç & DSOAL Kur",
                Location = new Point(cardWidth - 244, 38),
                Size = new Size(230, 30),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnDeployDsoal.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Oyun Çalıştırılabilir Dosyası (*.exe)|*.exe";
                    ofd.Title = "DSOAL Uygulanacak Oyunun .exe Dosyasını Seçin";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedExe = ofd.FileName;
                        RunAsync("Oyun Klasörüne DSOAL Kurulumu", () =>
                            GameAudioCompatManager.DeployDsoalToGame(this, selectedExe, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnDeployDsoal, true);
            cardDsoal.Controls.Add(btnDeployDsoal);

            var btnRollbackDsoal = new AeroButton
            {
                Text = "Mevcut DSOAL Kurulumunu Geri Al",
                Location = new Point(cardWidth - 244, 72),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRollbackDsoal.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Oyun Çalıştırılabilir Dosyası (*.exe)|*.exe";
                    ofd.Title = "DSOAL Geri Alınacak Oyunun .exe Dosyasını Seçin";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedExe = ofd.FileName;
                        RunAsync("DSOAL Geri Alma (Rollback)", () =>
                            GameAudioCompatManager.RollbackDsoalFromGame(this, selectedExe, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnRollbackDsoal, true);
            cardDsoal.Controls.Add(btnRollbackDsoal);

            var btnDsoalAbout = new AeroButton
            {
                Text = "DSOAL Hakkında",
                Location = new Point(cardWidth - 244, 104),
                Size = new Size(230, 26),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnDsoalAbout.Click += (s, ev) => GameAudioCompatManager.ShowDsoalAboutDialog(this);
            cardDsoal.Controls.Add(btnDsoalAbout);

            RecalculateCardLayout(cardDsoal);
            _flowTab3.Controls.Add(cardDsoal);

            // Card 10: SumatraPDF 3.1.2 Portable (Pinned XP/Vista Release, PE 5.01)
            var cardSumatra = new AeroCard
            {
                Width = cardWidth,
                Height = 118,
                Title = "SumatraPDF 3.1.2 Taşınabilir PDF Okuyucu (XP/Vista Sabit Sürüm — PE 5.01)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblSumatraDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nWindows XP SP3 ve Vista SP2 uyumlu son sabit sürüm: 3.1.2 (3.2+ XP/Vista desteğini düşürmüştür).");
            cardSumatra.Controls.Add(_lblSumatraDesc);

            var btnLaunchSumatra = new AeroButton
            {
                Text = "SumatraPDF Başlat (Taşınabilir)",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnLaunchSumatra.Click += (s, ev) => RunAsync("SumatraPDF 3.1.2 Başlatma", () =>
                ImageViewerManager.LaunchSumatraPdf(AppendLog));
            RegisterActionButton(btnLaunchSumatra, true);
            cardSumatra.Controls.Add(btnLaunchSumatra);

            var btnSumatraSource = new AeroButton
            {
                Text = "Resmi 3.1.2 Arşiv Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnSumatraSource.Click += (s, ev) => ImageViewerManager.OpenSumatraPdfDownloadPage();
            cardSumatra.Controls.Add(btnSumatraSource);

            RecalculateCardLayout(cardSumatra);
            _flowTab3.Controls.Add(cardSumatra);

            // Card 11: cnc-ddraw v7.1.0.0 DirectDraw Wrapper (Per-Game, PE 5.01)
            var cardCncDdraw = new AeroCard
            {
                Width = cardWidth,
                Height = 148,
                Title = "DirectDraw Oyun Görüntü Wrapper'ı (cnc-ddraw v7.1.0.0 — Oyun Bazlı)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblCncDdrawDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nEski 2D/DirectDraw oyunlarında renk paleti ve ölçekleme sorunlarını çözer. Yalnızca seçilen oyun klasörüne uygulanır.");
            cardCncDdraw.Controls.Add(_lblCncDdrawDesc);

            var btnDeployCncDdraw = new AeroButton
            {
                Text = "Oyun Seç & cnc-ddraw Kur",
                Location = new Point(cardWidth - 244, 38),
                Size = new Size(230, 30),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnDeployCncDdraw.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Oyun Çalıştırılabilir Dosyası (*.exe)|*.exe";
                    ofd.Title = "cnc-ddraw Uygulanacak 32-bit Oyunun .exe Dosyasını Seçin";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedExe = ofd.FileName;
                        RunAsync("Oyun Klasörüne cnc-ddraw Kurulumu", () =>
                            GameGraphicsCompatManager.DeployCncDdrawToGame(this, selectedExe, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnDeployCncDdraw, true);
            cardCncDdraw.Controls.Add(btnDeployCncDdraw);

            var btnRollbackCncDdraw = new AeroButton
            {
                Text = "Mevcut cnc-ddraw Kurulumunu Geri Al",
                Location = new Point(cardWidth - 244, 72),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRollbackCncDdraw.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Oyun Çalıştırılabilir Dosyası (*.exe)|*.exe";
                    ofd.Title = "cnc-ddraw Geri Alınacak Oyunun .exe Dosyasını Seçin";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedExe = ofd.FileName;
                        RunAsync("cnc-ddraw Geri Alma (Rollback)", () =>
                            GameGraphicsCompatManager.RollbackCncDdrawFromGame(this, selectedExe, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnRollbackCncDdraw, true);
            cardCncDdraw.Controls.Add(btnRollbackCncDdraw);

            var btnCncDdrawSource = new AeroButton
            {
                Text = "cnc-ddraw v7.1.0.0 GitHub",
                Location = new Point(cardWidth - 244, 104),
                Size = new Size(230, 26),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnCncDdrawSource.Click += (s, ev) =>
            {
                try { System.Diagnostics.Process.Start("https://github.com/FunkyFr3sh/cnc-ddraw/releases/tag/v7.1.0.0"); } catch { }
            };
            cardCncDdraw.Controls.Add(btnCncDdrawSource);

            RecalculateCardLayout(cardCncDdraw);
            _flowTab3.Controls.Add(cardCncDdraw);
        }

        #endregion
    }
}
