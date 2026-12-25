using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;
using LegacyLeon.Theme;

namespace LegacyLeon
{
    public partial class MainForm : Form
    {
        private Panel[] _tabPages;
        private BrowserInstaller.SystemSpecs _systemSpecs;
        private RuntimeOrchestrator.RuntimeStatus _runtimeStatus;
        private volatile bool _isBusy = false;
        private int _isRuntimeScanning = 0;

        // Baseline OS/Architecture/Package eligibility per action button
        private readonly Dictionary<Button, bool> _actionButtonEligibility = new Dictionary<Button, bool>();
        private readonly Dictionary<Control, int> _controlBaseTops = new Dictionary<Control, int>();

        // Tab 1 dynamic status UI references
        private FlowLayoutPanel _flowTab1;
        private Label _lblTlsDesc;
        private Label _lblPosDesc;
        private Label _lblExFatDesc;
        private AeroButton _btnInstallExFat;
        private Label _lblMs17Desc;
        private AeroButton _btnInstallMs17;
        private Label _lblMsi45Desc;
        private AeroButton _btnInstallMsi45;
        private Label _lblWifiDiagDesc;
        private ComboBox _cmbDnsAdapters;
        private TextBox _txtCustomDns1;
        private TextBox _txtCustomDns2;

        // Tab 3 async runtime & multimedia scan UI references
        private FlowLayoutPanel _flowTab3;
        private AeroCard _cardDx;
        private AeroCard _cardVc;
        private AeroCard _cardNet;
        private Label _lblDxDesc;
        private Label _lblVcDesc;
        private Label _lblNetDesc;
        private Label _lbl7ZipDesc;
        private AeroButton _btnInstall7ZipSilent;
        private CheckBox _chk7ZipAssoc;
        private Label _lblLavDesc;
        private AeroButton _btnInstallLav;
        private AeroButton _btnUninstallLav;
        private Label _lblOpenAlDesc;
        private AeroButton _btnInstallOpenAl;
        private Label _lblXnaDesc;
        private AeroButton _btnInstallXna;
        private Label _lblIrfanDesc;
        private AeroButton _btnInstallIrfan;
        private CheckBox _chkIrfanAssoc;
        private Label _lblDsoalDesc;

        // Tab 5 visual modernization UI references
        private FlowLayoutPanel _flowTab5;
        private Label _lblClearTypeDesc;

        private const string CardDescriptionTag = "CardDescription";
        private const string FullWidthDescriptionTag = "FullWidthDescription";

        public MainForm()
        {
            InitializeComponent();

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);

            DoubleBuffered = true;
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            SetupWindowStyle();
            CheckAdminPrivileges();
            DetectOperatingSystem();
            PackageCatalog.ReloadCatalog();
            BuildTabs();
            StartRuntimeScanAsync();

            AppendLog("LegacyLeon v1.1 başlatıldı. Windows XP / Vista Hazırlık ve Modernizasyon Paketi Hazır.", LogLevel.Success);
            AppendLog($"Algılanan Sistem: {_systemSpecs.OsName} ({_systemSpecs.ServicePack}) [{(_systemSpecs.Is64Bit ? "x64" : "x86")}], RAM: {_systemSpecs.TotalRamGB:N1} GB, Çekirdek: {_systemSpecs.CpuCores}", LogLevel.Info);
        }

