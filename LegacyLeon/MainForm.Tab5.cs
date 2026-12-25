using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;

namespace LegacyLeon
{
    public partial class MainForm
    {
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
    }
}
