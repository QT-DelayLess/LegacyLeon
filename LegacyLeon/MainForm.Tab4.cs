using System.Drawing;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;

namespace LegacyLeon
{
    public partial class MainForm
    {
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
    }
}
