# LegacyLeon

**[English](README.md) | [Türkçe](README_TR.md)**

Tek `.NET 4.0` binary. Sıfır harici runtime yükü. **Windows XP SP3 (x86), XP SP2 (x64) ve Vista SP2 (x86/x64)** için düzgün mühendislikle tasarlanmış `offline-first` kurulum ve kurtarma paketi.

[![Build LegacyLeon](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml/badge.svg)](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml)
![.NET Framework 4.0](https://img.shields.io/badge/.NET%20Framework-4.0-512BD4)
![PE Subsystem 5.01](https://img.shields.io/badge/PE%20Subsystem-5.01%20(XP%2FVista)-0ea5e9)
![Zero Runtime Deps](https://img.shields.io/badge/runtime%20deps-0%20third--party-0d9488)
![MIT License](https://img.shields.io/badge/license-MIT-22c55e)

Hedef makinede tarayıcı gerekmez. Electron yok. Kırık linklerle yamalanmış doğrulamasız `.bat` betikleri yok. LegacyLeon tek bir `PE Subsystem 5.01` WinForms çalıştırılabilir dosyasıyla gelir; yanındaki **`LegacyLeon-PORT`** aracı ise Windows 10/11 üzerinde yerleşik PowerShell 5.1 ile resmi upstream kaynaklardan paketleri çekip `SHA-256` ve `Authenticode` doğrulaması yaparak `Packages.xml` manifestine işler.

---

## Ekran Görüntüleri

![LegacyLeon İlk Yardım ve Ağ Genel Görünümü](docs/tab-overview.png)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/tab-browsers-runtimes.png" alt="LegacyLeon Kütüphaneler ve Multimedya sekmesi" width="100%" /><br />
      <sub><strong>Sekme 3: Kütüphaneler &amp; Multimedya</strong> (çalışma zamanı tespiti, .NET zinciri, 7-Zip katalog durumu)</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/tab-tweaks-audio.png" alt="LegacyLeon Görsel Modernizasyon sekmesi" width="100%" /><br />
      <sub><strong>Sekme 5: Görsel Modernizasyon</strong> (ClearType API durumu, XP temaları, korumalı font içe aktarma)</sub>
    </td>
  </tr>
</table>

<sub>Ekran görüntüleri güncel bir Windows makinede alınmıştır; işletim sistemi kısıtlı modüller ana makine uygunluğunu yansıtır.</sub>

---

## `LegacyLeon-PORT`: 3 Adımda Çevrimdışı USB Paketi

Doğrulanmış çevrimdışı USB paketini herhangi bir Windows 10/11 makinede yalnızca yerleşik PowerShell 5.1+ ile hazırlayın. Ek araç, paket yöneticisi veya depo şişkinliği yok.

1. **Resmi upstream paketlerini seçilen profille indirin** (`-DryRun` ile önce indirmeden önizleyin):
   ```powershell
   # Etkileşimli menü (çift tıklamaya uygun)
   .\LegacyLeon-PORT.cmd

   # Doğrudan USB dizinine profil hazırlama
   .\LegacyLeon-PORT.ps1 -Profile minimal -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 -Profile gaming  -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 -Profile all     -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 --profile all --dry-run
   ```
2. **Doğrulayın ve `Packages.xml` manifestine işleyin:** `LegacyLeon-PORT` tek doğruluk kaynağı olarak `tools\packages\Packages.xml` dosyasını okur, dosya başlıklarını denetler (HTML/Cloudflare doğrulama sayfalarını reddeder), `SHA-256` + `Get-AuthenticodeSignature` tablosunu basar ve yalnızca toplu onayla (`Packages.xml.bak` yedeği alarak) özetleri XML'e yazar. Cloudflare veya Microsoft Update Catalog korumalı dosyaları akışı bozmadan atlar ve sonda tek liste halinde sunar.
3. **Çevrimdışı kurulum:** USB belleği hedef XP SP3 veya Vista SP2 makineye takıp `LegacyLeon.exe` dosyasını Yönetici olarak çalıştırın.

> **Dağıtım notu:** Bu depoda hiçbir üçüncü parti `.exe` veya tescilli Microsoft ikili dosyası barındırılmaz. `LegacyLeon-PORT` tüm paketleri doğrudan resmi üretici kaynaklarından, kendi lisansları altında kullanıcının makinesine indirir.

---

## Mühendislik Mimarisi

LegacyLeon eski Windows kurtarma ve kurulum sürecini üç kesin kural üzerine kurulu tek bir taşınabilir çalıştırılabilir dosyada toplar:

- **Sıfır üçüncü parti çalışma zamanı bağımlılığı:** Özel Frutiger Aero arayüz çizimi (`AeroTheme`, `AeroCard`, `AeroButton`, `AeroTabStrip`, `AeroProgressBar`) yalnızca `System.Drawing` / GDI+ kullanır; çift arabellekleme, `GraphicsState` kırpma temizliği, sıfır boyut korumaları ve temiz XP kurulumları için önbellekli `Segoe UI` -> `Tahoma` / `Consolas` -> `Courier New` font fallback mekanizması içerir.
- **Çalıştırma öncesi katı doğrulama:** `PackageInstaller.ValidatePackage()`, `tools/packages/Packages.xml` üzerindeki herhangi bir paketin OS, Service Pack, CPU mimarisi, dil, minimum dosya boyutu, PE makine başlığı veya `SHA256Managed` özeti (boş hash değerleri reddedilir) kontrolünden geçmemesi halinde yürütmeyi engeller. `SignatureRequired="true"` iken `WinVerifyTrust` tam sertifika zinciri ve iptal (revokasyon) kontrolüyle `ERROR_SUCCESS (0)` döndürmelidir; güvenilmeyen kök, kendinden imzalı, süresi dolmuş, iptal edilmiş veya bozulmuş dosyalar reddedilir (fail-closed). Yalnızca ağ yokluğu kaynaklı revokasyon hatalarında (`CERT_E_REVOCATION_FAILURE`, `CRYPT_E_REVOCATION_OFFLINE`, `CRYPT_E_NO_REVOCATION_CHECK`) `LocalMachine\Root` üzerinde yine `ERROR_SUCCESS (0)` şartı arayan sıkı çevrimdışı zincir doğrulamasına düşülür ve açıkça *"CRL doğrulanamadı"* uyarısı loglanır.
- **Çift katmanlı OS kontrolü ve geri alma:** İşletim sistemi, Service Pack, mimari ve Yönetici yetkisi kontrolleri hem arayüzde hem ilgili arka plan modülünün içinde çalışır. Kayıt defteri, sertifika, DNS, ClearType ve oyun sesi değişikliklerinden önce zaman damgalı yedekler `tools/backups/` (veya `_LegacyLeon_DSOAL_Backup/`) altına alınır.

---

## Yetenekler

- **Kök CA, `.sst` İçe Aktarma, SHA-2 ve Dürüst TLS 1.2 (`CertManager`):** Bayt doğrulamalı gömülü kök sertifikaları (**ISRG Root X1** `CABD2A79...`, **DigiCert Global Root G2** `DF3C24F9...`, **Sectigo USERTrust RSA** `2B8F1B57...`) `LocalMachine\Root` deposuna aktarır, `rootsupd.exe` paketini çıkarıp `updroots.exe` veya izin listeli `.sst` (`roots.sst`/`authroots.sst`, `delroots.sst` hariç) ile açıkça uygular, tek tık `SoftwareDistribution\Download` Windows Update önbellek sıfırlaması (`wuauserv`/`BITS`) sunar, `.NET 4.0` `X509Certificate2Collection.Import()` ile çevrimdışı `.sst` depolarını (`WindowsRoot.sst` / `WindowsIntermediate.sst`) thumbprint yedeği ve yalnızca yeni eklenenleri geri alma desteğiyle içe aktarır, `SCHANNEL` TLS 1.1/1.2 ile `.NET` `SchUseStrongCrypto` ve WinHTTP `DefaultSecureProtocols` (`0x00000A80`) anahtarlarını yazar; işletim sistemi düzeyindeki TLS 1.2 desteğini (`KB4019276` / `schannel.dll`, güncelse WMI kısa devreli), Vista build `6002`/`6003` + `KB4499180` (BlueKeep) ve SHA-2 kod imzalama hazırlığını (`KB4474419` / `KB968730`-`KB4471997`) birlikte denetler. TLS 1.2 için `[ETKİN]`, `[KISMİ - KB4019276 GEREKLİ]` veya `[PASİF]`; SHA-2 için `[SHA-2 HAZIR]` / `[SHA-2 EKSİK]` gösterir. POSReady 2009 yalnızca 32-bit XP SP3 sistemlerde etkindir.
- **CMOS Saat Kayması Kurtarma ve Saf SNTP (`SystemTimeManager`):** Biten CMOS pili kaynaklı tarih kaymalarını tespit eder ve harici bağımlılık olmadan RFC 4330 UDP:123 SNTP sapma ölçümü yapar. `SetSystemTime` yalnızca açık yönetici onayıyla çalışır ve eski/yeni UTC zaman damgaları ile farkı günlüğe yazar.
- **XML-Manifest Orkestrasyonu ve SHA-256 Yardımcısı (`PackageCatalog`, `PackageInstaller`):** `LegacyLeon-PORT` ile ortak kullanılan 18 kayıtlı `tools/packages/Packages.xml` manifesti (isteğe bağlı Vista SP2 `KB4474419` ve `KB4499180` dahil); OS/SP, mimari, dil, sessiz argümanlar, çıkış kodları (`3010` yeniden başlatma gerekli, `2359302` zaten kurulu), `SHA-256` ve imza politikasını tanımlar. `[YENİLE]` yeniden tarama ve uygulama içi SHA-256 onay penceresi (dosya boyutu, özet, Authenticode imzacısı, PE mimarisi, otomatik `Packages.xml.bak`) içerir.
- **Maskelenmiş Sistem Raporu ve Kompakt Konsol (`SystemReportExporter`, `MainForm`):** OS, runtime, sertifika, saat, ağ, DNS ve paket durumlarını `.md` veya `.txt` dosyasına (veya panoya) aktarır. Maskeleme varsayılan olarak açıktır (bilgisayar adı, kullanıcı adı, profil yolları ve genel olmayan IPv4 adresleri gizlenir). Daraltılabilir alt konsol `800x600` ekranlara sığar, `.log`/`.txt` kaydeder ve `AeroProgressBar` üzerinde aşama metnini gösterir.
- **Tarayıcılar, Çalışma Zamanları ve Sistem Güncellemeleri (`BrowserInstaller`, `RuntimeOrchestrator`, `ArchiveUtilityManager`, `MediaRuntimeManager`, `ImageViewerManager`, `FileSystemManager`, `SystemUpdateManager`):** SSE2 duyarlı (`IsProcessorFeaturePresent(10)`) tarayıcı danışmanı (**Supermium**, **Mypal 78 / 68** ve Pentium III / Athlon XP için **Mypal 78 `-sse`** / `LegacyLeon-PORT -Sse1`), taşınabilir `mypal.exe` ve sabit **SumatraPDF `3.1.2`** (`PE 5.01`, son XP/Vista sürümü) için bağımsız başlatma; VC++ 2005-2019 legacy zinciri (XP SP3 için son uyumlu sürüm: `14.28.29213`), DirectX 9.0c (izole geçici klasör + temizlik, 64-bit OS'ta `System32` + `SysWOW64` kontrolü), `.NET 3.5 SP1` ve `4.0`, **7-Zip** (`x86`/`x64`, isteğe bağlı ilişkilendirme, Vista `UserChoice` uyarısı ve etkileşimli kurulum seçeneği), **LAV Filters** (XP SP3 ve XP x64 SP2 için `0.70.2` sabit, `0.71.0+` engelli), **OpenAL 1.1**, **XNA Framework 4.0**, **IrfanView** (kullanıcı tarafından sağlanan, geri alınabilir ilişkilendirme), temel `InstallLanguage` LCID tabanlı ve kurulum sonrası MUI kontrollü **exFAT (`KB955704`)**, sayısal `srv.sys` sürüm doğrulamalı **MS17-010 (`KB4012598`)** ve **Windows Installer 4.5 (`KB942288`)**.
- **Donanım, Çekirdek, Görüntü, Ses ve DirectDraw (`KernelTweaks`, `DisplayTweaks`, `ThemeManager`, `GameAudioCompatManager`, `GameGraphicsCompatManager`):** SATA AHCI kayıt defteri hazırlığı, `[DefaultInstall]` korumalı INF/SYS PE mimari doğrulaması (PnP INF sessiz no-op engeli), salt okunur **PCI/PnP eksik sürücü müfettişi** (`PCI\VEN_...&DEV_...`, USB 3.0 `xHCI` uyarısı, sürücü indirmez/yüklemez), geri alınabilir yalnızca Vista akıcılık/RAM anahtarları (`SysMain`, `WSearch`, `Sidebar`), 32-bit PAE (`boot.ini`/BCD) ve `PatchPAE2` başlatıcısı (x64 sistemlerde engelli), yalnızca Vista SP2 x64 Extended Kernel başlatıcısı, eski servis ayarları (`cisvc`, `ERSvc`, `MenuShowDelay`), `SystemParametersInfo` üzerinden XML yedekli ClearType, `uxtheme.dll` yamalamadan XP `.theme`/`.msstyles` içe aktarma, çekirdek sistem fontlarını koruyan isteğe bağlı `.ttf`/`.otf` yükleyici, PE eşleştirmeli oyun bazlı **DSOAL** + OpenAL Soft 3D ses kurulumu ve x86 oyun bazlı **`cnc-ddraw v7.1.0.0`** (`PE 5.01`) DirectDraw wrapper kurulumu (`System32`/`SysWOW64` yazımı kesin engelli, geri alma destekli).
- **Ağ ve Bağdaştırıcı Bazlı DNS (`NetworkDiagnostics`, `DnsManager`):** XP/Vista kablosuz bağdaştırıcı, sürücü ve servis incelemesi (`WZCSVC`/`Wlansvc`); ayrıca WMI `Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder` ile IP, alt ağ maskesi, ağ geçidi ve DHCP durumuna dokunmadan XML yedekli/geri yüklemeli IPv4 DNS yönetimi.

---

## Uyumluluk ve Doğrulama

| Hedef / Kısıt | Teknik Değer |
| :--- | :--- |
| **Hedef İşletim Sistemi** | Windows XP SP3 (`x86`), XP SP2 (`x64`) ve Vista SP2 (`x86`/`x64`) |
| **Çalışma Zamanı Hedefi** | `.NET Framework 4.0` (`Client Profile` veya `Full`), `.NET 4.5+` API yok |
| **PE Yapılandırması** | `AnyCPU`, `SubsystemVersion = 5.01`, `HighEntropyVA = false`, `useLegacyV2RuntimeActivationPolicy="true"` |
| **Yetki Modeli** | Gömülü `app.manifest` (`requireAdministrator`) ve modül bazlı yönetici kontrolü |
| **Eşzamanlılık** | `ThreadPool` asenkron tarama, sıralı yürütme (`_isBusy`), `BeginInvoke`, `FormClosing` koruması |
| **Süreç Güvenliği** | `ProcessRunner.ExecuteSystemCommand` içinde asenkron stdout/stderr akışı ve zaman aşımı, tırnaklı yollar |
| **Görüntü ve Yerleşim** | Çift arabellekli GDI+ (`GraphicsState` save/restore), `800x600`, `1024x768`, `1280x720`, `1366x768` denetimi |

`windows-latest` üzerinde `.NET Framework 4.0` ve `PE Subsystem 5.01` hedefiyle CI doğrulamalı; fiziksel/VM XP SP3 ve Vista SP2 test matrisi `v1.3` kapsamında. LegacyLeon çevrimdışı uyumluluk ve tarihsel güncelleme kurulumunu otomatikleştirir; destek ömrü dolmuş sistemler güvenilmeyen ağlardan izole tutulmalıdır.

Özellik bazlı işletim sistemi matrisi için [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) dosyasına bakın.

---

## Kaynaktan Derleme

Makinede önceden kurulu `.NET 4.0` targeting pack gerekmez. Referans derlemeler `Microsoft.NETFramework.ReferenceAssemblies.net40` (`1.0.3`, `PrivateAssets="all"`) ile indirilir:

```powershell
msbuild LegacyLeon/LegacyLeon.csproj /t:Restore /p:Configuration=Release
msbuild LegacyLeon/LegacyLeon.csproj /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false
```

Çıktılar `LegacyLeon/bin/Release/` altına üretilir. Elle çevrimdışı yerleştirme kuralları için [`LegacyLeon/tools/README.md`](LegacyLeon/tools/README.md) ve [`docs/OFFLINE_PACKAGE_GUIDE.md`](docs/OFFLINE_PACKAGE_GUIDE.md) dosyalarına bakın.

---

## Proje Yapısı

```text
LegacyLeon/
├── .github/workflows/build.yml   # Release build, PE 5.01, .NET 4.0, kök CA ve PORT CI kontrolleri
├── docs/                         # Ekran görüntüleri, uyumluluk matrisi, çevrimdışı rehber
├── LegacyLeon-PORT.ps1           # PowerShell 5.1+ çevrimdışı USB hazırlayıcı (Packages.xml okur)
├── LegacyLeon-PORT.cmd           # LegacyLeon-PORT.ps1 için çift tıklanabilir başlatıcı
├── LegacyLeon/
│   ├── Controls/                 # AeroButton, AeroCard, AeroProgressBar, AeroTabStrip
│   ├── Modules/                  # 20 arka plan modülü (Cert, Time, Report, Package, DNS, Kernel, Audio, Gfx, Display)
│   ├── Theme/AeroTheme.cs        # Renk paleti, GDI+ yardımcıları, XP font fallback önbelleği
│   ├── tools/
│   │   ├── packages/Packages.xml # Tek doğruluk kaynağı (18 katalog + 13 yardımcı araç kaydı)
│   │   └── README.md             # Beklenen çevrimdışı klasör düzeni
│   ├── App.config                # CLR v4 + legacy aktivasyon politikası
│   ├── app.manifest              # requireAdministrator manifesti
│   ├── LegacyLeon.csproj         # .NET 4.0, Subsystem 5.01, PackageReference tanımı
│   ├── MainForm.cs               # Ana pencere, araç çubuğu, asenkron yönetici, daraltılabilir log
│   └── MainForm.Tab1..5.cs       # 5 kurulum sekmesi için modüler partial sınıflar
├── LICENSE                       # MIT Lisansı
└── THIRD_PARTY_NOTICES.md        # Harici bileşen lisansları ve dağıtım kuralları
```

---

## Yol Haritası (`v1.3+` / `v2.0`)

1. İzole laboratuvar makineleri için güvenlik ve triyaj sekmesi (SMBv1, AutoRun, Remote Registry, başlangıç kalıcılık kayıtları ve beklenmeyen Root CA denetimi için geri alınabilir anahtarlar).
2. Kayıt defteri, DNS, ClearType, `.sst` içe aktarımları ve `Packages.xml` yedeklerini tek yerde yöneten merkezi `BackupManager` görünümü.
3. SSD 4K bölüm hizalama kontrolü ve güvenli eski depolama rehberi.
4. VM ve laboratuvar otomasyonu için mevcut `PackageInstaller` doğrulama zincirini kullanan katılımsız CLI profil çalıştırıcısı.
5. `GameAudioCompatManager`'daki PE başlık doğrulaması ve geri alma desenini kullanan oyun bazlı DirectDraw / Glide wrapper (`dgVoodoo2` / `DDrawCompat` benzeri) desteği.
6. Temiz Windows XP SP3 (`x86`), XP SP2 (`x64`) ve Vista SP2 (`x86`/`x64`) fiziksel ve sanal makine doğrulama matrisi.

---

## Üçüncü Parti Bildirimleri ve Lisans

LegacyLeon tarafından referans verilen harici kurulum paketleri, güncellemeler ve çalışma zamanları kendi üretici lisanslarına tabidir ve bu depoda yeniden dağıtılmaz. Ayrıntılar için [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) ve [`docs/THIRD_PARTY_COMPONENTS.md`](docs/THIRD_PARTY_COMPONENTS.md) dosyalarına bakın.

LegacyLeon'un kendi kaynak kodu [MIT Lisansı](LICENSE) altında yayınlanmıştır.

Sürüm geçmişi: [CHANGELOG.md](CHANGELOG.md) | VM doğrulama kontrol listesi: [docs/VM_TEST_CHECKLIST.md](docs/VM_TEST_CHECKLIST.md)
