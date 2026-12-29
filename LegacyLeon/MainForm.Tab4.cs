using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using LegacyLeon.Controls;
using LegacyLeon.Modules;
using LegacyLeon.Theme;

namespace LegacyLeon
{
    public partial class MainForm
    {
        #region Tab 4: Hardware & Extended Kernel (4. Donanım & Çekirdek)

        private void BuildTab4KernelTweaks(Panel parent)
        {
            _flowTab4 = CreateResponsiveFlowPanel(parent);
            int cardWidth = GetResponsiveCardWidth(_flowTab4);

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
            _flowTab4.Controls.Add(cardAhci);

            // Card 1b: Read-Only PCI Missing-Driver & Hardware ID Inspector
            var cardPci = new AeroCard
            {
                Width = cardWidth,
                Height = 200,
                Title = "Sürücüsü Eksik Aygıt & PCI Donanım Kimliği Müfettişi (Salt Okunur)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblPciInspectorDesc = CreateCardDescriptionLabel(
                cardWidth,
                "Kontrol ediliyor...\r\nWin32_PnPEntity (ConfigManagerErrorCode != 0) üzerinden eksik sürücüleri PCI\\VEN_...&DEV_... kimliğiyle listeler. Hiçbir sürücü indirmez veya kurmaz.",
                hasRightButtons: false);
            cardPci.Controls.Add(_lblPciInspectorDesc);

            _txtMissingPciDevices = new TextBox
            {
                Location = new Point(16, 86),
                Size = new Size(Math.Max(220, cardWidth - 36), 64),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = AeroTheme.GetSafeMonospaceFont(8.25f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = AeroTheme.TextDark,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = "Taranıyor..."
            };
            cardPci.Controls.Add(_txtMissingPciDevices);

            var btnRescanPci = new AeroButton
            {
                Text = "Aygıtları Yeniden Tara",
                Location = new Point(16, 158),
                Size = new Size(175, 28),
                IsPrimary = false
            };
            btnRescanPci.Click += (s, ev) =>
            {
                if (_lblPciInspectorDesc != null && !_lblPciInspectorDesc.IsDisposed)
                {
                    _lblPciInspectorDesc.Text = "PCI / PnP aygıtları taranıyor...";
                }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var items = KernelTweaks.ScanMissingPciDrivers();
                    try
                    {
                        if (!IsDisposed && !Disposing && IsHandleCreated)
                        {
                            BeginInvoke(new Action(() =>
                            {
                                ApplyMissingPciDevicesToUi(items);
                                AppendLog($"[PCI MÜFETTİŞİ] Tarama tamamlandı: {items.Count} sorunlu/eksik sürücülü aygıt bulundu.", LogLevel.Info);
                            }));
                        }
                    }
                    catch { }
                });
            };
            cardPci.Controls.Add(btnRescanPci);

            var btnCopyPci = new AeroButton
            {
                Text = "PCI Kimliklerini Kopyala",
                Location = new Point(197, 158),
                Size = new Size(195, 28),
                IsPrimary = true
            };
            btnCopyPci.Click += (s, ev) =>
            {
                string content = _txtMissingPciDevices != null ? _txtMissingPciDevices.Text : string.Empty;
                if (string.IsNullOrEmpty(content))
                {
                    AppendLog("[BİLGİ] Kopyalanacak PCI kimliği bulunmuyor.", LogLevel.Info);
                    return;
                }
                try
                {
                    Clipboard.SetText(content, TextDataFormat.UnicodeText);
                    AppendLog("[BAŞARILI] Eksik aygıt / PCI kimliği listesi panoya kopyalandı.", LogLevel.Success);
                }
                catch (ExternalException ex)
                {
                    AppendLog($"[UYARI] Pano erişilemiyor (0x{ex.ErrorCode:X8}).", LogLevel.Warning);
                }
            };
            cardPci.Controls.Add(btnCopyPci);

            RecalculateCardLayout(cardPci);
            _flowTab4.Controls.Add(cardPci);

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
            _flowTab4.Controls.Add(cardPae);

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
            _flowTab4.Controls.Add(cardVistaExk);

