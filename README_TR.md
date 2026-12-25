# LegacyLeon

**[English](README.md) | [Türkçe](README_TR.md)**

**Windows XP SP3 (32/64-bit)** ve **Windows Vista SP2 (32/64-bit)** kurulumları için C#, Windows Forms ve yerel GDI+ ile yazılmış, üçüncü parti çalışma zamanı bağımlılığı olmayan, `offline-first` sistem hazırlama, TLS/kök sertifika onarımı ve çalışma zamanı orkestrasyon aracı.

[![Build LegacyLeon](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml/badge.svg)](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml)
![.NET Framework 4.0](https://img.shields.io/badge/.NET%20Framework-4.0-512BD4)
![PE Subsystem 5.01](https://img.shields.io/badge/PE%20Subsystem-5.01%20(XP%2FVista)-0ea5e9)
![Zero Runtime Deps](https://img.shields.io/badge/runtime%20deps-0%20third--party-0d9488)
![MIT License](https://img.shields.io/badge/license-MIT-22c55e)

> **Güvenlik notu:** Windows XP ve Windows Vista destek süresi dolmuş (EOL) işletim sistemleridir. LegacyLeon uyumluluk kurulumunu otomatikleştirir ve belirli tarihsel güncellemelerin (KB955704, KB942288, KB4012598 / MS17-010) uygulanmasına yardımcı olur; ancak bu sistemleri güvenilmeyen ağlarda genel kullanım için güvenli hale getirmez.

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

<sub>Görseller yerleşim doğrulaması amacıyla güncel bir Windows makinede alınmıştır; bu nedenle işletim sistemi kısıtlı kartlar kasıtlı olarak devre dışı, canlı kayıt defteri kontrolleri ise pasif görünür.</sub>

---

## Neden LegacyLeon? / Mimari

Temiz Windows XP SP3 ve Vista SP2 kurulumları güncel kullanım senaryolarının çoğunda daha ilk dakikadan tıkanır: süresi dolmuş sertifika depoları HTTPS bağlantılarını engeller, `SCHANNEL` varsayılanları TLS 1.2'yi kapalı tutar, eksik çalışma zamanları uygulamaların açılmasını önler ve güncel kurulum araçları NT 5.1/6.0 hedeflemez. Mevcut çözümlerin çoğu bu adımları doğrulanmamış toplu iş (`.bat`) betiklerine dağıtır.

LegacyLeon bu süreci üç temel mühendislik kısıtıyla tek bir taşınabilir WinForms çalıştırılabilir dosyasında toplar:

- **Sıfır üçüncü parti çalışma zamanı bağımlılığı:** Özel Frutiger Aero arayüz çizimi (`AeroTheme`, `AeroCard`, `AeroButton`, `AeroTabStrip`, `AeroProgressBar`) yalnızca `System.Drawing` / GDI+ kullanır; çift arabellekleme (`DoubleBuffered`), `GraphicsState` kırpma temizliği, sıfır boyut korumaları ve temiz XP sistemler için önbellekli `Segoe UI` -> `Tahoma` / `Consolas` -> `Courier New` font fallback mekanizması içerir.
- **Doğrulamalı `offline-first` çalışma modeli:** Hiçbir harici ikili dosya arka planda indirilmez veya doğrudan çalıştırılmaz. `Packages.xml` üzerinden yönetilen her paket, `PackageInstaller.ValidatePackage()` tarafından işletim sistemi, Service Pack, CPU mimarisi, dil, minimum dosya boyutu, PE başlık mimarisi, `SHA256Managed` özeti (boş hash değerleri hiçbir zaman geçerli sayılmaz) ve `SignatureRequired="true"` ise Win32 `WinVerifyTrust` Authenticode imzası açısından denetlenir.
- **Çift katmanlı OS kontrolü ve yedekleme:** İşletim sistemi, Service Pack, mimari ve Yönetici yetkisi kontrolleri hem arayüz butonlarında hem de ilgili arka plan modüllerinin içinde ayrı ayrı uygulanır. Kayıt defteri ve dosya değişikliklerinden önce zaman damgalı yedekler `tools/backups/` (veya DSOAL için oyun klasöründeki `_LegacyLeon_DSOAL_Backup/`) altına alınır.

---

## Temel Yetenekler

- **Kök Sertifika, `.sst` İçe Aktarma ve TLS 1.2 Onarımı (`CertManager`):** Doğrulanmış gömülü kök sertifikaları (**ISRG Root X1** `CABD2A79...`, **DigiCert Global Root G2** `DF3C24F9...`, **Sectigo USERTrust RSA** `2B8F1B57...`) `LocalMachine\Root` deposuna aktarır, yerel olarak sağlandıysa `rootsupd.exe` paketini çalıştırır, `.NET 4.0` `X509Certificate2Collection.Import()` ile çevrimdışı `.sst` sertifika depolarını (`WindowsRoot.sst` / `WindowsIntermediate.sst`) mevcut thumbprint yedeği ve yalnızca yeni eklenenleri geri alma desteğiyle içe aktarır, `SCHANNEL` TLS 1.1/1.2 ile `.NET` `SchUseStrongCrypto` anahtarlarını yapılandırır ve TLS 1.2 ile POSReady 2009 (yalnızca 32-bit XP SP3) için canlı `[ETKİN]` / `[PASİF]` kayıt defteri durumunu gösterir.
- **CMOS Saat Kayması Kontrolü ve SNTP Senkronizasyonu (`SystemTimeManager`):** Biten CMOS pili sonrası sık görülen tarih kaymalarını tespit edip uyarır ve sıfır harici bağımlılıkla saf UDP:123 SNTP (RFC 4330) sapma kontrolü yapar. `SetSystemTime` üzerinden sistem saatini güncelleme yalnızca açık yönetici onayıyla çalışır ve eski/yeni UTC zaman damgaları ile farkı günlüğe yazar.
- **XML-Manifest Paket Orkestrasyonu ve SHA-256 Yardımcısı (`PackageCatalog`, `PackageInstaller`):** `tools/packages/Packages.xml` içindeki 14 kayıtlı manifest; hedef OS/SP, mimari, dil, sessiz kurulum argümanları, beklenen çıkış kodları (`3010` yeniden başlatma gerekli, `2359302` zaten kurulu), `SHA-256` ve imza politikasını tanımlar. `[YENİLE]` yeniden tarama butonu ve dosya boyutu, `SHA256Managed` özeti, Authenticode imzacısı ile PE mimarisini gösteren uygulama içi SHA-256 onay penceresi içerir; `Packages.xml` yalnızca açık onayla ve `Packages.xml.bak` + `tools/backups/` yedeği alınarak güncellenir.
- **Sistem Raporu Dışa Aktarma ve Kompakt Konsol (`SystemReportExporter`, `MainForm`):** OS, çalışma zamanı, sertifika, saat, ağ, DNS ve paket durumlarını `.md` veya `.txt` dosyasına (veya panoya) aktarır. Maskeleme varsayılan olarak açıktır (bilgisayar adı, kullanıcı adı, kullanıcı profili yolları ve genel olmayan IPv4 adresleri gizlenir). Alt aktivite günlüğü `800x600` ekranlarda daraltılıp genişletilebilir, `.log`/`.txt` olarak kaydedilebilir ve `AeroProgressBar` üzerinde gerçek aşama metnini gösterir.
- **Tarayıcı, Çalışma Zamanı ve Yardımcı Araç Kurulumu (`BrowserInstaller`, `RuntimeOrchestrator`, `ArchiveUtilityManager`, `MediaRuntimeManager`, `ImageViewerManager`, `FileSystemManager`, `SystemUpdateManager`):** Donanıma göre tarayıcı önerisi ve **Supermium**, **Mypal 68**, **Legacy Update** çevrimdışı başlatıcıları; VC++ 2005-2019 (XP destekli son sürümler), DirectX 9.0c (Haziran 2010), `.NET 3.5 SP1` ve `4.0`, **7-Zip** (`x86`/`x64`, isteğe bağlı dosya ilişkilendirme ve etkileşimli kurulum seçeneği), **LAV Filters** (XP SP3 için `0.70.2` zorunlu, `0.71.0+` engelli), **OpenAL 1.1**, **XNA Framework 4.0** (`xnafx40_redist.msi`), **IrfanView** (kullanıcı tarafından sağlanan, geri alınabilir ilişkilendirme), XP MUI kontrollü **exFAT (`KB955704`)**, sayısal `srv.sys` sürüm doğrulamalı **MS17-010 (`KB4012598`)** ve **Windows Installer 4.5 (`KB942288`)**.
- **Donanım, Çekirdek ve Ses Uyumluluğu (`KernelTweaks`, `DisplayTweaks`, `ThemeManager`, `GameAudioCompatManager`):** SATA AHCI kayıt defteri hazırlığı ve INF/SYS PE mimari doğrulaması, 32-bit `PAE` (`boot.ini`/BCD) ve `PatchPAE2` başlatıcısı (x64 sistemlerde engelli), yalnızca Vista SP2 x64 için Extended Kernel başlatıcısı, eski servis ayarları (`cisvc`, `ERSvc`, `MenuShowDelay`), `SystemParametersInfo` üzerinden XML yedekli `ClearType` ve font yumuşatma, `uxtheme.dll` yamalamadan XP `.theme`/`.msstyles` içe aktarma, çekirdek sistem fontlarını koruyan isteğe bağlı `.ttf`/`.otf` font yükleyici ve PE eşleştirmeli / geri alınabilir oyun bazlı **DSOAL** + OpenAL Soft 3D ses kurulumu (`System32`/`SysWOW64` yazımı kesin olarak engelli).
- **Ağ ve DNS Tanılama (`NetworkDiagnostics`, `DnsManager`):** XP/Vista uyumlu bağdaştırıcı, sürücü ve kablosuz servis (`WZCSVC`/`Wlansvc`) incelemesi; ayrıca `WMI` `Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder` kullanarak IP adresi, alt ağ maskesi, ağ geçidi ve IP DHCP durumuna dokunmadan bağdaştırıcı bazlı IPv4 DNS yönetimi (XML yedekleme ve geri yükleme destekli).

---

## Uyumluluk ve Mühendislik Kısıtları

| Kısıt | Değer / Uygulama |
| :--- | :--- |
| **Hedef İşletim Sistemi** | Windows XP SP3 (`x86`/`x64`) ve Windows Vista SP2 (`x86`/`x64`) |
| **Çalışma Zamanı Hedefi** | `.NET Framework 4.0` (`Client Profile` veya `Full`), `.NET 4.5+` API yok (`Task.Run`, `HttpClient` kullanılmaz) |
| **PE Yapılandırması** | `AnyCPU`, `SubsystemVersion = 5.01`, `HighEntropyVA = false`, `useLegacyV2RuntimeActivationPolicy="true"` |
| **Yetki Modeli** | Gömülü `app.manifest` (`requireAdministrator`) ve modül bazlı ek yönetici yetkisi kontrolü |
| **Eşzamanlılık** | `ThreadPool` tabanlı asenkron tarama ve sıralı arka plan yürütme (`_isBusy` kilidi, `BeginInvoke`, `FormClosing` koruması) |
| **Süreç Güvenliği** | `ProcessRunner.ExecuteSystemCommand` içinde asenkron stdout/stderr akışı ve zaman aşımı, güvenli `WaitForExit`, tırnaklı yollar |
| **Görüntü ve DPI** | Çift arabellekli GDI+ çizim (`GraphicsState` save/restore), `800x600`, `1024x768`, `1280x720` ve `1366x768` çözünürlüklerinde doğrulandı |

Özellik bazlı işletim sistemi matrisi için [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) dosyasına bakın.

---

## Derleme ve Kullanım

Derleme için NuGet geri yükleme destekli Visual Studio veya MSBuild yeterlidir. Derleme zamanı `.NET 4.0` referans derlemeleri `Microsoft.NETFramework.ReferenceAssemblies.net40` (`1.0.3`, `PrivateAssets="all"`) paketiyle alındığından makinede önceden kurulu bir `.NET 4.0` targeting pack gerekmez:

```powershell
msbuild LegacyLeon/LegacyLeon.csproj /t:Restore /p:Configuration=Release
msbuild LegacyLeon/LegacyLeon.csproj /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false
```

Derleme çıktıları `LegacyLeon/bin/Release/` altına üretilir (`LegacyLeon.exe`, `LegacyLeon.exe.config` ve `tools/`).

Çevrimdışı `tools/` dizinini hazırlamak için:

1. Resmi üretici kurulum dosyalarını [`LegacyLeon/tools/README.md`](LegacyLeon/tools/README.md) içindeki ilgili alt klasörlere yerleştirin.
2. Her dosyanın SHA-256 özetini hesaplayın (`Get-FileHash <dosya> -Algorithm SHA256` veya `CertUtil -hashfile <dosya> SHA256`) ve [`LegacyLeon/tools/packages/Packages.xml`](LegacyLeon/tools/packages/Packages.xml) içindeki `SHA256` alanına girin.
3. Klasörü hedef XP/Vista ortamına aktarıp `LegacyLeon.exe` dosyasını Yönetici olarak çalıştırın.

Ayrıntılı paketleme adımları için [`docs/OFFLINE_PACKAGE_GUIDE.md`](docs/OFFLINE_PACKAGE_GUIDE.md) dosyasına bakın.

---

## Proje Yapısı

```text
LegacyLeon/
├── .github/workflows/build.yml   # Release build, PE 5.01, .NET 4.0 ve kök sertifika CI kontrolü
├── docs/                         # Ekran görüntüleri, uyumluluk matrisi, çevrimdışı rehber
├── LegacyLeon/
│   ├── Controls/                 # AeroButton, AeroCard, AeroProgressBar, AeroTabStrip
│   ├── Modules/                  # 19 arka plan modülü (Cert, Time, Report, Package, DNS, Kernel, Audio, Display)
│   ├── Theme/AeroTheme.cs        # Renk paleti, GDI+ yardımcıları, XP font fallback önbelleği
│   ├── tools/
│   │   ├── packages/Packages.xml # 14 kayıtlı merkezi çevrimdışı paket manifesti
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

1. İzole laboratuvar makineleri için güvenlik ve triyaj sekmesi (SMBv1, AutoRun, Remote Registry, başlangıç kalıcılık kayıtları ve beklenmeyen Root CA denetimi için salt okunur özet ve geri alınabilir anahtarlar).
2. Kayıt defteri, DNS, ClearType, `.sst` içe aktarımları ve `Packages.xml` yedeklerini tek yerde yöneten merkezi `BackupManager` görünümü.
3. Fiziksel XP/Vista kurulumlarında çevrimdışı sürücü paketleriyle eşleştirme için PCI donanım kimliği (`VEN_`/`DEV_`) ve sürücü hazırlık denetleyicisi.
4. SSD 4K bölüm hizalama kontrolü ve güvenli eski depolama rehberi.
5. VM ve laboratuvar otomasyonu için mevcut `PackageInstaller` doğrulama zincirini kullanan katılımsız CLI profil çalıştırıcısı.
6. `GameAudioCompatManager`'daki PE başlık doğrulaması ve geri alma desenini kullanan oyun bazlı DirectDraw / Glide wrapper (`dgVoodoo2` / `DDrawCompat` benzeri) desteği.
7. Temiz Windows XP SP3 (`x86`/`x64`) ve Windows Vista SP2 (`x86`/`x64`) sanal makineleri üzerinde doğrulama matrisi.

---

## Üçüncü Parti Bildirimleri ve Lisans

LegacyLeon tarafından referans verilen harici kurulum paketleri, güncellemeler ve çalışma zamanları kendi üretici lisanslarına tabidir ve bu depoda yeniden dağıtılmaz. Ayrıntılar için [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) ve [`docs/THIRD_PARTY_COMPONENTS.md`](docs/THIRD_PARTY_COMPONENTS.md) dosyalarına bakın.

LegacyLeon'un kendi kaynak kodu [MIT Lisansı](LICENSE) altında yayınlanmıştır.
