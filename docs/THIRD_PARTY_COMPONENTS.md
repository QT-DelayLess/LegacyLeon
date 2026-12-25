# Third-Party Components Reference (`docs/THIRD_PARTY_COMPONENTS.md`)

| Component | Target Version | Official Source | License | Bundled in Repo? | Notes & Requirements |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Windows XP exFAT Update** | `KB955704-v3` | Microsoft Update Catalog | Microsoft Supplemental EULA | No | Language-matched (`ENU`, `TRK`, etc.); MUI installations require `SP3QFE` handling. |
| **MS17-010 Security Update** | `KB4012598` | Microsoft Update Catalog | Microsoft Security Update EULA | No | Updates `srv.sys` (`5.1.2600.7208` on XP SP3; `6.0.6002.19743` / `24067` on Vista SP2). |
| **Windows Installer 4.5** | `KB942288-v3` | Microsoft Update Catalog | Microsoft Redistributable EULA | No | Required only on Windows XP; already built into Windows Vista SP2. |
| **7-Zip** | `26.00+` (`x86`/`x64`) | https://www.7-zip.org/ | GNU LGPL v2.1+ (with unRAR restriction) | No | Supports `/S` silent installation; file associations require explicit user opt-in. |
| **LAV Filters** | `0.70.2` | https://github.com/Nevcairiel/LAVFilters | GNU GPL v2+ | No | `0.70.2` is the last release supporting Windows XP SP3; `0.71.0+` dropped XP support. |
| **OpenAL 1.1** | `1.1.0` (`oalinst.exe`) | https://www.openal.org/downloads/ | Creative Labs Redistributable License | No | Executed interactively without undocumented silent flags. |
| **Microsoft XNA 4.0** | `4.0.30901.0` | https://www.microsoft.com/en-us/download/details.aspx?id=27598 | Microsoft XNA Redistributable License | No | Installed via `msiexec.exe /i "xnafx40_redist.msi" /qn /norestart`. |
| **IrfanView** | `4.76` (`x86`/`x64`) | https://www.irfanview.com/ | Freeware (Non-Commercial Only) | No | User-supplied installer; never redistributed without author permission. |
| **DSOAL + OpenAL Soft** | Latest compatible build | https://github.com/kcat/dsoal | GNU LGPL v2.1+ | No | Deployed strictly per-game (`dsound.dll`, `dsoal-aldrv.dll`, `soft_oal.dll`). |
| **Windows XP Themes** | `Royale`, `Embedded` | User-supplied local folder | Microsoft EULA / Community terms | No | `Royale Noir` is an unofficial leaked theme; `uxtheme.dll` is never patched. |
