using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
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
        private bool _isLogCollapsed = false;
        private float _dpiScale = 1.0f;
        private readonly HashSet<Control> _dpiScaledButtons = new HashSet<Control>();

        // Baseline OS/Architecture/Package eligibility per action button
        private readonly Dictionary<Button, bool> _actionButtonEligibility = new Dictionary<Button, bool>();
        private readonly Dictionary<Control, int> _controlBaseTops = new Dictionary<Control, int>();

        // Tab 1 dynamic status UI references
        private FlowLayoutPanel _flowTab1;
        private Label _lblClockDesc;
        private TextBox _txtNtpServer;
        private Label _lblTlsDesc;
        private Label _lblSha2Desc;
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
        private CheckBox _chk7ZipInteractive;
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
        private Label _lblSumatraDesc;
        private Label _lblDsoalDesc;
        private Label _lblCncDdrawDesc;

        // Tab 4 read-only PCI missing-driver inspector & Vista usability UI references
        private FlowLayoutPanel _flowTab4;
        private Label _lblPciInspectorDesc;
        private TextBox _txtMissingPciDevices;
        private Label _lblVistaTweaksDesc;
        private AeroButton _btnToggleSysMain;
        private AeroButton _btnToggleWSearch;
        private AeroButton _btnToggleSidebar;
        private VistaUsabilityStatusInfo _vistaUsabilityState;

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

            AppendLog("LegacyLeon v1.2.3 başlatıldı. Windows XP / Vista Hazırlık ve Modernizasyon Paketi Hazır.", LogLevel.Success);
            AppendLog($"Algılanan Sistem: {_systemSpecs.OsName} ({_systemSpecs.ServicePack}) [{(_systemSpecs.Is64Bit ? "x64" : "x86")}], RAM: {_systemSpecs.TotalRamGB:N1} GB, Çekirdek: {_systemSpecs.CpuCores}", LogLevel.Info);

            ClockStatusInfo initialClock = SystemTimeManager.EvaluateClockStatus();
            if (initialClock.IsSevereClockSkewSuspected)
            {
                AppendLog(initialClock.SummaryText, LogLevel.Warning);
            }
        }

        private int ScalePx(int px96)
        {
            return (int)Math.Round(px96 * _dpiScale);
        }

        private void SetupWindowStyle()
        {
            using (Graphics g = CreateGraphics())
            {
                _dpiScale = Math.Max(1.0f, Math.Min(2.0f, g.DpiX / 96f));
            }

            BackColor = AeroTheme.BgGradientTop;
            Font = AeroTheme.GetSafeFont(9f);

            // Apply XP-safe cached fallback fonts to Designer-initialized controls
            lblTitle.Font = AeroTheme.GetSafeFont(15.75f, FontStyle.Bold);
            lblSubtitle.Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Regular);
            lblOsBadge.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            lblAdminBadge.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            tabStrip.Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold);
            btnRefreshScan.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnHashManifest.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnExportReport.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            progressBar.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            lblLogHeader.Font = AeroTheme.GetSafeFont(9f, FontStyle.Bold);
            btnToggleLog.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnOpenToolsFolder.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
            btnSaveLog.Font = AeroTheme.GetSafeFont(8.25f, FontStyle.Bold);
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

            using (var brush = new LinearGradientBrush(
                rect,
                AeroTheme.HeaderAccentDark,
                AeroTheme.HeaderAccentLight,
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(brush, rect);
            }

            AeroTheme.DrawGlossyHighlight(g, rect, 0, 80, 10);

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
            string buildTag = _systemSpecs.IsWindowsVista && _systemSpecs.OsVersion != null
                ? $" (Build {_systemSpecs.OsVersion.Build})"
                : string.Empty;
            lblOsBadge.Text = $"[OS] {_systemSpecs.OsName} {bitness}{buildTag}";
        }

        #region Responsive Layout & Dynamic Card Sizing

        private int GetResponsiveCardWidth(FlowLayoutPanel flow)
        {
            if (flow == null || flow.IsDisposed)
                return 560;

            int clientW = flow.ClientSize.Width;
            if (clientW <= 0)
                return 560;

            int scrollReserve = flow.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + ScalePx(8) : ScalePx(25);
            return Math.Max(ScalePx(540), clientW - scrollReserve);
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

        private void UpdateVisibleTabLayout()
        {
            if (_tabPages == null || tabStrip == null)
                return;

            int idx = tabStrip.SelectedIndex;
            if (idx >= 0 && idx < _tabPages.Length && _tabPages[idx] != null && _tabPages[idx].Controls.Count > 0)
            {
                if (_tabPages[idx].Controls[0] is FlowLayoutPanel flow)
                {
                    UpdateFlowCardsLayout(flow);
                }
            }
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

            int minControlsBottom = ScalePx(96);
            bool hasRightColumnButtons = false;
            int rightButtonsMaxBottom = 0;
            int rightButtonReserve = ScalePx(268);

            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is Button btn && (btn.Anchor & AnchorStyles.Right) == AnchorStyles.Right)
                {
                    if (_dpiScale > 1.01f && !_dpiScaledButtons.Contains(btn))
                    {
                        _dpiScaledButtons.Add(btn);
                        int newW = ScalePx(btn.Width);
                        int newH = ScalePx(btn.Height);
                        int rightGap = Math.Max(ScalePx(14), card.Width - btn.Right);
                        btn.Size = new Size(newW, newH);
                        btn.Left = Math.Max(ScalePx(16), card.Width - rightGap - newW);
                    }

                    hasRightColumnButtons = true;
                    if (btn.Bottom > rightButtonsMaxBottom)
                    {
                        rightButtonsMaxBottom = btn.Bottom;
                    }
                    int neededReserve = (card.Width - btn.Left) + ScalePx(12);
                    if (neededReserve > rightButtonReserve)
                    {
                        rightButtonReserve = neededReserve;
                    }
                }
            }

            int requiredDescBottom = ScalePx(96);
            int lastDescLabelBottom = ScalePx(40);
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

                    int rightMargin = isFullWidth ? ScalePx(32) : rightButtonReserve;
                    int availableTextWidth = Math.Max(ScalePx(220), card.Width - rightMargin);
                    if (lbl.Width != availableTextWidth)
                    {
                        lbl.Width = availableTextWidth;
                    }

                    Size measured = TextRenderer.MeasureText(
                        lbl.Text ?? string.Empty,
                        lbl.Font ?? Font,
                        new Size(availableTextWidth, int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

                    int targetLabelHeight = Math.Max(ScalePx(42), measured.Height + 6);
                    if (lbl.Height != targetLabelHeight)
                    {
                        lbl.Height = targetLabelHeight;
                    }

                    lastDescLabelBottom = lbl.Bottom;
                    int descBottom = lbl.Bottom + ScalePx(14);
                    if (descBottom > requiredDescBottom)
                        requiredDescBottom = descBottom;
                }
            }

            // Stack CheckBox controls sequentially below the description label (idempotent, top-left anchored)
            int nextChkTop = lastDescLabelBottom + 6;
            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is CheckBox chk)
                {
                    if (chk.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                    {
                        chk.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    }

                    if (chk.Top != nextChkTop)
                    {
                        chk.Top = nextChkTop;
                    }

                    int rightReserve = (hasRightColumnButtons && nextChkTop < rightButtonsMaxBottom + 6) ? rightButtonReserve : ScalePx(36);
                    int targetChkWidth = Math.Max(ScalePx(220), card.Width - rightReserve);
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

                    nextChkTop = chk.Bottom + 4;
                }
            }

            // For full-width description cards (e.g., Clock, DNS & ClearType), shift lower rows if wrapped description grows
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

            tabStrip.AddTab("1. İlk Yardım & Ağ");
            tabStrip.AddTab("2. Web Tarayıcıları");
            tabStrip.AddTab("3. Kütüphaneler & Multimedya");
            tabStrip.AddTab("4. Donanım & Çekirdek");
            tabStrip.AddTab("5. Görsel Modernizasyon");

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
            UpdateVisibleTabLayout();
        }

        #region Async System & Manifest Scan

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
            public string SumatraSummary;
            public string DsoalSummary;
            public string CncDdrawSummary;
            public Tls12StatusInfo Tls12Status;
            public Sha2CodeSigningStatusInfo Sha2Status;
            public List<PciMissingDeviceInfo> MissingPciDevices;
            public VistaUsabilityStatusInfo VistaUsability;
            public bool IsPosReadyApplied;
            public ClockStatusInfo ClockStatus;
        }

        private void StartRuntimeScanAsync()
        {
            if (Interlocked.CompareExchange(ref _isRuntimeScanning, 1, 0) != 0)
                return;

            if (!_isBusy)
            {
                SetProgressStatus("Sistem ve paketler taranıyor...", 0);
            }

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
                        SumatraSummary = ImageViewerManager.GetSumatraPdfAvailabilitySummary(),
                        DsoalSummary = GameAudioCompatManager.GetDsoalAvailabilitySummary(),
                        CncDdrawSummary = GameGraphicsCompatManager.GetCncDdrawAvailabilitySummary(),
                        Tls12Status = CertManager.EvaluateTls12Status(),
                        Sha2Status = CertManager.EvaluateSha2CodeSigningStatus(),
                        MissingPciDevices = KernelTweaks.ScanMissingPciDrivers(),
                        VistaUsability = KernelTweaks.InspectVistaUsabilityState(),
                        IsPosReadyApplied = CertManager.IsPosReadyApplied(),
                        ClockStatus = SystemTimeManager.EvaluateClockStatus()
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

                if (bundle.ClockStatus != null && _lblClockDesc != null && !_lblClockDesc.IsDisposed)
                {
                    _lblClockDesc.Text = bundle.ClockStatus.SummaryText;
                    _lblClockDesc.ForeColor = bundle.ClockStatus.IsSevereClockSkewSuspected
                        ? Color.FromArgb(180, 83, 9)
                        : AeroTheme.SuccessDark;
                }

                if (_lblDxDesc != null && !_lblDxDesc.IsDisposed)
                {
                    string dxStatusText;
                    if (_systemSpecs.Is64Bit)
                    {
                        dxStatusText = status.IsDirectX9Installed
                            ? "[OK] DirectX 9.0c Haziran 2010 kütüphaneleri (System32 + SysWOW64 d3dx9_43.dll) sistemde tespit edildi."
                            : $"[EKSİK] DirectX 9.0c eksik (System32 veya SysWOW64 x86 eksik; SysWOW64: {(status.IsDirectX9Wow64Installed ? "OK" : "EKSİK")}). Oyun uyumluluğu için kurulması önerilir.";
                    }
                    else
                    {
                        dxStatusText = status.IsDirectX9Installed
                            ? "[OK] DirectX 9.0c Haziran 2010 kütüphaneleri (d3dx9_43.dll) sistemde tespit edildi."
                            : "[EKSİK] DirectX 9.0c eksik görünüyor. Oyun ve multimedya uyumluluğu için kurulması önerilir.";
                    }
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

                // Tab 1 live TLS 1.2 (SCHANNEL + KB4019276 / schannel.dll) & POSReady 2009 status
                if (bundle.Tls12Status != null && _lblTlsDesc != null && !_lblTlsDesc.IsDisposed)
                {
                    _lblTlsDesc.Text =
                        $"{bundle.Tls12Status.DetailSummary}\r\n" +
                        "Kayıt defteri yedeği alarak SCHANNEL TLS 1.1 / 1.2 ve .NET SchUseStrongCrypto anahtarlarını yazar.";
                    if (bundle.Tls12Status.State == Tls12SupportState.Enabled)
                    {
                        _lblTlsDesc.ForeColor = AeroTheme.SuccessDark;
                    }
                    else if (bundle.Tls12Status.State == Tls12SupportState.PartialUpdateMissing)
                    {
                        _lblTlsDesc.ForeColor = Color.FromArgb(180, 83, 9);
                    }
                    else
                    {
                        _lblTlsDesc.ForeColor = AeroTheme.TextMuted;
                    }
                }

                if (bundle.Sha2Status != null && _lblSha2Desc != null && !_lblSha2Desc.IsDisposed)
                {
                    _lblSha2Desc.Text = bundle.Sha2Status.DetailSummary;
                    _lblSha2Desc.ForeColor = bundle.Sha2Status.IsReady
                        ? AeroTheme.SuccessDark
                        : Color.FromArgb(180, 83, 9);
                }

                if (bundle.MissingPciDevices != null)
                {
                    ApplyMissingPciDevicesToUi(bundle.MissingPciDevices);
                }

                if (bundle.VistaUsability != null)
                {
                    ApplyVistaUsabilityToUi(bundle.VistaUsability);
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

                if (!string.IsNullOrEmpty(bundle.SumatraSummary) && _lblSumatraDesc != null && !_lblSumatraDesc.IsDisposed)
                {
                    _lblSumatraDesc.Text = bundle.SumatraSummary;
                }

                if (!string.IsNullOrEmpty(bundle.DsoalSummary) && _lblDsoalDesc != null && !_lblDsoalDesc.IsDisposed)
                {
                    _lblDsoalDesc.Text =
                        "XP döneminden kalan DirectSound3D ve EAX kullanan oyunlarda gelişmiş ses desteği sağlamayı amaçlar. Yalnızca seçilen oyun klasörüne uygulanır.\r\n" +
                        bundle.DsoalSummary;
                }

                if (!string.IsNullOrEmpty(bundle.CncDdrawSummary) && _lblCncDdrawDesc != null && !_lblCncDdrawDesc.IsDisposed)
                {
                    _lblCncDdrawDesc.Text = bundle.CncDdrawSummary;
                }
            }

            if (_flowTab1 != null && !_flowTab1.IsDisposed)
                UpdateFlowCardsLayout(_flowTab1);

            if (_flowTab3 != null && !_flowTab3.IsDisposed)
                UpdateFlowCardsLayout(_flowTab3);

            if (_flowTab4 != null && !_flowTab4.IsDisposed)
                UpdateFlowCardsLayout(_flowTab4);

            if (!_isBusy)
            {
                SetProgressStatus("Hazır", 0);
            }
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
            SetProgressStatus($"Çalışıyor: {taskName}...", 0);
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
                    progressBar.StatusText = "Hazır";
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

        private void SetProgressStatus(string statusText, int value)
        {
            if (IsDisposed || Disposing || progressBar == null || progressBar.IsDisposed)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<string, int>(SetProgressStatus), statusText, value);
                }
                catch { }
                return;
            }

            progressBar.StatusText = statusText ?? string.Empty;
            progressBar.Value = Math.Max(0, Math.Min(100, value));
        }

        #endregion

        #region Utility Bar & Activity Log Handlers

        private void btnRefreshScan_Click(object sender, EventArgs e)
        {
            if (_isBusy)
            {
                AppendLog("[UYARI] Kritik bir işlem devam ederken yeniden tarama başlatılamaz.", LogLevel.Warning);
                return;
            }

            AppendLog("[YENİLE] 'tools\\' klasörü, Packages.xml ve sistem durumları yeniden taranıyor...", LogLevel.Info);
            StartRuntimeScanAsync();
        }

        private void btnHashManifest_Click(object sender, EventArgs e)
        {
            PackageInstaller.ShowHashApprovalDialog(this, AppendLog, StartRuntimeScanAsync);
        }

        private void btnExportReport_Click(object sender, EventArgs e)
        {
            SystemReportExporter.ShowExportReportDialog(this, AppendLog);
        }

        private void btnToggleLog_Click(object sender, EventArgs e)
        {
            _isLogCollapsed = !_isLogCollapsed;
            if (_isLogCollapsed)
            {
                rtbLog.Visible = false;
                pnlBottom.Height = 56;
                btnToggleLog.Text = "[GENİŞLET]";
            }
            else
            {
                rtbLog.Visible = true;
                pnlBottom.Height = 184;
                btnToggleLog.Text = "[DARALT]";
            }
            UpdateVisibleTabLayout();
        }

        private void btnSaveLog_Click(object sender, EventArgs e)
        {
            string logText = rtbLog.Text;
            if (string.IsNullOrEmpty(logText))
            {
                AppendLog("Kaydedilecek günlük metni bulunmuyor.", LogLevel.Warning);
                return;
            }

            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "Aktivite Günlüğünü Kaydet";
                sfd.Filter = "Log Dosyası (*.log)|*.log|Metin Dosyası (*.txt)|*.txt";
                sfd.FileName = $"LegacyLeon_Log_{DateTime.Now:yyyyMMdd_HHmmss}.log";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        File.WriteAllText(sfd.FileName, logText, Encoding.UTF8);
                        AppendLog($"Günlük kaydedildi: '{sfd.FileName}'", LogLevel.Success);
                    }
                    catch (Exception ex)
                    {
                        AppendLog($"Günlük kaydedilemedi: {ex.Message}", LogLevel.Error);
                    }
                }
            }
        }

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

            rtbLog.SelectionColor = Color.FromArgb(148, 163, 184);
            rtbLog.AppendText($"[{timestamp}] ");

            rtbLog.SelectionColor = prefixColor;
            rtbLog.AppendText($"{prefix} ");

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
