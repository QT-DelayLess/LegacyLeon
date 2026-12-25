# OS & Architecture Compatibility Matrix (`docs/COMPATIBILITY_MATRIX.md`)

LegacyLeon enforces strict OS (`WindowsOsKind`), Service Pack (`wServicePackMajor`), and CPU architecture (`x86` vs `x64`) checks at both the UI layer (`MainForm`) and the execution layer (`PackageInstaller`, `FileSystemManager`, `SystemUpdateManager`, `KernelTweaks`, `ThemeManager`).

| Feature / Module | Windows XP SP3 x86 | Windows Vista SP2 x86 | Windows Vista SP2 x64 | Other OS / SP |
| :--- | :--- | :--- | :--- | :--- |
| **exFAT Support (`KB955704`)** | Supported (`WindowsXP-KB955704-v3-x86-<LANG>.exe` + MUI handling) | Built-in (`exfat.sys` native) | Built-in (`exfat.sys` native) | Blocked (`UnsupportedOperatingSystem`) |
| **MS17-010 (`KB4012598`)** | Supported (`srv.sys >= 5.1.2600.7208`) | Supported (`srv.sys >= 6.0.6002.19743` GDR / `24067` LDR) | Supported (`srv.sys >= 6.0.6002.19743` GDR / `24067` LDR) | Blocked |
| **Windows Installer 4.5 (`KB942288`)** | Supported (`WindowsXP-KB942288-v3-x86.exe`) | Built-in (`msi.dll >= 4.5.6002`) — Detection only | Built-in (`msi.dll >= 4.5.6002`) — Detection only | Blocked |
| **POSReady 2009 Registry Hack** | Supported (32-bit XP SP3 only) | Blocked | Blocked | Blocked |
| **WPA2 Wireless Diagnostics** | Supported (`WZCSVC` + NDIS driver inspection) | Supported (`Wlansvc` + NDIS driver inspection) | Supported (`Wlansvc` + NDIS driver inspection) | Supported (Read-only diagnostic) |
| **DNS Profile Manager (IPv4)** | Supported (WMI `SetDNSServerSearchOrder`) | Supported (WMI `SetDNSServerSearchOrder`) | Supported (WMI `SetDNSServerSearchOrder`) | Supported |
| **7-Zip Archiver** | `7z-x86.exe` (x86 PE verified) | `7z-x86.exe` (x86 PE verified) | `7z-x64.exe` (x64 PE verified) | Blocked unless XP/Vista |
| **LAV DirectShow Filters** | **Strictly `0.70.2`** (`0.71.0+` blocked on XP) | Verified Vista-compatible release (`0.70.2`) | Verified Vista-compatible release (`0.70.2`) | Blocked |
| **OpenAL 1.1 (`oalinst.exe`)** | Supported (Interactive official installer) | Supported (Interactive official installer) | Supported (Interactive official installer) | Blocked |
| **XNA Framework 4.0 (`xnafx40_redist.msi`)** | Supported (`msiexec /i ... /qn /norestart`) | Supported (`msiexec /i ... /qn /norestart`) | Supported (`msiexec /i ... /qn /norestart`) | Blocked |
| **IrfanView (`4.76`)** | `iview476_setup.exe` (x86) | `iview476_setup.exe` (x86) | `iview476_x64_setup.exe` (x64) | Blocked |
| **DSOAL (Per-Game DirectSound3D)** | x86 game `.exe` deployment | x86 game `.exe` deployment | x86 or x64 matched to game `.exe` PE header | Per-game PE matched (`System32`/`SysWOW64` blocked) |
| **PAE / PatchPAE2** | Supported (32-bit XP SP2/SP3 `boot.ini`) | Supported (32-bit Vista SP1/SP2 BCD) | **Blocked** (64-bit OS has no 4 GB limit) | **Blocked** |
| **Vista Extended Kernel (`win32ss`)** | **Blocked** | **Blocked** (Requires 64-bit Vista SP2) | Supported (Vista SP2 x64 only) | **Blocked** |
| **ClearType & Font Smoothing** | Supported (`SystemParametersInfo`) | Supported (`SystemParametersInfo`) | Supported (`SystemParametersInfo`) | Supported |
| **XP Classic Theme Manager** | Supported (`%WINDIR%\Resources\Themes`, no `uxtheme.dll` patch) | **Blocked** (Not applicable on Vista) | **Blocked** (Not applicable on Vista) | **Blocked** |
| **Optional Font Importer** | Supported (`%WINDIR%\Fonts`, system fonts protected) | Supported (System fonts protected) | Supported (System fonts protected) | Supported |
