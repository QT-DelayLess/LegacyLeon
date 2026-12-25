# LegacyLeon

**[English](README.md) | [Türkçe](README_TR.md)**

An all-in-one, offline-first provisioning, TLS/root-certificate recovery, and runtime orchestration suite for **Windows XP SP3 (32/64-bit)** and **Windows Vista SP2 (32/64-bit)** built with C#, Windows Forms, and native GDI+ with zero third-party runtime dependencies.

[![Build LegacyLeon](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml/badge.svg)](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml)
![.NET Framework 4.0](https://img.shields.io/badge/.NET%20Framework-4.0-512BD4)
![PE Subsystem 5.01](https://img.shields.io/badge/PE%20Subsystem-5.01%20(XP%2FVista)-0ea5e9)
![Zero Runtime Deps](https://img.shields.io/badge/runtime%20deps-0%20third--party-0d9488)
![MIT License](https://img.shields.io/badge/license-MIT-22c55e)

> **Security notice:** Windows XP and Windows Vista are end-of-life operating systems. LegacyLeon automates compatibility setup and applies specific historical updates (such as KB955704, KB942288, and KB4012598 / MS17-010), but it does not make unsupported Windows installations safe for general use on untrusted networks.

---

## Screenshots

![LegacyLeon First Aid and Network Overview](docs/tab-overview.png)

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/tab-browsers-runtimes.png" alt="LegacyLeon Libraries and Multimedia tab" width="100%" /><br />
      <sub><strong>Tab 3: Libraries &amp; Multimedia</strong> (runtime detection, .NET chain, 7-Zip catalog status)</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/tab-tweaks-audio.png" alt="LegacyLeon Visual Modernization tab" width="100%" /><br />
      <sub><strong>Tab 5: Visual Modernization</strong> (ClearType API state, XP themes, protected font import)</sub>
    </td>
  </tr>
</table>

<sub>Captured on a modern Windows host for layout verification, so OS-gated cards intentionally display disabled states and live registry checks report inactive status.</sub>

---

## Why LegacyLeon? / Architecture

Fresh Windows XP SP3 and Vista SP2 installs fail at almost every modern task: expired trust stores block HTTPS, `SCHANNEL` defaults leave TLS 1.2 off, missing runtime chains prevent software from starting, and modern packages rely on tools that no longer target NT 5.1/6.0. Most existing scripts scatter these steps across unverified batch files.

LegacyLeon consolidates provisioning into a single portable WinForms executable structured around three constraints:

- **Zero third-party runtime dependencies:** Custom Frutiger Aero rendering (`AeroTheme`, `AeroCard`, `AeroButton`, `AeroTabStrip`, `AeroProgressBar`) uses only `System.Drawing` / GDI+ with double buffering, `GraphicsState` clipping cleanup, zero-dimension guards, and cached `Segoe UI` -> `Tahoma` / `Consolas` -> `Courier New` font fallback for clean XP systems.
- **Offline-first with strict verification:** No external binary is downloaded or executed silently. Every catalog-managed package in `tools/packages/Packages.xml` is checked by `PackageInstaller.ValidatePackage()` against OS, Service Pack, CPU architecture, language, minimum file size, PE machine header, `SHA256Managed` digest (empty hashes are always rejected), and Win32 `WinVerifyTrust` Authenticode signatures when `SignatureRequired="true"`.
- **Dual-layer OS gating and backups:** Operating system, Service Pack, architecture, and Administrator checks run both when enabling UI buttons and inside each backend module. Registry and file mutations write timestamped backups to `tools/backups/` (or game-local `_LegacyLeon_DSOAL_Backup/`) before touching system state.

---

## Core Capabilities

- **Root Certificate, `.sst` Import & TLS 1.2 Recovery (`CertManager`):** Imports embedded, verified root certificates (**ISRG Root X1** `CABD2A79...`, **DigiCert Global Root G2** `DF3C24F9...`, **Sectigo USERTrust RSA** `2B8F1B57...`) into `LocalMachine\Root`, runs `rootsupd.exe` if supplied, imports offline `.sst` serialized certificate stores (`WindowsRoot.sst` / `WindowsIntermediate.sst`) via `.NET 4.0` `X509Certificate2Collection.Import()` with pre-import thumbprint backup and rollback of newly added entries, configures `SCHANNEL` TLS 1.1/1.2 plus `.NET` `SchUseStrongCrypto`, and displays live `[ETKİN]` / `[PASİF]` status for TLS 1.2 and POSReady 2009 (restricted to 32-bit XP SP3).
- **CMOS Clock-Skew Check & SNTP Sync (`SystemTimeManager`):** Flags implausible system dates common after depleted CMOS batteries and runs pure UDP:123 SNTP (RFC 4330) drift checks with zero external dependencies. System clock updates via `SetSystemTime` require explicit administrator confirmation and log old/new UTC timestamps and delta.
- **XML-Manifest Package Orchestration & SHA-256 Helper (`PackageCatalog`, `PackageInstaller`):** 14-entry `tools/packages/Packages.xml` manifest declaring target OS/SP, architecture, language, silent arguments, expected exit codes (`3010` reboot-required, `2359302` already-installed), `SHA-256`, and signature policy. Includes a `[YENİLE]` rescan trigger and an in-app SHA-256 & `Packages.xml` approval dialog that displays file size, `SHA256Managed` digest, Authenticode signer, and PE architecture, writing updates only on explicit confirmation after creating `Packages.xml.bak` and a timestamped copy under `tools/backups/`.
- **System Report Exporter & Compact Console (`SystemReportExporter`, `MainForm`):** Exports OS, runtime, certificate, clock, network, DNS, and package status to `.md` or `.txt` (or clipboard) with PII sanitization enabled by default (masks hostname, username, user profile paths, and non-public IPv4 addresses). The bottom activity log supports collapse/expand for `800x600` displays, `.log`/`.txt` saving, and stage status text in `AeroProgressBar`.
- **Browser, Runtime & Utility Provisioning (`BrowserInstaller`, `RuntimeOrchestrator`, `ArchiveUtilityManager`, `MediaRuntimeManager`, `ImageViewerManager`, `FileSystemManager`, `SystemUpdateManager`):** Hardware-aware recommendation and offline launchers for **Supermium**, **Mypal 68**, and **Legacy Update**; VC++ 2005-2019 (last XP-supported builds), DirectX 9.0c (June 2010), `.NET 3.5 SP1` and `4.0`, **7-Zip** (`x86`/`x64`, opt-in associations and optional interactive install mode), **LAV Filters** (enforces `0.70.2` on XP SP3 and blocks `0.71.0+`), **OpenAL 1.1**, **XNA Framework 4.0** (`xnafx40_redist.msi`), **IrfanView** (user-supplied, reversible associations), **exFAT (`KB955704`)** with XP MUI checks, **MS17-010 (`KB4012598`)** with numeric `srv.sys` verification, and **Windows Installer 4.5 (`KB942288`)**.
- **Hardware, Kernel & Audio Compatibility (`KernelTweaks`, `DisplayTweaks`, `ThemeManager`, `GameAudioCompatManager`):** SATA AHCI registry preparation and INF/SYS PE architecture validation, 32-bit PAE (`boot.ini`/BCD) and `PatchPAE2` launcher (blocked on x64), Vista SP2 x64 Extended Kernel launcher (strictly Vista SP2 x64), legacy service tweaks (`cisvc`, `ERSvc`, `MenuShowDelay`), ClearType and font smoothing via `SystemParametersInfo` with XML backup/restore, XP `.theme`/`.msstyles` import without patching `uxtheme.dll`, optional `.ttf`/`.otf` font import protecting core system fonts, and per-game **DSOAL** + OpenAL Soft 3D audio deployment with PE header matching and rollback (hard-blocked from `System32`/`SysWOW64`).
- **Network & DNS Diagnostics (`NetworkDiagnostics`, `DnsManager`):** XP/Vista-compatible adapter, driver, and wireless service inspection (`WZCSVC`/`Wlansvc`), plus adapter-specific IPv4 DNS management via WMI `Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder` with XML backup and restore without altering IP, subnet mask, gateway, or IP DHCP state.

---

## Compatibility & Engineering Constraints

| Constraint | Value / Implementation |
| :--- | :--- |
| **Target OS** | Windows XP SP3 (`x86`/`x64`) and Windows Vista SP2 (`x86`/`x64`) |
| **Runtime Target** | `.NET Framework 4.0` (`Client Profile` or `Full`), zero `.NET 4.5+` APIs (`Task.Run`, `HttpClient` not used) |
| **PE Configuration** | `AnyCPU`, `SubsystemVersion = 5.01`, `HighEntropyVA = false`, `useLegacyV2RuntimeActivationPolicy="true"` |
| **Privilege Model** | Embedded `app.manifest` (`requireAdministrator`) plus per-module admin checks |
| **Concurrency** | `ThreadPool` async scanning and serialized background execution (`_isBusy` lock, `BeginInvoke` marshaling, `FormClosing` guard) |
| **Process Safety** | Async stdout/stderr streaming with timeout in `ProcessRunner.ExecuteSystemCommand`, safe `WaitForExit` handling, quoted paths |
| **Display & DPI** | Double-buffered GDI+ rendering (`GraphicsState` save/restore), tested across `800x600`, `1024x768`, `1280x720`, and `1366x768` |

See [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) for the per-feature OS matrix.

---

## Build & Usage

Building requires Visual Studio or MSBuild with NuGet restore support. Build-time `.NET 4.0` reference assemblies are resolved via `Microsoft.NETFramework.ReferenceAssemblies.net40` (`1.0.3`, `PrivateAssets="all"`), so no pre-installed `.NET 4.0` targeting pack is required:

```powershell
msbuild LegacyLeon/LegacyLeon.csproj /t:Restore /p:Configuration=Release
msbuild LegacyLeon/LegacyLeon.csproj /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false
```

Build outputs are placed in `LegacyLeon/bin/Release/` (`LegacyLeon.exe`, `LegacyLeon.exe.config`, and `tools/`).

To prepare an offline `tools/` directory:

1. Place official vendor installers in the matching subfolders listed in [`LegacyLeon/tools/README.md`](LegacyLeon/tools/README.md).
2. Compute each file's SHA-256 hash (`Get-FileHash <file> -Algorithm SHA256` or `CertUtil -hashfile <file> SHA256`) and populate the `SHA256` attribute in [`LegacyLeon/tools/packages/Packages.xml`](LegacyLeon/tools/packages/Packages.xml).
3. Copy the folder to target XP/Vista media and run `LegacyLeon.exe` as Administrator.

See [`docs/OFFLINE_PACKAGE_GUIDE.md`](docs/OFFLINE_PACKAGE_GUIDE.md) for full packaging instructions.

---

## Project Structure

```text
LegacyLeon/
├── .github/workflows/build.yml   # Release build, PE 5.01, .NET 4.0, and root-cert CI check
├── docs/                         # Screenshots, compatibility matrix, offline guide
├── LegacyLeon/
│   ├── Controls/                 # AeroButton, AeroCard, AeroProgressBar, AeroTabStrip
│   ├── Modules/                  # 19 backend modules (Cert, Time, Report, Package, DNS, Kernel, Audio, Display)
│   ├── Theme/AeroTheme.cs        # Palette, GDI+ helpers, XP font fallback cache
│   ├── tools/
│   │   ├── packages/Packages.xml # Central 14-entry offline package manifest
│   │   └── README.md             # Expected offline directory layout
│   ├── App.config                # CLR v4 + legacy activation policy
│   ├── app.manifest              # requireAdministrator manifest
│   ├── LegacyLeon.csproj         # .NET 4.0, Subsystem 5.01, PackageReference metadata
│   ├── MainForm.cs               # Core shell, utility bar, async coordinator, collapsible log
│   └── MainForm.Tab1..5.cs       # Partial UI builders for the 5 provisioning tabs
├── LICENSE                       # MIT License
└── THIRD_PARTY_NOTICES.md        # External component licenses and redistribution rules
```

---

## Roadmap (`v1.3+` / `v2.0`)

1. Security & triage tab for air-gapped lab hosts (read-only audit and reversible toggles for SMBv1, AutoRun, Remote Registry, persistence entries, and unexpected Root CAs).
2. Centralized `BackupManager` snapshot/restore view covering registry, DNS, ClearType, `.sst` imports, and `Packages.xml` backups.
3. PCI Hardware ID (`VEN_`/`DEV_`) and driver readiness inspector for matching offline driver packs on bare-metal XP/Vista installs.
4. SSD 4K partition alignment check and safe legacy storage guidance.
5. Unattended CLI profile runner for scripted VM and lab provisioning using the existing `PackageInstaller` validation chain.
6. Per-game DirectDraw / Glide wrapper deployment (`dgVoodoo2` / `DDrawCompat` style) reusing `GameAudioCompatManager`'s PE header verification and rollback pattern.
7. Real hardware and VM verification matrix across clean Windows XP SP3 (`x86`/`x64`) and Windows Vista SP2 (`x86`/`x64`).

---

## Third-Party Notices & License

External installers, updates, and runtimes referenced by LegacyLeon are governed by their respective vendor licenses and are not redistributed in this repository. See [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) and [`docs/THIRD_PARTY_COMPONENTS.md`](docs/THIRD_PARTY_COMPONENTS.md).

LegacyLeon's own source code is released under the [MIT License](LICENSE).