        private void SetupWindowStyle()
        {
            BackColor = AeroTheme.BgGradientTop;
            Font = AeroTheme.GetSafeFont(9f);

            // Apply XP-safe cached fallback fonts to Designer-initialized controls
            lblTitle.Font = AeroTheme.GetSafeFont(15.75f, FontStyle.Bold);
            lblSubtitle.Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Regular);
            lblOsBadge.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            lblAdminBadge.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            tabStrip.Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold);
            progressBar.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            lblLogHeader.Font = AeroTheme.GetSafeFont(9f, FontStyle.Bold);
            btnOpenToolsFolder.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnCopyLog.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnClearLog.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            rtbLog.Font = AeroTheme.GetSafeMonospaceFont(9f, FontStyle.Regular);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0)
                return;

            AeroTheme.PaintBackgroundGradient(e.Graphics, ClientRectangle);
        }

        private void pnlHeader_Paint(object sender, PaintEventArgs e)
        {
            var rect = pnlHeader.ClientRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Header glassy aqua gradient
            using (var brush = new LinearGradientBrush(
                rect,
                AeroTheme.HeaderAccentDark,
                AeroTheme.HeaderAccentLight,
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(brush, rect);
            }

            // Top-half glossy highlight arc
            AeroTheme.DrawGlossyHighlight(g, rect, 0, 80, 10);

            // Bottom glass border line
            using (var pen = new Pen(Color.FromArgb(125, 211, 252), 1f))
            {
                g.DrawLine(pen, 0, rect.Height - 1, rect.Width, rect.Height - 1);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_isBusy)
            {
                e.Cancel = true;
                AppendLog("[UYARI] Devam eden kritik bir sistem işlemi varken uygulama kapatılamaz. Lütfen işlemin tamamlanmasını bekleyin.", LogLevel.Warning);
                MessageBox.Show(
                    this,
                    "Devam eden kritik bir sistem işlemi var.\r\n\r\nKayıt defteri, sürücü veya çalışma zamanı kurulumunun yarıda kesilerek sistem kararlılığına zarar vermemesi için lütfen mevcut işlemin tamamlanmasını bekleyin.",
                    "LegacyLeon — İşlem Devam Ediyor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            base.OnFormClosing(e);
        }

        private void CheckAdminPrivileges()
        {
            bool isAdmin = ProcessRunner.IsAdministrator();

            if (isAdmin)
            {
                lblAdminBadge.Text = "[ADMIN] Yönetici Aktif";
                lblAdminBadge.BackColor = Color.FromArgb(16, 185, 129);
            }
            else
            {
                lblAdminBadge.Text = "[UYARI] Yönetici Eksik";
                lblAdminBadge.BackColor = Color.FromArgb(239, 68, 68);
                AppendLog("UYARI: LegacyLeon yönetici (Administrator) olarak başlatılmadı. Sistem değiştiren işlemler güvenlik kontrolü tarafından engellenecektir.", LogLevel.Warning);
            }
        }

        private void DetectOperatingSystem()
        {
            _systemSpecs = BrowserInstaller.InspectSystem();
            string bitness = _systemSpecs.Is64Bit ? "x64" : "x86";
            lblOsBadge.Text = $"[OS] {_systemSpecs.OsName} {bitness}";
        }

        #region Responsive Layout & Dynamic Card Sizing

        private int GetResponsiveCardWidth(FlowLayoutPanel flow)
        {
            if (flow == null || flow.IsDisposed)
                return 560;

            int clientW = flow.ClientSize.Width;
            if (clientW <= 0)
                return 560;

            int scrollReserve = flow.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + 8 : 25;
            return Math.Max(540, clientW - scrollReserve);
        }

        private FlowLayoutPanel CreateResponsiveFlowPanel(Panel parent)
        {
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 10, 0)
            };
            parent.Controls.Add(flow);
            AttachResponsiveFlowBehavior(flow);
            return flow;
        }

        private void AttachResponsiveFlowBehavior(FlowLayoutPanel flow)
        {
            flow.Resize += (s, e) => UpdateFlowCardsLayout(flow);
        }

        private void UpdateFlowCardsLayout(FlowLayoutPanel flow)
        {
            if (flow == null || flow.IsDisposed || flow.ClientSize.Width <= 0 || flow.ClientSize.Height <= 0)
                return;

            int newWidth = GetResponsiveCardWidth(flow);
            if (newWidth <= 0)
                return;

            flow.SuspendLayout();
            try
            {
                foreach (Control c in flow.Controls)
                {
                    if (c is AeroCard card && !card.IsDisposed)
                    {
                        if (card.Width != newWidth)
                        {
                            card.Width = newWidth;
                        }
                        RecalculateCardLayout(card);
                    }
                }
            }
            finally
            {
                flow.ResumeLayout(true);
            }
        }

        private void RecalculateCardLayout(AeroCard card)
        {
            if (card == null || card.IsDisposed || card.Width <= 0)
                return;

            int minControlsBottom = 96;
            bool hasRightColumnButtons = false;
            int rightButtonsMaxBottom = 0;

            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is Button btn && (btn.Anchor & AnchorStyles.Right) == AnchorStyles.Right)
                {
                    hasRightColumnButtons = true;
                    if (btn.Bottom > rightButtonsMaxBottom)
                    {
                        rightButtonsMaxBottom = btn.Bottom;
                    }
                }
            }

            int requiredDescBottom = 96;
            int lastDescLabelBottom = 40;
            bool hasFullWidthDescription = false;

            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is Label lbl && (Equals(lbl.Tag, CardDescriptionTag) || Equals(lbl.Tag, FullWidthDescriptionTag)))
                {
                    bool isFullWidth = Equals(lbl.Tag, FullWidthDescriptionTag) || !hasRightColumnButtons;
                    if (isFullWidth)
                    {
                        hasFullWidthDescription = true;
                    }

                    int rightMargin = isFullWidth ? 32 : 268;
                    int availableTextWidth = Math.Max(220, card.Width - rightMargin);
                    if (lbl.Width != availableTextWidth)
                    {
                        lbl.Width = availableTextWidth;
                    }

                    Size measured = TextRenderer.MeasureText(
                        lbl.Text ?? string.Empty,
                        lbl.Font ?? Font,
                        new Size(availableTextWidth, int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

                    int targetLabelHeight = Math.Max(42, measured.Height + 6);
                    if (lbl.Height != targetLabelHeight)
                    {
                        lbl.Height = targetLabelHeight;
                    }

                    lastDescLabelBottom = lbl.Bottom;
                    int descBottom = lbl.Bottom + 14;
                    if (descBottom > requiredDescBottom)
                        requiredDescBottom = descBottom;
                }
            }

            // Position CheckBox controls dynamically below the description label (idempotent, top-left anchored)
            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is CheckBox chk)
                {
                    if (chk.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                    {
                        chk.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    }

                    int targetChkTop = lastDescLabelBottom + 6;
                    if (chk.Top != targetChkTop)
                    {
                        chk.Top = targetChkTop;
                    }

                    int rightReserve = (hasRightColumnButtons && targetChkTop < rightButtonsMaxBottom + 6) ? 268 : 36;
                    int targetChkWidth = Math.Max(220, card.Width - rightReserve);
                    if (chk.Width != targetChkWidth)
                    {
                        chk.Width = targetChkWidth;
                    }

                    Size chkMeasured = TextRenderer.MeasureText(
                        chk.Text ?? string.Empty,
                        chk.Font ?? Font,
                        new Size(Math.Max(120, targetChkWidth - 24), int.MaxValue),
                        TextFormatFlags.WordBreak);
                    int targetChkHeight = Math.Max(22, chkMeasured.Height + 4);
                    if (chk.Height != targetChkHeight)
                    {
                        chk.Height = targetChkHeight;
                    }
                }
            }

            // For full-width description cards (e.g., DNS & ClearType), shift lower rows if wrapped description grows
            if (hasFullWidthDescription)
            {
                int minBaseTop = int.MaxValue;
                foreach (Control ctrl in card.Controls)
                {
                    if (!(ctrl is Label && (Equals(ctrl.Tag, CardDescriptionTag) || Equals(ctrl.Tag, FullWidthDescriptionTag))))
                    {
                        int baseTop;
                        if (!_controlBaseTops.TryGetValue(ctrl, out baseTop))
                        {
                            baseTop = ctrl.Top;
                            _controlBaseTops[ctrl] = baseTop;
                        }
                        if (baseTop < minBaseTop)
                        {
                            minBaseTop = baseTop;
                        }
                    }
                }

                if (minBaseTop != int.MaxValue)
                {
                    int verticalShift = Math.Max(0, (lastDescLabelBottom + 8) - minBaseTop);
                    foreach (Control ctrl in card.Controls)
                    {
                        if (!(ctrl is Label && (Equals(ctrl.Tag, CardDescriptionTag) || Equals(ctrl.Tag, FullWidthDescriptionTag))))
                        {
                            int targetTop = _controlBaseTops[ctrl] + verticalShift;
                            if (ctrl.Top != targetTop)
                            {
                                ctrl.Top = targetTop;
                            }
                        }
                    }
                }
            }

            foreach (Control ctrl in card.Controls)
            {
                if (!(ctrl is Label && (Equals(ctrl.Tag, CardDescriptionTag) || Equals(ctrl.Tag, FullWidthDescriptionTag))))
                {
                    int b = ctrl.Bottom + 14;
                    if (b > minControlsBottom)
                        minControlsBottom = b;
                }
            }

            int targetCardHeight = Math.Max(minControlsBottom, requiredDescBottom);
            if (card.Height != targetCardHeight)
            {
                card.Height = targetCardHeight;
            }
        }

        private Label CreateCardDescriptionLabel(int cardWidth, string text, bool hasRightButtons = true, bool isBold = false, Color? customColor = null)
        {
            int rightMargin = hasRightButtons ? 268 : 32;
            return new Label
            {
                Tag = hasRightButtons ? CardDescriptionTag : FullWidthDescriptionTag,
                Text = text,
                Location = new Point(16, 40),
                Size = new Size(Math.Max(220, cardWidth - rightMargin), 54),
                ForeColor = customColor ?? AeroTheme.TextMuted,
                Font = AeroTheme.GetSafeFont(8.5f, isBold ? FontStyle.Bold : FontStyle.Regular),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
        }

        private void RegisterActionButton(Button button, bool isEligible)
        {
            if (button == null)
                return;

            _actionButtonEligibility[button] = isEligible;
            button.Enabled = !_isBusy && isEligible;
        }

        private void UpdateButtonEligibility(Button button, bool isEligible)
        {
            if (button == null || button.IsDisposed)
                return;

            _actionButtonEligibility[button] = isEligible;
            button.Enabled = !_isBusy && isEligible;
        }

        private void SetActionButtonsBusyState(bool busy)
        {
            foreach (var kvp in _actionButtonEligibility)
            {
                Button btn = kvp.Key;
                bool isEligible = kvp.Value;
                if (btn != null && !btn.IsDisposed)
                {
                    btn.Enabled = !busy && isEligible;
                }
            }
        }

        #endregion

        private void BuildTabs()
        {
            _tabPages = new Panel[5];
            for (int i = 0; i < 5; i++)
            {
                var page = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.Transparent,
                    AutoScroll = true,
                    Visible = (i == 0)
                };
                _tabPages[i] = page;
                pnlContent.Controls.Add(page);
            }

            tabStrip.AddTab("1. İlk Yardım & Ağ", "Sertifika, exFAT, MS17-010, DNS");
            tabStrip.AddTab("2. Web Tarayıcıları", "Supermium & Mypal 68");
            tabStrip.AddTab("3. Kütüphaneler & Multimedya", "VC++, 7-Zip, LAV, OpenAL, DSOAL");
            tabStrip.AddTab("4. Donanım & Çekirdek", "AHCI, PAE 4GB+, Vista EXK");
            tabStrip.AddTab("5. Görsel Modernizasyon", "ClearType, XP Tema, Font");

            BuildTab1FirstAid(_tabPages[0]);
            BuildTab2Browsers(_tabPages[1]);
            BuildTab3Runtimes(_tabPages[2]);
            BuildTab4KernelTweaks(_tabPages[3]);
            BuildTab5VisualModernization(_tabPages[4]);
        }

        private void tabStrip_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_tabPages == null)
                return;

            int selected = tabStrip.SelectedIndex;
            for (int i = 0; i < _tabPages.Length; i++)
            {
                if (_tabPages[i] != null)
                {
                    _tabPages[i].Visible = (i == selected);
                }
            }
        }

        #region Tab 1: First Aid & Network (1. İlk Yardım & Ağ)

        private void BuildTab1FirstAid(Panel parent)
        {
            _flowTab1 = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(_flowTab1);

            // Card 1: Root Certificates
            var cardCert = new AeroCard
            {
                Width = cardWidth,
                Height = 120,
                Title = "Kök Sertifikaları Güncelle (Let's Encrypt ISRG X1, DigiCert G2, Sectigo)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblCertDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Windows XP ve Vista'da süresi dolan kök sertifikaları yeniler. ISRG Root X1, DigiCert Global Root G2 ve Sectigo USERTrust sertifikalarını doğrudan LocalMachine\\Root deposuna aktarır veya 'rootsupd.exe' paketini çalıştırır. Web sitelerinde SSL/TLS sertifika hatalarını çözer.");
            cardCert.Controls.Add(lblCertDesc);

            var btnInstallCerts = new AeroButton
            {
                Text = "Sertifikaları Güncelle",
                Location = new Point(cardWidth - 244, 42),
                Size = new Size(230, 32),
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
                Location = new Point(cardWidth - 244, 78),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRunRootsUpd.Click += (s, ev) => RunAsync("rootsupd.exe Paket Kurulumu", () =>
                CertManager.RunRootsUpdatePackage(AppendLog));
            RegisterActionButton(btnRunRootsUpd, true);
            cardCert.Controls.Add(btnRunRootsUpd);

            RecalculateCardLayout(cardCert);
            _flowTab1.Controls.Add(cardCert);

            // Card 2: TLS 1.2 Activation
            var cardTls = new AeroCard
            {
                Width = cardWidth,
                Height = 104,
                Title = "TLS 1.2 & .NET StrongCrypto Şifreleme Protokollerini Aç",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblTlsDesc = CreateCardDescriptionLabel(
                cardWidth,
                "TLS 1.2 Durumu: Kontrol ediliyor...\r\nKayıt defteri yedeği alarak SCHANNEL protokol anahtarlarını yapılandırır; Windows ve Internet Explorer üzerinden TLS 1.1 / 1.2 bağlantılarını etkinleştirir. Tüm .NET Framework sürümleri için SchUseStrongCrypto anahtarını aktif eder.");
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

            // Card 3: POSReady 2009 Hack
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

            // Card 4: Legacy Update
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
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnLaunchLegacyUpdate.Click += (s, ev) => RunAsync("Legacy Update", () =>
                CertManager.LaunchLegacyUpdate(AppendLog));
            RegisterActionButton(btnLaunchLegacyUpdate, true);
            cardLu.Controls.Add(btnLaunchLegacyUpdate);

            RecalculateCardLayout(cardLu);
            _flowTab1.Controls.Add(cardLu);

            // Card 5: exFAT File System Support (KB955704)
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

            // Card 6: Microsoft Security Update MS17-010 / KB4012598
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

            // Card 7: Windows Installer 4.5 — KB942288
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

            // Card 8: WPA2 Wireless & Advanced Network Diagnostics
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

            // Card 9: DNS Profile Manager (IPv4 WMI)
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

            // Row 1 DNS Action Buttons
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

            // Row 2 DNS Action Buttons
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

        #region Tab 2: Modern Browsers (2. Web Tarayıcıları)

        private void BuildTab2Browsers(Panel parent)
        {
            var flow = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(flow);

            // Card 1: Browser Advisor & Hardware Inspector
            var cardAdvisor = new AeroCard
            {
                Width = cardWidth,
                Height = 108,
                Title = "[ANALİZ] Tarayıcı Danışmanı & Sistem Özellikleri",
                Margin = new Padding(0, 0, 0, 8),
                HeaderColor = Color.FromArgb(200, 240, 240)
            };

            string advisorText =
                $"Sistem Donanımı: {_systemSpecs.TotalRamGB:N1} GB RAM | {_systemSpecs.CpuCores} CPU Çekirdeği | Mimari: {(_systemSpecs.Is64Bit ? "64-bit (x64)" : "32-bit (x86)")}\r\n" +
                $"Önerilen Tarayıcı: {_systemSpecs.RecommendedBrowser}\r\n" +
                $"{_systemSpecs.RecommendationReason}";

            var lblAdvisorDesc = CreateCardDescriptionLabel(
                cardWidth,
                advisorText,
                hasRightButtons: false,
                isBold: true,
                customColor: AeroTheme.HeaderAccentDark);
            cardAdvisor.Controls.Add(lblAdvisorDesc);
            RecalculateCardLayout(cardAdvisor);
            flow.Controls.Add(cardAdvisor);

            // Card 2: Supermium
            var cardSupermium = new AeroCard
            {
                Width = cardWidth,
                Height = 116,
                Title = "Supermium (Chromium Motoru — Güncel Web Standartları)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblSupermiumDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Windows XP ve Vista'ya uyarlanan Chromium tabanlı modern tarayıcı. Güncel web sitelerinin, HTML5 videoların ve eklentilerin büyük çoğunluğuyla uyumluluk sağlar (donanım ve DRM sınırlarına bağlı olarak bazı ağır özellikler farklılık gösterebilir. Önerilen: >= 1.5 GB RAM).");
            cardSupermium.Controls.Add(lblSupermiumDesc);

            var btnInstallSupermium = new AeroButton
            {
                Text = "Supermium Kur (Offline)",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallSupermium.Click += (s, ev) => RunAsync("Supermium Kurulumu", () =>
                BrowserInstaller.InstallSupermium(AppendLog, p => SetProgress(p)));
            RegisterActionButton(btnInstallSupermium, true);
            cardSupermium.Controls.Add(btnInstallSupermium);

            var btnSupermiumReleases = new AeroButton
            {
                Text = "GitHub Sürümleri Sayfası",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnSupermiumReleases.Click += (s, ev) => BrowserInstaller.OpenSupermiumDownloadPage();
            cardSupermium.Controls.Add(btnSupermiumReleases);

            RecalculateCardLayout(cardSupermium);
            flow.Controls.Add(cardSupermium);

            // Card 3: Mypal 68
            var cardMypal = new AeroCard
            {
                Width = cardWidth,
                Height = 116,
                Title = "Mypal 68 (Quantum Gecko Motoru — Düşük Donanım Dostu)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblMypalDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Eski ve düşük donanımlı sistemler (512 MB - 1.5 GB RAM, tek çekirdekli Pentium 4 / Athlon işlemciler) için optimize edilmiş Firefox Quantum tabanlı hafif tarayıcı. Düşük bellek tüketimiyle temel web gezintisi sunar.");
            cardMypal.Controls.Add(lblMypalDesc);

            var btnInstallMypal = new AeroButton
            {
                Text = "Mypal 68 Kur / Başlat",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallMypal.Click += (s, ev) => RunAsync("Mypal 68 Kurulumu", () =>
                BrowserInstaller.InstallMypal68(AppendLog, p => SetProgress(p)));
            RegisterActionButton(btnInstallMypal, true);
            cardMypal.Controls.Add(btnInstallMypal);

            var btnMypalReleases = new AeroButton
            {
                Text = "Mypal GitHub Sürümleri",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnMypalReleases.Click += (s, ev) => BrowserInstaller.OpenMypalDownloadPage();
            cardMypal.Controls.Add(btnMypalReleases);

            RecalculateCardLayout(cardMypal);
            flow.Controls.Add(cardMypal);
        }

        #endregion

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
                "Kontrol ediliyor...\r\nTüm modern yazılımların ve oyunların ihtiyaç duyduğu Visual C++ çalışma zamanı paketlerini sistem yeniden başlatması gerektirmeden sırayla sessiz parametrelerle (/passive /norestart) kurar.");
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
                Height = 132,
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

            _btnInstall7ZipSilent = new AeroButton
            {
                Text = "7-Zip Kur (/S Sessiz)",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnInstall7ZipSilent.Click += (s, ev) =>
            {
                bool assoc = _chk7ZipAssoc.Checked;
                RunAsync("7-Zip Kurulumu", () =>
                {
                    var st = ArchiveUtilityManager.Install7Zip(this, interactiveMode: false, associateExtensions: assoc, logger: AppendLog, progressCallback: p => SetProgress(p));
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
                PackageInstaller.OpenOfficialDownloadUrl(PackageCatalog.GetPackage("SEVENZIP_X86"), AppendLog);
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
                    var st = ImageViewerManager.InstallIrfanView(this, associateImages: assoc, launchAfterInstall: false, logger: AppendLog, progressCallback: p => SetProgress(p));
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
        }

        private class AsyncScanBundle
        {
            public RuntimeOrchestrator.RuntimeStatus Runtimes;
            public ExFatSupportInfo ExFat;
            public UpdateEvaluationInfo Ms17;
            public UpdateEvaluationInfo Msi45;
            public SevenZipStatusInfo SevenZip;
            public MediaComponentStatusInfo Lav;
            public MediaComponentStatusInfo OpenAl;
            public MediaComponentStatusInfo Xna;
            public IrfanViewStatusInfo Irfan;
            public string DsoalSummary;
            public bool IsTls12Configured;
            public bool IsPosReadyApplied;
        }

        private void StartRuntimeScanAsync()
        {
            if (Interlocked.CompareExchange(ref _isRuntimeScanning, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    PackageCatalog.ReloadCatalog();
                    var bundle = new AsyncScanBundle
                    {
                        Runtimes = RuntimeOrchestrator.ScanInstalledRuntimes(),
                        ExFat = FileSystemManager.EvaluateExFatStatus(),
                        Ms17 = SystemUpdateManager.EvaluateMs17_010Status(),
                        Msi45 = SystemUpdateManager.EvaluateWindowsInstaller45Status(),
                        SevenZip = ArchiveUtilityManager.Evaluate7ZipStatus(),
                        Lav = MediaRuntimeManager.EvaluateLavFiltersStatus(),
                        OpenAl = MediaRuntimeManager.EvaluateOpenALStatus(),
                        Xna = MediaRuntimeManager.EvaluateXnaFramework40Status(),
                        Irfan = ImageViewerManager.EvaluateIrfanViewStatus(),
                        DsoalSummary = GameAudioCompatManager.GetDsoalAvailabilitySummary(),
                        IsTls12Configured = CertManager.IsTLS12Configured(),
                        IsPosReadyApplied = CertManager.IsPosReadyApplied()
                    };
                    ApplyRuntimeScanResultToUi(bundle, null);
                }
                catch (Exception ex)
                {
                    ApplyRuntimeScanResultToUi(null, ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _isRuntimeScanning, 0);
                }
            });

            PopulateDnsAdaptersCombo();
        }

        private void ApplyRuntimeScanResultToUi(AsyncScanBundle bundle, Exception scanError)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<AsyncScanBundle, Exception>(ApplyRuntimeScanResultToUi), bundle, scanError);
                }
                catch { }
                return;
            }

            if (IsDisposed || Disposing)
                return;

            if (scanError != null || bundle == null || bundle.Runtimes == null)
            {
                if (_lblDxDesc != null && !_lblDxDesc.IsDisposed)
                {
                    _lblDxDesc.Text = "[UYARI] Durum belirlenemedi.\r\n'tools\\directx\\DXSETUP.exe' veya 'tools\\directx_jun2010_redist.exe' paketini sessizce (/silent) kurar.";
                }
                if (_lblVcDesc != null && !_lblVcDesc.IsDisposed)
                {
                    _lblVcDesc.Text = "[UYARI] Durum belirlenemedi.\r\nVisual C++ çalışma zamanı paketlerini (/passive /norestart) kurar.";
                }
                if (_lblNetDesc != null && !_lblNetDesc.IsDisposed)
                {
                    _lblNetDesc.Text = "[UYARI] Durum belirlenemedi.\r\nTemel .NET çalışma zamanlarını 'tools\\dotnetfx35.exe' ve 'tools\\dotNetFx40_Full_x86_x64.exe' üzerinden sessizce dağıtır.";
                }

                if (scanError != null)
                {
                    AppendLog($"[UYARI] Sistem bileşenleri taranırken hata oluştu: {scanError.Message}", LogLevel.Warning);
                }
            }
            else
            {
                var status = bundle.Runtimes;
                _runtimeStatus = status;

                if (_lblDxDesc != null && !_lblDxDesc.IsDisposed)
                {
                    string dxStatusText = status.IsDirectX9Installed
                        ? "[OK] DirectX 9.0c Haziran 2010 kütüphaneleri (d3dx9_43.dll) sistemde tespit edildi."
                        : "[EKSİK] DirectX 9.0c eksik görünüyor. Oyun ve multimedya uyumluluğu için kurulması önerilir.";
                    _lblDxDesc.Text = $"{dxStatusText}\r\n'tools\\directx\\DXSETUP.exe' veya 'tools\\directx_jun2010_redist.exe' paketini sessizce (/silent) kurar.";
                    _lblDxDesc.ForeColor = status.IsDirectX9Installed ? AeroTheme.SuccessDark : AeroTheme.TextMuted;
                }

                if (_lblVcDesc != null && !_lblVcDesc.IsDisposed)
                {
                    string vcStatus =
                        $"Mevcut Durum: 2005: {(status.IsVc2005Installed ? "[OK]" : "[EKSİK]")}, " +
                        $"2008: {(status.IsVc2008Installed ? "[OK]" : "[EKSİK]")}, " +
                        $"2010: {(status.IsVc2010Installed ? "[OK]" : "[EKSİK]")}, " +
                        $"2012: {(status.IsVc2012Installed ? "[OK]" : "[EKSİK]")}, " +
                        $"2013: {(status.IsVc2013Installed ? "[OK]" : "[EKSİK]")}, " +
                        $"2015-2019: {(status.IsVc2015_2019Installed ? "[OK]" : "[EKSİK]")}";
                    _lblVcDesc.Text = $"{vcStatus}\r\nTüm modern yazılımların ve oyunların ihtiyaç duyduğu Visual C++ çalışma zamanı paketlerini sistem yeniden başlatması gerektirmeden sırayla sessiz parametrelerle (/passive /norestart) kurar.";
                }

                if (_lblNetDesc != null && !_lblNetDesc.IsDisposed)
                {
                    string netStatus =
                        $".NET 3.5 Durumu: {(status.IsNet35Installed ? "[OK] Yüklü" : "[EKSİK]")} | " +
                        $".NET 4.0 Durumu: {(status.IsNet40Installed ? "[OK] Yüklü" : "[EKSİK]")}";
                    _lblNetDesc.Text = $"{netStatus}\r\nLegacyLeon ve modern C# araçlarının çalışması için gereken temel .NET çalışma zamanlarını 'tools\\dotnetfx35.exe' ve 'tools\\dotNetFx40_Full_x86_x64.exe' üzerinden sessizce dağıtır.";
                }

                // Tab 1 live TLS 1.2 & POSReady 2009 status
                if (_lblTlsDesc != null && !_lblTlsDesc.IsDisposed)
                {
                    string tlsBadge = bundle.IsTls12Configured ? "[ETKİN]" : "[PASİF]";
                    _lblTlsDesc.Text =
                        $"TLS 1.2 Durumu: {tlsBadge}\r\n" +
                        "Kayıt defteri yedeği alarak SCHANNEL protokol anahtarlarını yapılandırır; Windows ve Internet Explorer üzerinden TLS 1.1 / 1.2 bağlantılarını etkinleştirir. Tüm .NET Framework sürümleri için SchUseStrongCrypto anahtarını aktif eder.";
                    _lblTlsDesc.ForeColor = bundle.IsTls12Configured ? AeroTheme.SuccessDark : AeroTheme.TextMuted;
                }

                if (_lblPosDesc != null && !_lblPosDesc.IsDisposed)
                {
                    string posBadge = bundle.IsPosReadyApplied ? "[ETKİN]" : "[PASİF]";
                    if (_systemSpecs.IsPosReadySupportedOs)
                    {
                        _lblPosDesc.Text =
                            $"POSReady 2009 Durumu: {posBadge}\r\n" +
                            "HKLM\\SYSTEM\\WPA\\PosReady anahtarı ekleyerek 32-bit Windows XP SP3 sisteminizin Windows Embedded POSReady 2009 olarak tanınmasını sağlar. Bu sayede Nisan 2019'a kadar yayınlanan güvenlik yamaları alınabilir.";
                        _lblPosDesc.ForeColor = bundle.IsPosReadyApplied ? AeroTheme.SuccessDark : AeroTheme.TextMuted;
                    }
                    else
                    {
                        _lblPosDesc.Text =
                            $"HKLM\\SYSTEM\\WPA\\PosReady kaydı yalnızca 32-bit (x86) Windows XP SP3 sistemler için geçerlidir (Kayıt: {posBadge}).\r\n" +
                            $"[DEVRE DIŞI] Mevcut sistem ({_systemSpecs.OsName} {(_systemSpecs.Is64Bit ? "x64" : "x86")}) bu modül için uygun değildir.";
                        _lblPosDesc.ForeColor = AeroTheme.TextMuted;
                    }
                }

                // Tab 1 package evaluations
                if (bundle.ExFat != null && _lblExFatDesc != null && !_lblExFatDesc.IsDisposed)
                {
                    _lblExFatDesc.Text = bundle.ExFat.SummaryText;
                    UpdateButtonEligibility(_btnInstallExFat, bundle.ExFat.Status == PackageStatus.ReadyToInstall);
                }

                if (bundle.Ms17 != null && _lblMs17Desc != null && !_lblMs17Desc.IsDisposed)
                {
                    _lblMs17Desc.Text = bundle.Ms17.SummaryText;
                    UpdateButtonEligibility(_btnInstallMs17, bundle.Ms17.Status == PackageStatus.ReadyToInstall);
                }

                if (bundle.Msi45 != null && _lblMsi45Desc != null && !_lblMsi45Desc.IsDisposed)
                {
                    _lblMsi45Desc.Text = bundle.Msi45.SummaryText;
                    UpdateButtonEligibility(_btnInstallMsi45, bundle.Msi45.Status == PackageStatus.ReadyToInstall);
                }

                // Tab 3 package evaluations
                if (bundle.SevenZip != null && _lbl7ZipDesc != null && !_lbl7ZipDesc.IsDisposed)
                {
                    _lbl7ZipDesc.Text = bundle.SevenZip.SummaryText;
                    UpdateButtonEligibility(_btnInstall7ZipSilent, bundle.SevenZip.Status == PackageStatus.ReadyToInstall);
                }

                if (bundle.Lav != null && _lblLavDesc != null && !_lblLavDesc.IsDisposed)
                {
                    _lblLavDesc.Text = bundle.Lav.SummaryText;
                    UpdateButtonEligibility(_btnInstallLav, bundle.Lav.Status == PackageStatus.ReadyToInstall);
                    UpdateButtonEligibility(_btnUninstallLav, bundle.Lav.IsInstalled);
                }

                if (bundle.OpenAl != null && _lblOpenAlDesc != null && !_lblOpenAlDesc.IsDisposed)
                {
                    _lblOpenAlDesc.Text = bundle.OpenAl.SummaryText;
                    UpdateButtonEligibility(_btnInstallOpenAl, bundle.OpenAl.Status == PackageStatus.ReadyToInstall);
                }

                if (bundle.Xna != null && _lblXnaDesc != null && !_lblXnaDesc.IsDisposed)
                {
                    _lblXnaDesc.Text = bundle.Xna.SummaryText;
                    UpdateButtonEligibility(_btnInstallXna, bundle.Xna.Status == PackageStatus.ReadyToInstall);
                }

                if (bundle.Irfan != null && _lblIrfanDesc != null && !_lblIrfanDesc.IsDisposed)
                {
                    _lblIrfanDesc.Text = bundle.Irfan.SummaryText;
                    UpdateButtonEligibility(_btnInstallIrfan, bundle.Irfan.Status == PackageStatus.ReadyToInstall);
                }

                if (!string.IsNullOrEmpty(bundle.DsoalSummary) && _lblDsoalDesc != null && !_lblDsoalDesc.IsDisposed)
                {
                    _lblDsoalDesc.Text =
                        "XP döneminden kalan DirectSound3D ve EAX kullanan oyunlarda gelişmiş ses desteği sağlamayı amaçlar. Yalnızca seçilen oyun klasörüne uygulanır.\r\n" +
                        bundle.DsoalSummary;
                }
            }

            if (_flowTab1 != null && !_flowTab1.IsDisposed)
                UpdateFlowCardsLayout(_flowTab1);

            if (_flowTab3 != null && !_flowTab3.IsDisposed)
                UpdateFlowCardsLayout(_flowTab3);
        }

        #endregion

        #region Tab 4: Hardware & Extended Kernel (4. Donanım & Çekirdek)

        private void BuildTab4KernelTweaks(Panel parent)
        {
            var flow = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(flow);

            // Card 1: SATA AHCI / NVMe Driver Helper
            bool ahciPrepEligible = _systemSpecs.IsAhciPrepSupportedOs;
            string ahciDescText = _systemSpecs.IsWindowsXP
                ? "Windows XP'de yerleşik msahci.sys bulunmaz; mevcut denetleyici anahtarlarını yedekler ve hazırlar. BIOS'ta AHCI moduna geçmeden önce anakartınızın AHCI .inf sürücüsünü mutlaka kurmalısınız. Sürücü kurulumu ve BIOS mod değişikliği ayrı işlemlerdir."
                : (ahciPrepEligible
                    ? "BIOS üzerinde IDE modundan AHCI moduna geçmeden önce msahci/iaStorV servislerini yedekleyerek önyükleme sürücüsü (Start=0) olarak ayarlar ve özel .inf/.sys sürücülerini doğrular. Sürücü kurulumu ile BIOS mod değişikliği ayrı işlemlerdir."
                    : $"Kayıt defteri AHCI hazırlığı Windows XP ve Vista için tasarlanmıştır.\r\n[DEVRE DIŞI] Mevcut sistem ({_systemSpecs.OsName}) üzerinde otomatik servis değiştirme kapalıdır.");

            var cardAhci = new AeroCard
            {
                Width = cardWidth,
                Height = 120,
                Title = "SATA AHCI & NVMe Sürücü Enjektörü (0x0000007B Mavi Ekran Önleyici)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblAhciDesc = CreateCardDescriptionLabel(cardWidth, ahciDescText);
            cardAhci.Controls.Add(lblAhciDesc);

            var btnPrepAhci = new AeroButton
            {
                Text = ahciPrepEligible ? "AHCI Kayıt Defterini Hazırla" : "Yalnızca XP / Vista",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsSuccessVariant = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnPrepAhci.Click += (s, ev) => RunAsync("AHCI Hazırlığı", () =>
                KernelTweaks.PrepareAhciRegistry(AppendLog));
            RegisterActionButton(btnPrepAhci, ahciPrepEligible);
            cardAhci.Controls.Add(btnPrepAhci);

            var btnInjectInf = new AeroButton
            {
                Text = "Özel INF Sürücüsü Seç & Kur",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInjectInf.Click += (s, ev) =>
            {
                if (_isBusy)
                {
                    AppendLog("[UYARI] Halihazırda başka bir sistem işlemi yürütülüyor. Lütfen bitmesini bekleyin.", LogLevel.Warning);
                    return;
                }

                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Sürücü Bilgi Dosyası (*.inf)|*.inf|Tüm Dosyalar (*.*)|*.*";
                    ofd.Title = "Enjekte Edilecek Sürücü INF Dosyasını Seçin";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedInfPath = ofd.FileName;
                        RunAsync("INF Sürücü Kurulumu", () =>
                            KernelTweaks.InstallInfDriver(selectedInfPath, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnInjectInf, ahciPrepEligible);
            cardAhci.Controls.Add(btnInjectInf);

            RecalculateCardLayout(cardAhci);
            flow.Controls.Add(cardAhci);

            // Card 2: PAE 4GB+ RAM Limit Unlocker
            bool paeEligible = _systemSpecs.IsPaeSupportedOs;
            string paeDescText = paeEligible
                ? "32-bit (x86) Windows XP SP2/SP3 ve Vista SP1/SP2 sistemlerde Fiziksel Adres Uzantısı (PAE) önyükleme parametresini yedek alarak etkinleştirir. Not: Tek başına /PAE bayrağı 4 GB lisans sınırını kaldırmaz; 4 GB üzeri RAM için PatchPAE2 çekirdek yaması ve uyumlu sürücüler gerekir."
                : (_systemSpecs.Is64Bit
                    ? $"[DEVRE DIŞI] Mevcut sistem 64-bit ({_systemSpecs.OsName} x64) mimaridedir. 64-bit işletim sistemlerinde 4 GB RAM sınırı yoktur ve 32-bit PAE / PatchPAE2 yamaları kesinlikle uygulanamaz."
                    : $"[DEVRE DIŞI] PAE ve PatchPAE2 yalnızca 32-bit (x86) Windows XP SP2/SP3 ve Windows Vista SP1/SP2 sistemlerde desteklenir (Mevcut: {_systemSpecs.OsName} {_systemSpecs.ServicePack}).");

            var cardPae = new AeroCard
            {
                Width = cardWidth,
                Height = 120,
                Title = "PAE Önyükleme & 4GB+ RAM Aracı (Yalnızca 32-bit XP / Vista)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblPaeDesc = CreateCardDescriptionLabel(cardWidth, paeDescText);
            cardPae.Controls.Add(lblPaeDesc);

            var btnUnlockPae = new AeroButton
            {
                Text = paeEligible ? "PAE Önyükleme Bayrağını Aç" : (_systemSpecs.Is64Bit ? "64-Bit Sistemde Gereksiz" : "Desteklenmeyen OS"),
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnUnlockPae.Click += (s, ev) => RunAsync("PAE Önyükleme Yapılandırması", () =>
                KernelTweaks.UnlockPaeRamLimit(AppendLog));
            RegisterActionButton(btnUnlockPae, paeEligible);
            cardPae.Controls.Add(btnUnlockPae);

            var btnLaunchPatchPae = new AeroButton
            {
                Text = paeEligible ? "PatchPAE2 Kernel Aracını Başlat" : "PatchPAE2 Devre Dışı",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnLaunchPatchPae.Click += (s, ev) => RunAsync("PatchPAE2 Çekirdek Aracı", () =>
                KernelTweaks.LaunchPatchPaeTool(AppendLog));
            RegisterActionButton(btnLaunchPatchPae, _systemSpecs.IsPatchPaeSupportedOs);
            cardPae.Controls.Add(btnLaunchPatchPae);

            RecalculateCardLayout(cardPae);
            flow.Controls.Add(cardPae);

            // Card 3: Vista Extended Kernel
            bool vistaExkEligible = _systemSpecs.IsVistaSp2X64;
            string vistaExkDescText = vistaExkEligible
                ? "Windows Vista SP2 x64 üzerinde Windows 7/8/10 için derlenmiş modern 64-bit ve 32-bit uygulamaların çalıştırılabilmesini sağlayan win32ss Extended Kernel paketini doğrular ve kurar."
                : $"[DEVRE DIŞI] Windows Vista Extended Kernel yalnızca 64-bit Windows Vista SP2 (NT 6.0 SP2 x64) işletim sisteminde kullanılabilir.\r\nMevcut sisteminiz ({_systemSpecs.OsName} {_systemSpecs.ServicePack} {(_systemSpecs.Is64Bit ? "x64" : "x86")}) bu çekirdek yaması ile uyumsuzdur.";

            var cardVistaExk = new AeroCard
            {
                Width = cardWidth,
                Height = 108,
                Title = "Windows Vista Extended Kernel (Yalnızca Vista SP2 x64)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblVistaExkDesc = CreateCardDescriptionLabel(cardWidth, vistaExkDescText);
            cardVistaExk.Controls.Add(lblVistaExkDesc);

            var btnDeployVistaExk = new AeroButton
            {
                Text = vistaExkEligible ? "Extended Kernel Kurulumu" : "Yalnızca Vista SP2 x64",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnDeployVistaExk.Click += (s, ev) => RunAsync("Vista Extended Kernel Kurulumu", () =>
                KernelTweaks.DeployVistaExtendedKernel(AppendLog));
            RegisterActionButton(btnDeployVistaExk, vistaExkEligible);
            cardVistaExk.Controls.Add(btnDeployVistaExk);

            RecalculateCardLayout(cardVistaExk);
            flow.Controls.Add(cardVistaExk);

            // Card 4: Performance Tweaks
            bool perfEligible = _systemSpecs.IsLegacyTargetOs;
            string perfDescText = perfEligible
                ? "Eski HDD ve düşük işlemcili makinelerde kayıt defteri yedeği alarak diski yoran Indexing Service (cisvc) ve Error Reporting (ERSvc) servislerini kapatır. Menü gecikmesini (MenuShowDelay) 50ms yaparak arayüzü hızlandırır."
                : $"Eski sistem performans ayarları yalnızca Windows XP ve Windows Vista için tasarlanmıştır.\r\n[DEVRE DIŞI] Mevcut işletim sistemi ({_systemSpecs.OsName}) üzerinde devre dışıdır.";

            var cardTweaks = new AeroCard
            {
                Width = cardWidth,
                Height = 108,
                Title = "Eski Sistem Performans & Tepkisellik Ayarları",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblTweaksDesc = CreateCardDescriptionLabel(cardWidth, perfDescText);
            cardTweaks.Controls.Add(lblTweaksDesc);

            var btnApplyTweaks = new AeroButton
            {
                Text = perfEligible ? "Performans Ayarlarını Uygula" : "Yalnızca XP / Vista",
                Location = new Point(cardWidth - 244, 46),
                Size = new Size(230, 34),
                IsSuccessVariant = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnApplyTweaks.Click += (s, ev) => RunAsync("Performans İnce Ayarları", () =>
                KernelTweaks.ApplyPerformanceTweaks(AppendLog));
            RegisterActionButton(btnApplyTweaks, perfEligible);
            cardTweaks.Controls.Add(btnApplyTweaks);

            RecalculateCardLayout(cardTweaks);
            flow.Controls.Add(cardTweaks);
        }

        #endregion

        #region Tab 5: Visual Modernization (5. Görsel Modernizasyon)

        private void BuildTab5VisualModernization(Panel parent)
        {
            _flowTab5 = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(_flowTab5);

            // Card 1: ClearType & Font Smoothing Manager
            var cardCt = new AeroCard
            {
                Width = cardWidth,
                Height = 175,
                Title = "ClearType & Font Yumuşatma Yöneticisi (SystemParametersInfo)",
                Margin = new Padding(0, 0, 0, 8)
            };

            FontSmoothingState currentSmoothing = DisplayTweaks.GetCurrentState();
            _lblClearTypeDesc = CreateCardDescriptionLabel(
                cardWidth,
                $"Mevcut Durum: {currentSmoothing.ModeDisplayName}\r\n" +
                "LCD/LED ekranlarda metin okunabilirliğini artırmak için Windows yerel SystemParametersInfo (FE_FONTSMOOTHINGCLEARTYPE / STANDARD) API'sini kullanır. Değişiklik öncesinde mevcut ayarlar yedeklenir.",
                hasRightButtons: false);
            cardCt.Controls.Add(_lblClearTypeDesc);

            // Row 1 ClearType Action Buttons
            var btnEnableCt = new AeroButton
            {
                Text = "ClearType Etkinleştir",
                Location = new Point(16, 100),
                Size = new Size(180, 30),
                IsPrimary = true
            };
            btnEnableCt.Click += (s, ev) => RunAsync("ClearType Etkinleştirme", () =>
            {
                bool ok = DisplayTweaks.EnableClearType(this, AppendLog);
                RefreshClearTypeLabelOnUi();
                return ok;
            });
            RegisterActionButton(btnEnableCt, true);
            cardCt.Controls.Add(btnEnableCt);

            var btnStandardSmooth = new AeroButton
            {
                Text = "Standart Font Yumuşatma",
                Location = new Point(202, 100),
                Size = new Size(190, 30),
                IsPrimary = false
            };
            btnStandardSmooth.Click += (s, ev) => RunAsync("Standart Font Yumuşatma", () =>
            {
                bool ok = DisplayTweaks.EnableStandardSmoothing(this, AppendLog);
                RefreshClearTypeLabelOnUi();
                return ok;
            });
            RegisterActionButton(btnStandardSmooth, true);
            cardCt.Controls.Add(btnStandardSmooth);

            // Row 2 ClearType Action Buttons
            var btnDisableSmooth = new AeroButton
            {
                Text = "Font Yumuşatmayı Kapat",
                Location = new Point(16, 134),
                Size = new Size(180, 30),
                IsPrimary = false
            };
            btnDisableSmooth.Click += (s, ev) => RunAsync("Font Yumuşatmayı Kapatma", () =>
            {
                bool ok = DisplayTweaks.DisableFontSmoothing(this, AppendLog);
                RefreshClearTypeLabelOnUi();
                return ok;
            });
            RegisterActionButton(btnDisableSmooth, true);
            cardCt.Controls.Add(btnDisableSmooth);

            var btnRestoreSmooth = new AeroButton
            {
                Text = "Önceki Ayarları Geri Yükle",
                Location = new Point(202, 134),
                Size = new Size(190, 30),
                IsSuccessVariant = true
            };
            btnRestoreSmooth.Click += (s, ev) => RunAsync("Font Yumuşatma Ayarlarını Geri Yükleme", () =>
            {
                bool ok = DisplayTweaks.RestorePreviousSettings(this, AppendLog);
                RefreshClearTypeLabelOnUi();
                return ok;
            });
            RegisterActionButton(btnRestoreSmooth, true);
            cardCt.Controls.Add(btnRestoreSmooth);

            RecalculateCardLayout(cardCt);
            _flowTab5.Controls.Add(cardCt);

            // Card 2: Microsoft Classic Theme Manager (Windows XP Only)
            bool xpThemeEligible = _systemSpecs.IsWindowsXP;
            string themeDescText = xpThemeEligible
                ? "Kullanıcı tarafından seçilen yerel Windows XP görsel stil klasörlerini (.theme / .msstyles) doğrular ve '%WINDIR%\\Resources\\Themes' altına yedekli olarak kurar.\r\n" +
                  "Not: Royale (Media Center) ve Embedded resmi Microsoft temalarıdır; Royale Noir ise resmi olmayan/sızdırılmış topluluk temasıdır. uxtheme.dll ASLA değiştirilmez veya yamalanmaz."
                : $"[DEVRE DIŞI] Windows XP Klasik Tema Yöneticisi (.msstyles) yalnızca Windows XP için geçerlidir (Mevcut: {_systemSpecs.OsName}). Windows Vista kendi Aero görsel stil mimarisini kullanır.";

            var cardTheme = new AeroCard
            {
                Width = cardWidth,
                Height = 126,
                Title = "Windows XP Klasik Tema Yöneticisi (Royale / Embedded / Yerel .theme İçe Aktarımı)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblThemeDesc = CreateCardDescriptionLabel(cardWidth, themeDescText);
            cardTheme.Controls.Add(lblThemeDesc);

            var btnImportTheme = new AeroButton
            {
                Text = xpThemeEligible ? "Tema Klasörü Seç & Kur" : "Yalnızca Windows XP",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnImportTheme.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "İçerisinde .theme ve .msstyles bulunan çıkartılmış Windows XP tema klasörünü seçin:";
                    fbd.SelectedPath = Path.Combine(ProcessRunner.ToolsDirectory, "themes");
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        string selectedDir = fbd.SelectedPath;
                        RunAsync("Windows XP Tema Kurulumu", () =>
                            ThemeManager.ImportAndActivateXpTheme(this, selectedDir, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnImportTheme, xpThemeEligible);
            cardTheme.Controls.Add(btnImportTheme);

            var btnRestoreTheme = new AeroButton
            {
                Text = "Son Temayı Geri Al",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRestoreTheme.Click += (s, ev) => RunAsync("Tema Geri Alma", () =>
                ThemeManager.RestoreLastImportedTheme(this, AppendLog));
            RegisterActionButton(btnRestoreTheme, xpThemeEligible);
            cardTheme.Controls.Add(btnRestoreTheme);

            RecalculateCardLayout(cardTheme);
            _flowTab5.Controls.Add(cardTheme);

            // Card 3: Optional Font Importer
            var cardFont = new AeroCard
            {
                Width = cardWidth,
                Height = 124,
                Title = "İsteğe Bağlı Font İçe Aktarıcı (.TTF / .OTF — Lisans ve Sistem Korumalı)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblFontDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kullanım lisansına sahip olduğunuz TrueType (.ttf) veya OpenType (.otf) font dosyalarını doğrulayarak '%WINDIR%\\Fonts' dizinine kurar. " +
                "Korumalı sistem fontlarının (Tahoma, Microsoft Sans Serif vb.) üzerine yazılması kesinlikle engellenir.");
            cardFont.Controls.Add(lblFontDesc);

            var btnImportFonts = new AeroButton
            {
                Text = "Font Dosyası Seç & Yükle",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnImportFonts.Click += (s, ev) =>
            {
                if (_isBusy) return;
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Font Dosyaları (*.ttf;*.otf;*.ttc)|*.ttf;*.otf;*.ttc";
                    ofd.Title = "Yüklenecek Lisanslı Font Dosyalarını Seçin";
                    ofd.Multiselect = true;
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        string[] selectedFonts = ofd.FileNames;
                        RunAsync("İsteğe Bağlı Font Kurulumu", () =>
                            ThemeManager.ImportUserFonts(this, selectedFonts, AppendLog));
                    }
                }
            };
            RegisterActionButton(btnImportFonts, true);
            cardFont.Controls.Add(btnImportFonts);

            var btnRollbackFonts = new AeroButton
            {
                Text = "Son İçe Aktarılan Fontları Kaldır",
                Location = new Point(cardWidth - 244, 76),
                Size = new Size(230, 28),
                IsPrimary = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRollbackFonts.Click += (s, ev) => RunAsync("Font Kurulumunu Geri Alma", () =>
                ThemeManager.RollbackImportedFonts(this, AppendLog));
            RegisterActionButton(btnRollbackFonts, true);
            cardFont.Controls.Add(btnRollbackFonts);

            RecalculateCardLayout(cardFont);
            _flowTab5.Controls.Add(cardFont);
        }

        private void RefreshClearTypeLabelOnUi()
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (_lblClearTypeDesc != null && !_lblClearTypeDesc.IsDisposed)
                    {
                        FontSmoothingState st = DisplayTweaks.GetCurrentState();
                        _lblClearTypeDesc.Text =
                            $"Mevcut Durum: {st.ModeDisplayName}\r\n" +
                            "LCD/LED ekranlarda metin okunabilirliğini artırmak için Windows yerel SystemParametersInfo (FE_FONTSMOOTHINGCLEARTYPE / STANDARD) API'sini kullanır. Değişiklik öncesinde mevcut ayarlar yedeklenir.";
                        UpdateFlowCardsLayout(_flowTab5);
                    }
                }));
            }
            catch { }
        }

        #endregion

        #region Async Runner & Progress Helper

        private void RunAsync(string taskName, Action taskAction)
        {
            RunAsync(taskName, () =>
            {
                taskAction();
                return true;
            });
        }

        private void RunAsync(string taskName, Func<bool> taskFunc)
        {
            if (_isBusy)
            {
                AppendLog($"[UYARI] Halihazırda başka bir sistem işlemi yürütülüyor. Lütfen mevcut işlemin bitmesini bekleyin: {taskName}", LogLevel.Warning);
                return;
            }

            _isBusy = true;
            SetActionButtonsBusyState(true);
            SetProgress(15);
            AppendLog($"[BAŞLATILDI] '{taskName}' işlemi yürütülüyor...", LogLevel.Info);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool succeeded = false;
                Exception caughtException = null;

                try
                {
                    succeeded = taskFunc != null && taskFunc();
                }
                catch (Exception ex)
                {
                    caughtException = ex;
                    succeeded = false;
                }
                finally
                {
                    CompleteOperationOnUiThread(taskName, succeeded, caughtException);
                }
            });
        }

        private void CompleteOperationOnUiThread(string taskName, bool succeeded, Exception error)
        {
            if (IsDisposed || Disposing)
            {
                _isBusy = false;
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<string, bool, Exception>(CompleteOperationOnUiThread), taskName, succeeded, error);
                }
                catch
                {
                    _isBusy = false;
                }
                return;
            }

            try
            {
                if (error != null)
                {
                    AppendLog($"[HATA] '{taskName}' çalıştırılırken beklenmeyen istisna oluştu: {error.Message}", LogLevel.Error);
                }
                else if (succeeded)
                {
                    AppendLog($"[TAMAMLANDI] '{taskName}' işlemi başarıyla sonuçlandı.", LogLevel.Success);
                }
                else
                {
                    AppendLog($"[SONUÇ] '{taskName}' işlemi tamamlanamadı veya önkoşullar sağlanmadı.", LogLevel.Warning);
                }
            }
            finally
            {
                if (progressBar != null && !progressBar.IsDisposed)
                {
                    progressBar.Value = 0;
                }
                _isBusy = false;
                SetActionButtonsBusyState(false);
            }
        }

        private void SetProgress(int value)
        {
            if (IsDisposed || Disposing || progressBar == null || progressBar.IsDisposed)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<int>(SetProgress), value);
                }
                catch { }
                return;
            }

            if (!_isBusy && value > 0)
                return;

            progressBar.Value = Math.Max(0, Math.Min(100, value));
        }

        #endregion

        #region Activity Log Utilities

        public void AppendLog(string message, LogLevel level)
        {
            if (IsDisposed || Disposing || rtbLog == null || rtbLog.IsDisposed)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<string, LogLevel>(AppendLog), message, level);
                }
                catch { }
                return;
            }

            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            string prefix;
            Color prefixColor;

            switch (level)
            {
                case LogLevel.Success:
                    prefix = "[BAŞARILI]";
                    prefixColor = AeroTheme.SuccessAccent;
                    break;
                case LogLevel.Warning:
                    prefix = "[UYARI]";
                    prefixColor = AeroTheme.WarningAccent;
                    break;
                case LogLevel.Error:
                    prefix = "[HATA]";
                    prefixColor = AeroTheme.DangerAccent;
                    break;
                case LogLevel.Info:
                default:
                    prefix = "[BİLGİ]";
                    prefixColor = Color.FromArgb(56, 189, 248);
                    break;
            }

            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;

            // Timestamp in light muted blue
            rtbLog.SelectionColor = Color.FromArgb(148, 163, 184);
            rtbLog.AppendText($"[{timestamp}] ");

            // Prefix tag with level color
            rtbLog.SelectionColor = prefixColor;
            rtbLog.AppendText($"{prefix} ");

            // Message content
            rtbLog.SelectionColor = Color.FromArgb(241, 245, 249);
            rtbLog.AppendText(message + Environment.NewLine);

            rtbLog.ScrollToCaret();
        }

        private void btnClearLog_Click(object sender, EventArgs e)
        {
            rtbLog.Clear();
            AppendLog("Aktivite günlüğü temizlendi.", LogLevel.Info);
        }

        private void btnCopyLog_Click(object sender, EventArgs e)
        {
            CopyActivityLogToClipboard();
        }

        private bool CopyActivityLogToClipboard()
        {
            if (IsDisposed || Disposing || rtbLog == null || rtbLog.IsDisposed)
                return false;

            if (InvokeRequired)
            {
                try
                {
                    return (bool)Invoke(new Func<bool>(CopyActivityLogToClipboard));
                }
                catch (Exception ex)
                {
                    AppendLog($"Pano işlemi UI iş parçacığına yönlendirilemedi: {ex.Message}", LogLevel.Warning);
                    return false;
                }
            }

            string logText = rtbLog.Text;
            if (string.IsNullOrEmpty(logText))
            {
                AppendLog("Panoya kopyalanacak günlük metni bulunmuyor.", LogLevel.Warning);
                return false;
            }

            try
            {
                Clipboard.SetText(logText, TextDataFormat.UnicodeText);
                AppendLog("Günlük panoya kopyalandı.", LogLevel.Success);
                return true;
            }
            catch (System.Runtime.InteropServices.ExternalException ex)
            {
                AppendLog($"Pano şu anda başka bir işlem tarafından kilitli olduğundan günlük kopyalanamadı (Hata: 0x{ex.ErrorCode:X8} - {ex.Message}).", LogLevel.Warning);
                return false;
            }
            catch (Exception ex)
            {
                AppendLog($"Günlük panoya kopyalanırken hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private void btnOpenToolsFolder_Click(object sender, EventArgs e)
        {
            string toolsDir = ProcessRunner.ToolsDirectory;
            try
            {
                if (!Directory.Exists(toolsDir))
                {
                    Directory.CreateDirectory(toolsDir);
                }

                string fullToolsPath = Path.GetFullPath(toolsDir);
                var psi = new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + fullToolsPath + "\"",
                    UseShellExecute = true
                };
                Process.Start(psi);
                AppendLog($"'tools' klasörü açıldı: {fullToolsPath}", LogLevel.Info);
            }
            catch (Exception ex)
            {
                AppendLog($"'tools' klasörü açılamadı ({toolsDir}): {ex.Message}", LogLevel.Error);
            }
        }

        #endregion
    }
}
