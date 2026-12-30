# LegacyLeon

**[English](README.md) | [Türkçe](README_TR.md)**

One `.NET 4.0` binary. Zero third-party runtime bloat. Offline-first recovery and provisioning for **Windows XP SP3 (x86), XP SP2 (x64), and Vista SP2 (x86/x64)**, engineered properly.

[![Build LegacyLeon](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml/badge.svg)](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml)
![.NET Framework 4.0](https://img.shields.io/badge/.NET%20Framework-4.0-512BD4)
![PE Subsystem 5.01](https://img.shields.io/badge/PE%20Subsystem-5.01%20(XP%2FVista)-0ea5e9)
![Zero Runtime Deps](https://img.shields.io/badge/runtime%20deps-0%20third--party-0d9488)
![MIT License](https://img.shields.io/badge/license-MIT-22c55e)

No browser required on the target machine. No Electron. No unverified batch scripts cobbled together from dead links. LegacyLeon ships as a single `PE Subsystem 5.01` WinForms executable paired with **`LegacyLeon-PORT`**, a built-in PowerShell 5.1 USB kit builder that pulls official upstream installers from Windows 10/11, verifies `SHA-256` and `Authenticode`, and stamps `Packages.xml` before you ever touch legacy hardware.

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

<sub>Screenshots captured on a modern Windows host; OS-gated modules reflect host eligibility.</sub>

---

## `LegacyLeon-PORT`: Offline USB Kit in 3 Steps

Prepare a verified offline USB drive on any modern Windows 10/11 machine using built-in PowerShell 5.1+. No extra tools, no Chocolatey, no repo bloat.

1. **Pull official upstream packages into a profile** (preview anytime with `-DryRun`):
   ```powershell
   # Interactive menu (double-click friendly)
   .\LegacyLeon-PORT.cmd

   # Direct profile targeting a USB drive
   .\LegacyLeon-PORT.ps1 -Profile minimal -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 -Profile gaming  -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 -Profile all     -OutputDir E:\LegacyLeon\tools
   .\LegacyLeon-PORT.ps1 --profile all --dry-run
   ```
2. **Verify and stamp `Packages.xml`:** `LegacyLeon-PORT` reads `tools\packages\Packages.xml` as its single source of truth, checks binary headers (rejecting HTML/Cloudflare challenge pages), prints a `SHA-256` + `Get-AuthenticodeSignature` table, and writes hashes into `Packages.xml` only after bulk confirmation (creating `Packages.xml.bak` first). Any Cloudflare-gated or Update Catalog item is skipped cleanly and printed in one browser-download checklist at the end.
3. **Provision offline:** Plug the USB drive into the target XP SP3 or Vista SP2 machine and run `LegacyLeon.exe` as Administrator.

> **Redistribution note:** Zero third-party executables or proprietary Microsoft binaries are hosted in this repository. `LegacyLeon-PORT` fetches packages directly from official upstream vendors onto your own machine under each vendor's license.

---

## Engineering Architecture

LegacyLeon consolidates dead-OS recovery into one portable executable built around three hard rules:

- **Zero third-party runtime dependencies:** Custom Frutiger Aero rendering (`AeroTheme`, `AeroCard`, `AeroButton`, `AeroTabStrip`, `AeroProgressBar`) runs purely on `System.Drawing` / GDI+ with double buffering, `GraphicsState` clipping cleanup, zero-dimension guards, and cached `Segoe UI` -> `Tahoma` / `Consolas` -> `Courier New` fallback for clean XP installs.
- **Strict verification before execution:** `PackageInstaller.ValidatePackage()` blocks any catalog package in `tools/packages/Packages.xml` that fails OS, Service Pack, CPU architecture, language, minimum file size, PE machine header, or `SHA256Managed` digest checks (empty hashes are rejected). When `SignatureRequired="true"`, `WinVerifyTrust` must return `ERROR_SUCCESS (0)` with full certificate-chain and revocation checks; untrusted roots, self-signed, expired, revoked, and tampered binaries are rejected (fail-closed). Only explicit revocation-unreachable errors (`CERT_E_REVOCATION_FAILURE`, `CRYPT_E_REVOCATION_OFFLINE`, `CRYPT_E_NO_REVOCATION_CHECK`) fall back to a strict offline chain pass that still requires `ERROR_SUCCESS (0)` against `LocalMachine\Root` and logs an explicit CRL-unverified warning.
- **Dual-layer OS gating and rollback:** OS, Service Pack, architecture, and Administrator checks run in both the UI and every backend module. Registry, certificate, DNS, ClearType, and game-audio operations save timestamped backups under `tools/backups/` (or `_LegacyLeon_DSOAL_Backup/`) before mutating state.

---

## Capabilities

- **Root CAs, `.sst` Import, SHA-2 & Honest TLS 1.2 (`CertManager`):** Installs byte-verified embedded root certificates (**ISRG Root X1** `CABD2A79...`, **DigiCert Global Root G2** `DF3C24F9...`, **Sectigo USERTrust RSA** `2B8F1B57...`) into `LocalMachine\Root`, extracts and explicitly invokes `updroots.exe` / allowlisted `.sst` import (`roots.sst`/`authroots.sst`, never `delroots.sst`) for `rootsupd.exe`, includes a one-click `SoftwareDistribution\Download` Windows Update cache reset (`wuauserv`/`BITS`), imports offline `.sst` certificate stores (`WindowsRoot.sst` / `WindowsIntermediate.sst`) via `.NET 4.0` `X509Certificate2Collection.Import()` with thumbprint backup and rollback of newly added entries, writes `SCHANNEL` TLS 1.1/1.2 plus `.NET` `SchUseStrongCrypto` and WinHTTP `DefaultSecureProtocols` (`0x00000A80`), and checks OS-level TLS 1.2 (`KB4019276` / `schannel.dll`, short-circuiting WMI when patched), Vista build `6002`/`6003` + `KB4499180` (BlueKeep), and SHA-2 code-signing readiness (`KB4474419` / `KB968730`-`KB4471997`). Reports `[ETKİN]`, `[KISMİ - KB4019276 GEREKLİ]`, or `[PASİF]` for TLS 1.2 and `[SHA-2 HAZIR]` / `[SHA-2 EKSİK]` for SHA-2. POSReady 2009 stays gated to 32-bit XP SP3.
- **CMOS Clock-Skew Recovery & Pure SNTP (`SystemTimeManager`):** Detects implausible system dates caused by dead CMOS batteries and runs dependency-free RFC 4330 UDP:123 SNTP drift checks. `SetSystemTime` writes execute only after explicit administrator confirmation and log old/new UTC timestamps and delta.
- **XML-Manifest Orchestration & SHA-256 Helper (`PackageCatalog`, `PackageInstaller`):** 18-entry `tools/packages/Packages.xml` manifest shared with `LegacyLeon-PORT` (including optional Vista SP2 `KB4474419` and `KB4499180`), declaring OS/SP, architecture, language, silent arguments, exit codes (`3010` reboot-required, `2359302` already-installed), `SHA-256`, and signature policy. Includes `[YENİLE]` rescan and an in-app SHA-256 approval dialog (file size, digest, Authenticode signer, PE arch, automatic `Packages.xml.bak`).
- **Sanitized Diagnostics & Compact Console (`SystemReportExporter`, `MainForm`):** Exports OS, runtime, certificate, clock, network, DNS, and package state to `.md` or `.txt` (or clipboard) with PII sanitization enabled by default (redacts hostname, username, profile paths, and non-public IPv4 addresses). Collapsible bottom log console fits `800x600`, saves `.log`/`.txt`, and surfaces stage progress in `AeroProgressBar`.
- **Browsers, Runtimes & System Updates (`BrowserInstaller`, `RuntimeOrchestrator`, `ArchiveUtilityManager`, `MediaRuntimeManager`, `ImageViewerManager`, `FileSystemManager`, `SystemUpdateManager`):** SSE2-aware (`IsProcessorFeaturePresent(10)`) browser advisor recommending **Supermium** (SSE2 CPUs), **Mypal 78 / 68**, or **Mypal 78 `-sse`** (`LegacyLeon-PORT -Sse1`) for Pentium III / Athlon XP; detached launch for portable `mypal.exe` and pinned **SumatraPDF `3.1.2`** (`PE 5.01`, last XP/Vista release); VC++ 2005-2019 legacy chain (notes `14.28.29213` as last XP SP3 build), DirectX 9.0c (isolated temp extract + cleanup, checks both `System32` and `SysWOW64` on x64), `.NET 3.5 SP1` and `4.0`, **7-Zip** (`x86`/`x64`, opt-in associations with Vista `UserChoice` warning and interactive install mode), **LAV Filters** (pinned to `0.70.2` on XP SP3 / XP x64 SP2, blocking `0.71.0+`), **OpenAL 1.1**, **XNA Framework 4.0**, **IrfanView** (user-supplied, reversible associations), **exFAT (`KB955704`)** using base `InstallLanguage` LCID and post-install MUI checks, **MS17-010 (`KB4012598`)** with numeric `srv.sys` verification, and **Windows Installer 4.5 (`KB942288`)**.
- **Hardware, Kernel, Display, Audio & DirectDraw (`KernelTweaks`, `DisplayTweaks`, `ThemeManager`, `GameAudioCompatManager`, `GameGraphicsCompatManager`):** SATA AHCI registry preparation, INF/SYS PE architecture validation with `[DefaultInstall]` guard (blocks PnP INFs from silent `ExitCode=0` no-op), read-only **PCI/PnP missing-driver inspector** (`PCI\VEN_...&DEV_...`, USB 3.0 `xHCI` warning, zero auto-install), reversible Vista-only fluidity/RAM toggles (`SysMain`, `WSearch`, `Sidebar`), 32-bit PAE (`boot.ini`/BCD) and `PatchPAE2` launcher (blocked on x64), Vista SP2 x64 Extended Kernel launcher (strictly Vista SP2 x64), legacy service tweaks (`cisvc`, `ERSvc`, `MenuShowDelay`), ClearType via `SystemParametersInfo` with XML backup/restore, XP `.theme`/`.msstyles` import without patching `uxtheme.dll`, optional `.ttf`/`.otf` font import protecting core system fonts, per-game PE-matched **DSOAL** + OpenAL Soft 3D audio deployment, and per-game x86 **`cnc-ddraw v7.1.0.0`** (`PE 5.01`) DirectDraw wrapper deployment with rollback (both hard-blocked from `System32`/`SysWOW64`).
- **Network & Adapter-Scoped DNS (`NetworkDiagnostics`, `DnsManager`):** XP/Vista wireless adapter, driver, and service inspection (`WZCSVC`/`Wlansvc`), plus adapter-specific IPv4 DNS management via WMI `Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder` with XML backup/restore that leaves IP, subnet mask, gateway, and DHCP state untouched.

---

## Compatibility & Verification

| Target / Constraint | Specification |
| :--- | :--- |
| **Target OS** | Windows XP SP3 (`x86`), XP SP2 (`x64`), and Vista SP2 (`x86`/`x64`) |
| **Runtime Target** | `.NET Framework 4.0` (`Client Profile` or `Full`), zero `.NET 4.5+` APIs |
| **PE Configuration** | `AnyCPU`, `SubsystemVersion = 5.01`, `HighEntropyVA = false`, `useLegacyV2RuntimeActivationPolicy="true"` |
| **Privilege Model** | Embedded `app.manifest` (`requireAdministrator`) plus per-module admin checks |
| **Concurrency** | `ThreadPool` async scanning, serialized execution (`_isBusy`), `BeginInvoke`, `FormClosing` guard |
| **Process Safety** | Async stdout/stderr streaming with timeout in `ProcessRunner.ExecuteSystemCommand`, quoted paths |
| **Display & Layout** | Double-buffered GDI+ (`GraphicsState` save/restore), audited across `800x600`, `1024x768`, `1280x720`, `1366x768` |

CI-verified on `windows-latest` targeting `.NET Framework 4.0` and `PE Subsystem 5.01`; bare-metal XP SP3 and Vista SP2 VM matrix is tracked for `v1.3`. LegacyLeon prepares offline compatibility and applies historical updates; end-of-life Windows installations should remain isolated from untrusted networks.

See [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) for the per-feature OS matrix.

---

## Build from Source

No pre-installed `.NET 4.0` targeting pack is needed. Reference assemblies restore through `Microsoft.NETFramework.ReferenceAssemblies.net40` (`1.0.3`, `PrivateAssets="all"`):

```powershell
msbuild LegacyLeon/LegacyLeon.csproj /t:Restore /p:Configuration=Release
msbuild LegacyLeon/LegacyLeon.csproj /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false
```

Outputs land in `LegacyLeon/bin/Release/`. For manual offline placement rules, see [`LegacyLeon/tools/README.md`](LegacyLeon/tools/README.md) and [`docs/OFFLINE_PACKAGE_GUIDE.md`](docs/OFFLINE_PACKAGE_GUIDE.md).

---

## Project Structure

```text
LegacyLeon/
├── .github/workflows/build.yml   # Release build, PE 5.01, .NET 4.0, root-CA & PORT CI checks
├── docs/                         # Screenshots, compatibility matrix, offline guide
├── LegacyLeon-PORT.ps1           # PowerShell 5.1+ offline USB kit builder (reads Packages.xml)
├── LegacyLeon-PORT.cmd           # Double-click launcher for LegacyLeon-PORT.ps1
├── LegacyLeon/
│   ├── Controls/                 # AeroButton, AeroCard, AeroProgressBar, AeroTabStrip
│   ├── Modules/                  # 20 backend modules (Cert, Time, Report, Package, DNS, Kernel, Audio, Gfx, Display)
│   ├── Theme/AeroTheme.cs        # Palette, GDI+ helpers, XP font fallback cache
│   ├── tools/
│   │   ├── packages/Packages.xml # Single source of truth (18 catalog + 13 companion entries)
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

1. Security & triage tab for air-gapped lab hosts (SMBv1, AutoRun, Remote Registry, persistence entries, unexpected Root CA audit with reversible toggles).
2. Centralized `BackupManager` snapshot/restore view covering registry, DNS, ClearType, `.sst` imports, and `Packages.xml` backups.
3. SSD 4K partition alignment check and safe legacy storage guidance.
4. Unattended CLI profile runner for scripted VM and lab provisioning via the existing `PackageInstaller` validation chain.
5. Per-game DirectDraw / Glide wrapper deployment (`dgVoodoo2` / `DDrawCompat` style) reusing `GameAudioCompatManager`'s PE matching and rollback pattern.
6. Bare-metal and VM verification matrix across clean Windows XP SP3 (`x86`), XP SP2 (`x64`), and Vista SP2 (`x86`/`x64`).

---

## Third-Party Notices & License

External installers, updates, and runtimes referenced by LegacyLeon remain governed by their respective vendor licenses and are not redistributed in this repository. See [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) and [`docs/THIRD_PARTY_COMPONENTS.md`](docs/THIRD_PARTY_COMPONENTS.md).

LegacyLeon's own source code is released under the [MIT License](LICENSE).

Release history: [CHANGELOG.md](CHANGELOG.md) | VM verification checklist: [docs/VM_TEST_CHECKLIST.md](docs/VM_TEST_CHECKLIST.md)
