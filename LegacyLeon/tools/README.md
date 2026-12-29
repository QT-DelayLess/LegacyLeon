# LegacyLeon — Offline Tools & Package Directory (`tools/`)

This directory holds optional offline installers, redistributables, `.sst` trust stores, and the XML package manifest used by LegacyLeon. No proprietary Microsoft binaries, leaked themes, or non-redistributable freeware are committed to the repository.

## Automated USB Preparation (`LegacyLeon-PORT`)

On a modern Windows 10/11 PC (built-in PowerShell 5.1+, zero external dependencies), run `LegacyLeon-PORT.cmd` or:

```powershell
# Preview official upstream URLs and target paths without downloading
.\LegacyLeon-PORT.ps1 -Profile all -DryRun

# Build a profile directly into a USB drive's tools\ folder
.\LegacyLeon-PORT.ps1 -Profile minimal -OutputDir E:\LegacyLeon\tools
.\LegacyLeon-PORT.ps1 -Profile gaming  -OutputDir E:\LegacyLeon\tools
.\LegacyLeon-PORT.ps1 -Profile all     -OutputDir E:\LegacyLeon\tools
```

`LegacyLeon-PORT` reads `tools\packages\Packages.xml` as its single source of truth, pulls directly from official upstream vendors, verifies `SHA-256` and `Get-AuthenticodeSignature`, updates `Packages.xml` only on bulk confirmation (creating `Packages.xml.bak` first), and prints a consolidated list of browser-only downloads (Microsoft Update Catalog, Cloudflare-protected links, IrfanView, VC++, DSOAL).

## Central Package Manifest & Integrity Policy

Catalog-managed packages are declared in:

- `tools/packages/Packages.xml`

1. Download the official installer from the vendor URL listed in `Packages.xml`.
2. Place the file into the matching subfolder under `tools/`.
3. Compute its SHA-256 hash (for example `Get-FileHash <file> -Algorithm SHA256` or `CertUtil -hashfile <file> SHA256`).
4. Paste the 64-character hex digest into the `SHA256="..."` attribute in `tools/packages/Packages.xml`.

LegacyLeon refuses to execute catalog-managed packages with missing files, empty `SHA256=""` digests, mismatched hashes, incompatible PE architectures, or missing Authenticode signatures (when `SignatureRequired="true"`).

## Directory Layout & Expected File Names

```text
tools/
├── packages/
│   └── Packages.xml
├── certs/
│   └── WindowsRoot.sst                   (Generated via certutil -generateSSTFromWU)
├── rootsupd.exe                          (Microsoft Root Certificates Update, optional)
├── LegacyUpdate.exe                      (or LegacyUpdateSetup.exe from legacyupdate.net)
├── supermium_installer.exe               (Supermium Chromium backport installer)
├── mypal68_installer.exe                 (or tools\mypal\mypal.exe - Mypal 68)
├── directx/
│   └── DXSETUP.exe                       (or tools\directx_jun2010_redist.exe)
├── vcredist/                             (or single tools\vcredist_aio.exe)
│   ├── vcredist2005_x86.exe
│   ├── vcredist2008_x86.exe
│   ├── vcredist2010_x86.exe
│   ├── vcredist2012_x86.exe
│   ├── vcredist2013_x86.exe
│   └── vcredist2019_x86.exe
├── dotnetfx35.exe                        (.NET Framework 3.5 SP1 standalone installer)
├── dotNetFx40_Full_x86_x64.exe           (.NET Framework 4.0 Full standalone installer)
├── storage/
│   └── stor_ahci.inf                     (SATA AHCI / NVMe storage INF driver)
├── pae/
│   └── PatchPAE2.exe                     (32-bit XP/Vista kernel PAE patcher)
├── extended_kernel/
│   └── setup.exe                         (win32ss Vista SP2 x64 Extended Kernel)
├── updates/
│   ├── XP/
│   │   ├── WindowsXP-KB955704-v3-x86-ENU.exe
│   │   ├── WindowsXP-KB955704-v3-x86-TRK.exe
│   │   ├── WindowsXP-KB4012598-x86-Custom-ENU.exe
│   │   └── WindowsXP-KB942288-v3-x86.exe
│   └── Vista/
│       ├── Windows6.0-KB4012598-v2-x86.msu
│       ├── Windows6.0-KB4012598-v2-x64.msu
│       ├── Windows6.0-KB4474419-v3-x86.msu  (Optional SHA-2 rollup, 6002 -> 6003)
│       ├── Windows6.0-KB4474419-v3-x64.msu
│       ├── Windows6.0-KB4499180-x86.msu     (Optional BlueKeep RDP fix)
│       └── Windows6.0-KB4499180-x64.msu
├── utilities/
│   ├── 7zip/
│   │   ├── 7z-x86.exe
│   │   └── 7z-x64.exe
│   ├── SumatraPDF/
│   │   └── SumatraPDF.exe                (Pinned v3.1.2, PE 5.01 — last XP/Vista release)
│   └── IrfanView/
│       ├── iview476_setup.exe
│       └── iview476_x64_setup.exe
├── graphics/
│   └── cnc-ddraw/
│       └── ddraw.dll                     (Pinned v7.1.0.0 x86, PE 5.01)
├── drivers/
│   └── xbox360/                          (Manual only: Xbox360_32Eng.exe / Xbox360_64Eng.exe)
├── multimedia/
│   ├── LAV/
│   │   └── LAVFilters-0.70.2-Installer.exe
│   ├── OpenAL/
│   │   └── oalinst.exe
│   └── XNA/
│       └── xnafx40_redist.msi
├── audio/
│   └── DSOAL/
│       ├── x86/
│       │   ├── dsound.dll
│       │   ├── dsoal-aldrv.dll
│       │   └── soft_oal.dll
│       └── x64/
│           ├── dsound.dll
│           ├── dsoal-aldrv.dll
│           └── soft_oal.dll
├── themes/                               (User-supplied extracted XP .theme/.msstyles folders)
└── backups/                              (Created automatically for registry/file backups)
```

When an installer binary is not present locally, LegacyLeon provides direct links to the official vendor download pages.
