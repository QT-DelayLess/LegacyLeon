# OS & Architecture Compatibility Matrix (`docs/COMPATIBILITY_MATRIX.md`)

LegacyLeon enforces strict OS (`WindowsOsKind`), Service Pack (`wServicePackMajor`), and CPU architecture (`x86` vs `x64`) checks at both the UI layer (`MainForm`) and the execution layer (`PackageInstaller`, `FileSystemManager`, `SystemUpdateManager`, `KernelTweaks`, `ThemeManager`).

| Feature / Module | Windows XP SP3 x86 | Windows Vista SP2 x86 | Windows Vista SP2 x64 | Other OS / SP |
| :--- | :--- | :--- | :--- | :--- |
| **exFAT Support (`KB955704`)** | Supported (`WindowsXP-KB955704-v3-x86-<LANG>.exe` + MUI handling) | Built-in (`exfat.sys` native) | Built-in (`exfat.sys` native) | Blocked (`UnsupportedOperatingSystem`) |
| **MS17-010 (`KB4012598`)** | Supported (`srv.sys >= 5.1.2600.7208`) | Supported (`srv.sys >= 6.0.6002.19743` GDR / `24067` LDR) | Supported (`srv.sys >= 6.0.6002.19743` GDR / `24067` LDR) | Blocked |
| **Windows Installer 4.5 (`KB942288`)** | Supported (`WindowsXP-KB942288-v3-x86.exe`) | Built-in (`msi.dll >= 4.5.6002`) — Detection only | Built-in (`msi.dll >= 4.5.6002`) — Detection only | Blocked |
| **POSReady 2009 Registry Hack** | Supported (32-bit XP SP3 only) | Blocked | Blocked | Blocked |
| **TLS 1.2 (`KB4019276` + SCHANNEL/WinHTTP)** | 3-state check (`schannel.dll` + registry) | 3-state check (`schannel.dll` + CBS/WMI) | 3-state check (`schannel.dll` + CBS/WMI) | Native on Win7+ |
| **SHA-2 Code Signing Check (`KB4474419` / `KB4471997`)** | Read-only badge (`KB968730`/`KB4471997`) | Read-only badge (`KB4474419` / build `6002`/`6003` + `KB4499180`) | Read-only badge (`KB4474419` / build `6002`/`6003` + `KB4499180`) | Native on Win8+ |
| **Windows Update Cache Reset (`SoftwareDistribution`)** | Supported (`wuauserv`/`BITS`) | Supported (`wuauserv`/`BITS`) | Supported (`wuauserv`/`BITS`) | Supported |
| **Vista Fluidity & RAM Tweaks (`SysMain`, `WSearch`, `Sidebar`)** | **Blocked** (Vista only) | Supported (reversible) | Supported (reversible) | **Blocked** |
| **Browser Advisor (SSE2 Check)** | Supermium (SSE2) / Mypal 78 `-sse` (SSE1) | Supermium / Mypal 78 | Supermium / Mypal 78 | Read-only advisor |
| **PCI Missing-Driver Inspector** | Read-only `PCI\VEN_...&DEV_...` + USB 3.0 `xHCI` note | Read-only `PCI\VEN_...&DEV_...` + USB 3.0 `xHCI` note | Read-only `PCI\VEN_...&DEV_...` + USB 3.0 `xHCI` note | Read-only diagnostic |
| **WPA2 Wireless Diagnostics** | Supported (`WZCSVC` + NDIS driver inspection) | Supported (`Wlansvc` + NDIS driver inspection) | Supported (`Wlansvc` + NDIS driver inspection) | Supported (Read-only diagnostic) |
| **DNS Profile Manager (IPv4)** | Supported (WMI `SetDNSServerSearchOrder`) | Supported (WMI `SetDNSServerSearchOrder`) | Supported (WMI `SetDNSServerSearchOrder`) | Supported |
| **7-Zip Archiver** | `7z-x86.exe` (x86 PE verified) | `7z-x86.exe` (x86 PE verified) | `7z-x64.exe` (x64 PE verified) | Blocked unless XP/Vista |
| **LAV DirectShow Filters** | **Strictly `0.70.2`** (`0.71.0+` blocked on XP) | Verified Vista-compatible release (`0.70.2`) | Verified Vista-compatible release (`0.70.2`) | Blocked |
| **OpenAL 1.1 (`oalinst.exe`)** | Supported (Interactive official installer) | Supported (Interactive official installer) | Supported (Interactive official installer) | Blocked |
| **XNA Framework 4.0 (`xnafx40_redist.msi`)** | Supported (`msiexec /i ... /qn /norestart`) | Supported (`msiexec /i ... /qn /norestart`) | Supported (`msiexec /i ... /qn /norestart`) | Blocked |
| **IrfanView (`4.76`)** | `iview476_setup.exe` (x86) | `iview476_setup.exe` (x86) | `iview476_x64_setup.exe` (x64) | Blocked |
| **SumatraPDF `3.1.2` Portable (`PE 5.01`)** | Supported (detached launch) | Supported (detached launch) | Supported (detached launch) | Supported |
| **cnc-ddraw `v7.1.0.0` (`ddraw.dll`, `PE 5.01`)** | x86 game `.exe` deployment + rollback | x86 game `.exe` deployment + rollback (DirectPlay note) | x86 game `.exe` deployment + rollback (DirectPlay note) | Per-game x86 (`System32`/`SysWOW64` blocked) |
| **DSOAL (Per-Game DirectSound3D)** | x86 game `.exe` deployment | x86 game `.exe` deployment | x86 or x64 matched to game `.exe` PE header | Per-game PE matched (`System32`/`SysWOW64` blocked) |
| **PAE / PatchPAE2** | Supported (32-bit XP SP2/SP3 `boot.ini`) | Supported (32-bit Vista SP1/SP2 BCD) | **Blocked** (64-bit OS has no 4 GB limit) | **Blocked** |
| **Vista Extended Kernel (`win32ss`)** | **Blocked** | **Blocked** (Requires 64-bit Vista SP2) | Supported (Vista SP2 x64 only) | **Blocked** |
| **ClearType & Font Smoothing** | Supported (`SystemParametersInfo`) | Supported (`SystemParametersInfo`) | Supported (`SystemParametersInfo`) | Supported |
| **XP Classic Theme Manager** | Supported (`%WINDIR%\Resources\Themes`, no `uxtheme.dll` patch) | **Blocked** (Not applicable on Vista) | **Blocked** (Not applicable on Vista) | **Blocked** |
| **DirectX 9.0c (`d3dx9_43.dll`)** | `System32` check | `System32` check | `System32` + `SysWOW64` check | Detection + silent setup |
| **VC++ 2005-2019 Legacy** | Last XP SP3 build: `14.28.29213` | Supported | Supported | Detection + silent setup |
| **Optional Font Importer** | Supported (`%WINDIR%\Fonts`, system fonts protected) | Supported (System fonts protected) | Supported (System fonts protected) | Supported |
