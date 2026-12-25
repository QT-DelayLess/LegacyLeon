# LegacyLeon

[![Build LegacyLeon](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml/badge.svg)](https://github.com/QT-DelayLess/LegacyLeon/actions/workflows/build.yml)
![Target](https://img.shields.io/badge/.NET%20Framework-4.0-512BD4)
![Subsystem](https://img.shields.io/badge/PE%20Subsystem-5.01%20(XP%2FVista)-0ea5e9)
![License](https://img.shields.io/badge/license-MIT-22c55e)

Offline-first Windows Forms utility for provisioning clean **Windows XP SP3 (x86)** and **Windows Vista SP2 (x86/x64)** installations without third-party runtime dependencies.

> **Security notice:** Windows XP and Windows Vista are end-of-life operating systems. LegacyLeon helps configure compatibility settings and apply historical updates (such as KB955704, KB942288, and KB4012598 / MS17-010), but it does not make unsupported Windows versions safe for general exposure to untrusted networks.

---

## Features (5 Tabs)

| Tab | Capabilities |
| :--- | :--- |
| **1. First Aid & Network** | Embedded Root CA import (ISRG Root X1, DigiCert Global Root G2, USERTrust RSA), `rootsupd.exe` runner, SCHANNEL TLS 1.1/1.2 + `.NET StrongCrypto` with live status, POSReady 2009 registry key (XP SP3 x86 only) with live status, Legacy Update launcher, exFAT (`KB955704`) with MUI checks, MS17-010 (`KB4012598`) with numeric `srv.sys` verification, Windows Installer 4.5 (`KB942288`), WPA2 / adapter diagnostics (`WZCSVC`/`Wlansvc` + WMI), and IPv4 DNS profile manager with XML backup/restore. |
| **2. Modern Browsers** | OS/RAM/architecture-aware recommendation plus offline launchers and release links for Supermium and Mypal 68. |
| **3. Libraries & Multimedia** | Async runtime scanner, DirectX 9.0c (June 2010), VC++ AIO/individual installers, `.NET 3.5 SP1` & `4.0` chain, 7-Zip (`x86`/`x64`, opt-in associations), LAV Filters (enforces `0.70.2` on XP SP3), OpenAL 1.1, XNA Framework 4.0 (`xnafx40_redist.msi`), IrfanView (user-supplied, reversible associations), and per-game DSOAL + OpenAL Soft deployment/rollback (PE-checked, never touches `System32`/`SysWOW64`). |
| **4. Hardware & Extended Kernel** | Registry-backed SATA AHCI prep and INF/SYS validation, 32-bit PAE (`boot.ini`/BCD) and `PatchPAE2` launcher (blocked on x64), Vista Extended Kernel launcher (strictly Vista SP2 x64 only), and legacy service tweaks (`cisvc`, `ERSvc`, `MenuShowDelay`). |
| **5. Visual Modernization** | ClearType & standard font smoothing via `SystemParametersInfo` with XML backup/restore, Windows XP `.theme`/`.msstyles` importer (no `uxtheme.dll` patching), and optional `.ttf`/`.otf` font importer with core system font protection. |

All rendering uses native `System.Drawing` / GDI+ with double buffering and automatic `Segoe UI → Tahoma` / `Consolas → Courier New` font fallback for Windows XP.

---

## Offline-First & Package Validation Model

LegacyLeon does not bundle proprietary Microsoft updates, third-party installers, or unofficial themes, and it does not download and execute binaries automatically.

1. Place official offline installers under `tools/` following [`LegacyLeon/tools/README.md`](LegacyLeon/tools/README.md).
2. For catalog-managed packages, compute each installer's SHA-256 hash and fill in the `SHA256` attribute in [`LegacyLeon/tools/packages/Packages.xml`](LegacyLeon/tools/packages/Packages.xml).
3. Before launching a catalog package, `PackageInstaller.ValidatePackage()` checks OS, Service Pack, CPU architecture, language, minimum file size, PE header architecture, SHA-256 (`SHA256Managed`), and Authenticode signature (`WinVerifyTrust`, when `SignatureRequired="true"`). Empty hashes are never treated as valid.

---

## Compatibility Baseline

- **Target runtime:** `.NET Framework 4.0` (`Client Profile` or `Full`), compiled strictly against `Microsoft.NETFramework.ReferenceAssemblies.net40` (`1.0.3`, build-time only).
- **PE settings:** `AnyCPU`, `SubsystemVersion = 5.01`, `HighEntropyVA = false`, `useLegacyV2RuntimeActivationPolicy="true"`.
- **Elevation:** Embedded `app.manifest` requests Administrator privileges (`requireAdministrator`).
- **Low-resolution UI:** Verified across `800×600`, `1024×768`, `1280×720`, and `1366×768`.

See [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) for the per-feature OS matrix.

---

## Building from Source

Requires Visual Studio / MSBuild with NuGet restore support (no pre-installed `.NET 4.0` targeting pack needed):

```powershell
msbuild LegacyLeon/LegacyLeon.csproj /t:Restore /p:Configuration=Release
msbuild LegacyLeon/LegacyLeon.csproj /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false
```

Output is written to `LegacyLeon/bin/Release/LegacyLeon.exe` along with `LegacyLeon.exe.config` and `tools/`.

---

## Documentation & Licensing

- [`docs/OFFLINE_PACKAGE_GUIDE.md`](docs/OFFLINE_PACKAGE_GUIDE.md) — Preparing the `tools/` folder and SHA-256 digests
- [`docs/COMPATIBILITY_MATRIX.md`](docs/COMPATIBILITY_MATRIX.md) — OS and architecture gating rules
- [`docs/THIRD_PARTY_COMPONENTS.md`](docs/THIRD_PARTY_COMPONENTS.md) — External component reference
- [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) — License notices for external software
- [`LICENSE`](LICENSE) — MIT License (LegacyLeon source code)

---

## v1.2 Roadmap

- Optional one-click system compatibility report export (OS, RAM, TLS/POSReady, installed runtimes, adapters) from the log toolbar.
- Built-in local file picker helper to compute SHA-256 digests and copy ready-to-paste `Packages.xml` entries.
- End-to-end verification logs on clean Windows XP SP3 x86 and Windows Vista SP2 x86/x64 virtual machines.
