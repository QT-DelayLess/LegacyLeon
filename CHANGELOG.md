# Changelog

All notable changes to LegacyLeon are documented here. Entries correspond directly to repository commits on `main`.

## v1.3.0 (2026-12-29)

- Excluded `delroots.sst` and `disallowed*.sst` when importing roots from extracted `rootsupd.exe` archives; restricted fallback import to `roots.sst` and `authroots.sst`.
- Corrected Windows XP x64 Service Pack compatibility handling (`XP SP3 (x86)`, `XP SP2 (x64)`, and `Vista SP2`).
- Isolated DirectX 9.0c extraction to a per-run GUID temporary directory with exit-code checking and cleanup, and added a 15-minute timeout to `ProcessRunner.ExecuteTool`.
- Added Windows Vista build `6002`/`6003` display, optional `KB4474419` and `KB4499180` catalog entries (18 total `<Package>` entries), Windows Update cache reset (`wuauserv`/`BITS`), USB 3.0 `xHCI` detection in PCI scanning, and reversible Vista-only usability toggles (`SysMain`, `WSearch`, Sidebar).
- Added pinned XP/Vista-compatible `SumatraPDF 3.1.2` (`PE Subsystem 5.01`, detached launch) and per-game `cnc-ddraw v7.1.0.0` (`PE Subsystem 5.01`) wrapper deployment with `_LegacyLeon_GfxWrapper_Backup\` rollback and Vista DirectPlay LAN note; recorded Xbox 360 Controller `1.2` as a manual entry after official Microsoft links returned HTTP 404.
- Bumped assembly, UI, `SystemReportExporter`, and `LegacyLeon-PORT` version to `1.3.0.0` and updated documentation and compatibility matrix.

## v1.2.3 (2026-12-29)

- Fixed 5 XP SP3 and Vista SP2 runtime bugs: `reg export` without `/y` for XP `reg.exe` v3.0, direct `rootsupd.exe` execution, detached portable Mypal launch to avoid locking `_isBusy`, `[DefaultInstall]` guard before SetupAPI INF execution, and cache-only CRL checks during UI scans.
- Improved MUI `InstallLanguage` detection for exFAT, SSE2 detection with `MYPAL78_SSE` guidance, WOW64 `d3dx9_43.dll` checking, WinHTTP `DefaultSecureProtocols` configuration, DPI scaling, and `Common-Controls` v6 manifest support.
- Added read-only SHA-2 code-signing readiness checks and a read-only PCI missing-driver inspector (`Win32_PnPEntity` error devices).
- Bumped version to `1.2.3.0` and updated documentation.

## v1.2.2 (2026-12-28)

- Enforced strict `WinVerifyTrust` certificate chain validation in `PackageInstaller`, distinguishing offline CRL unreachability from untrusted/self-signed/invalid chains.
- Added `KB4019276` and `schannel.dll` checks in `CertManager` for honest 3-state TLS 1.2 status (`[ETKİN]`, `[KISMİ - KB4019276 GEREKLİ]`, `[PASİF]`).
- Bumped version to `1.2.2.0` and aligned README descriptions with actual verification behavior.

## v1.2.1 (2026-12-28)

- Added `LegacyLeon-PORT` (`LegacyLeon-PORT.ps1` and `LegacyLeon-PORT.cmd`) offline USB kit builder powered by PowerShell 5.1+ with `minimal`, `gaming`, and `all` profiles plus `-DryRun`.
- Included `LegacyLeon-PORT` in the GitHub Actions `LegacyLeon-Portable.zip` artifact and updated technical READMEs.

## v1.2.0 (2026-12-26)

- Split `MainForm.cs` into modular partial files (`MainForm.Tab1..5.cs`).
- Added `[YENİLE]` rescan and an in-app SHA-256 / Authenticode `Packages.xml` approval helper (with `.bak` backup).
- Added collapsible activity log toolbar and `.log`/`.txt` export.
- Added offline `.sst` certificate store import with pre-import thumbprint backup.
- Added pure UDP:123 SNTP clock-skew detection and admin-confirmed time sync (`SystemTimeManager`).
- Added sanitized `.md`/`.txt` system and compatibility report export (`SystemReportExporter`).

## v1.1.0 (2026-12-26)

- Initial public 5-tab release targeting `.NET Framework 4.0` (`PE Subsystem 5.01`) with `useLegacyV2RuntimeActivationPolicy="true"` and zero third-party runtime dependencies.
- Added native GDI+ Frutiger Aero controls (`AeroTheme`, `AeroButton`, `AeroCard`, `AeroTabStrip`, `AeroProgressBar`), verified embedded root CAs (`ISRG Root X1`, `DigiCert Global Root G2`, `Sectigo USERTrust RSA`), XML package catalog (`Packages.xml`), browser/runtime/hardware/network modules, WMI DNS backup/restore, per-game DSOAL deployment/rollback, MIT license, and GitHub Actions CI.
