using System.Drawing;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;
using LegacyLeon.Theme;

namespace LegacyLeon
{
    public partial class MainForm
    {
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
                $"Sistem Donanımı: {_systemSpecs.TotalRamGB:N1} GB RAM | {_systemSpecs.CpuCores} CPU Çekirdeği | Mimari: {(_systemSpecs.Is64Bit ? "64-bit (x64)" : "32-bit (x86)")} | SSE2: {(_systemSpecs.SupportsSse2 ? "Destekleniyor" : "YOK (Yalnızca SSE1)")}\r\n" +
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

            string supermiumDescText = _systemSpecs.SupportsSse2
                ? "Windows XP ve Vista'ya uyarlanan Chromium tabanlı modern tarayıcı. Güncel web sitelerinin, HTML5 videoların ve eklentilerin büyük çoğunluğuyla uyumluluk sağlar (donanım ve DRM sınırlarına bağlı olarak bazı ağır özellikler farklılık gösterebilir. Önerilen: >= 1.5 GB RAM ve SSE2)."
                : "[UYARI — SSE2 YOK] İşlemcinizde SSE2 komut seti bulunamadı (ör. Pentium III / Athlon XP). Supermium SSE2 gerektirdiği için bu sistemde açılışta çöker; aşağıdaki Mypal 78 (-sse) sürümünü kullanın.";

            var lblSupermiumDesc = CreateCardDescriptionLabel(
                cardWidth,
                supermiumDescText,
                customColor: _systemSpecs.SupportsSse2 ? (Color?)null : Color.FromArgb(180, 83, 9));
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

            // Card 3: Mypal 78 / 68
            var cardMypal = new AeroCard
            {
                Width = cardWidth,
                Height = 116,
                Title = "Mypal 78 / 68 (Quantum Gecko Motoru — Düşük Donanım & Non-SSE2 Dostu)",
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblMypalDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Eski ve düşük donanımlı sistemler (512 MB - 1.5 GB RAM, tek çekirdekli işlemciler ve SSE2 olmayan Pentium III / Athlon XP için 'win32-sse' paketi) için hafif tarayıcı. Taşınabilir 'mypal.exe' bağımsız başlatılır, arayüzü kilitlemez.");
            cardMypal.Controls.Add(lblMypalDesc);

            var btnInstallMypal = new AeroButton
            {
                Text = "Mypal Kur / Başlat",
                Location = new Point(cardWidth - 244, 40),
                Size = new Size(230, 32),
                IsPrimary = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnInstallMypal.Click += (s, ev) => RunAsync("Mypal Tarayıcı Başlatma", () =>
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
    }
}