            // Card 3b: Vista Fluidity & RAM Tweaks (Strictly Vista Only, Reversible)
            bool isVista = _systemSpecs.IsWindowsVista;
            var cardVistaTweaks = new AeroCard
            {
                Width = cardWidth,
                Height = 148,
                Title = "Windows Vista Akıcılık & RAM Ayarları (Yalnızca Vista — Geri Alınabilir)",
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblVistaTweaksDesc = CreateCardDescriptionLabel(
                cardWidth,
                isVista
                    ? "Durum kontrol ediliyor...\r\nSuperFetch (SysMain), Arama İndeksleme (WSearch) ve Windows Sidebar için yedekli ve geri alınabilir anahtarlar."
                    : $"[DEVRE DIŞI] Bu ayarlar yalnızca Windows Vista (SP1/SP2) içindir (Mevcut: {_systemSpecs.OsName}).",
                hasRightButtons: false);
            cardVistaTweaks.Controls.Add(_lblVistaTweaksDesc);

            _btnToggleSysMain = new AeroButton
            {
                Text = "SysMain (SuperFetch)",
                Location = new Point(16, 102),
                Size = new Size(175, 30),
                IsPrimary = false
            };
            _btnToggleSysMain.Click += (s, ev) =>
            {
                bool disable = _vistaUsabilityState == null || !_vistaUsabilityState.SysMainDisabled;
                RunAsync("Vista SysMain (SuperFetch) Ayarı", () =>
                {
                    bool ok = KernelTweaks.SetVistaServiceDisabled(this, "SysMain", "SuperFetch", disable, AppendLog);
                    StartRuntimeScanAsync();
                    return ok;
                });
            };
            RegisterActionButton(_btnToggleSysMain, isVista);
            cardVistaTweaks.Controls.Add(_btnToggleSysMain);

            _btnToggleWSearch = new AeroButton
            {
                Text = "WSearch (İndeksleme)",
                Location = new Point(197, 102),
                Size = new Size(175, 30),
                IsPrimary = false
            };
            _btnToggleWSearch.Click += (s, ev) =>
            {
                bool disable = _vistaUsabilityState == null || !_vistaUsabilityState.WSearchDisabled;
                RunAsync("Vista WSearch (İndeksleme) Ayarı", () =>
                {
                    bool ok = KernelTweaks.SetVistaServiceDisabled(this, "WSearch", "Windows Search", disable, AppendLog);
                    StartRuntimeScanAsync();
                    return ok;
                });
            };
            RegisterActionButton(_btnToggleWSearch, isVista);
            cardVistaTweaks.Controls.Add(_btnToggleWSearch);

            _btnToggleSidebar = new AeroButton
            {
                Text = "Windows Sidebar",
                Location = new Point(378, 102),
                Size = new Size(160, 30),
                IsPrimary = false
            };
            _btnToggleSidebar.Click += (s, ev) =>
            {
                bool disable = _vistaUsabilityState == null || !_vistaUsabilityState.SidebarDisabled;
                RunAsync("Vista Windows Sidebar Ayarı", () =>
                {
                    bool ok = KernelTweaks.SetVistaSidebarDisabled(this, disable, AppendLog);
                    StartRuntimeScanAsync();
                    return ok;
                });
            };
            RegisterActionButton(_btnToggleSidebar, isVista);
            cardVistaTweaks.Controls.Add(_btnToggleSidebar);

            RecalculateCardLayout(cardVistaTweaks);
            _flowTab4.Controls.Add(cardVistaTweaks);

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
            _flowTab4.Controls.Add(cardTweaks);
        }

        private void ApplyMissingPciDevicesToUi(List<PciMissingDeviceInfo> devices)
        {
            if (_lblPciInspectorDesc == null || _lblPciInspectorDesc.IsDisposed ||
                _txtMissingPciDevices == null || _txtMissingPciDevices.IsDisposed)
                return;

            if (devices == null || devices.Count == 0)
            {
                _lblPciInspectorDesc.Text =
                    "[OK] Sürücüsü eksik veya hata kodu bildiren (ConfigManagerErrorCode != 0) aygıt tespit edilmedi.";
                _lblPciInspectorDesc.ForeColor = AeroTheme.SuccessDark;
                _txtMissingPciDevices.Text = "Tüm algılanan PnP / PCI aygıtlarının sürücü durumu normal görünüyor.";
            }
            else
            {
                bool hasXhci = KernelTweaks.HasMissingUsb3Xhci(devices);
                string desc = $"[BİLGİ] {devices.Count} adet eksik sürücülü veya hatalı aygıt tespit edildi (salt okunur — hiçbir sürücü yüklenmez).";
                if (hasXhci)
                {
                    desc += "\r\n[USB 3.0 / xHCI UYARISI] XP/Vista'da yerleşik USB 3.0 sürücüsü yoktur. Mavi portlar çalışmazsa USB 2.0 portu kullanın veya üretici xHCI sürücüsü kurun.";
                }
                _lblPciInspectorDesc.Text = desc;
                _lblPciInspectorDesc.ForeColor = Color.FromArgb(180, 83, 9);

                var sb = new StringBuilder();
                foreach (var d in devices)
                {
                    string xhciTag = d.IsUsb3Xhci ? " [USB 3.0 / xHCI]" : string.Empty;
                    sb.AppendLine($"{d.HardwareIdShort} | {d.Name}{xhciTag} | {d.ErrorDescription}");
                }
                _txtMissingPciDevices.Text = sb.ToString().TrimEnd();
            }

            if (_flowTab4 != null && !_flowTab4.IsDisposed)
            {
                UpdateFlowCardsLayout(_flowTab4);
            }
        }

        private void ApplyVistaUsabilityToUi(VistaUsabilityStatusInfo state)
        {
            _vistaUsabilityState = state;
            if (_lblVistaTweaksDesc == null || _lblVistaTweaksDesc.IsDisposed || state == null)
                return;

            _lblVistaTweaksDesc.Text = state.SummaryText;
            if (state.IsVista)
            {
                if (_btnToggleSysMain != null && !_btnToggleSysMain.IsDisposed)
                {
                    _btnToggleSysMain.Text = state.SysMainDisabled ? "SysMain: Aç" : "SysMain: Kapat";
                    UpdateButtonEligibility(_btnToggleSysMain, state.SysMainExists);
                }
                if (_btnToggleWSearch != null && !_btnToggleWSearch.IsDisposed)
                {
                    _btnToggleWSearch.Text = state.WSearchDisabled ? "WSearch: Aç" : "WSearch: Kapat";
                    UpdateButtonEligibility(_btnToggleWSearch, state.WSearchExists);
                }
                if (_btnToggleSidebar != null && !_btnToggleSidebar.IsDisposed)
                {
                    _btnToggleSidebar.Text = state.SidebarDisabled ? "Sidebar: Aç" : "Sidebar: Kapat";
                    UpdateButtonEligibility(_btnToggleSidebar, true);
                }
            }
        }

        #endregion
    }
}
