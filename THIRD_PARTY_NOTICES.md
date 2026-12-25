# Third-Party Legal Notices (`THIRD_PARTY_NOTICES.md`)

LegacyLeon is an open-source provisioning orchestrator. It does **not** bundle proprietary Microsoft updates, Microsoft fonts, Microsoft themes, or non-redistributable freeware installers in its source repository. Instead, users supply legitimate local packages inside `tools/` which LegacyLeon validates and executes.

Below are the license terms, attributions, and redistribution requirements for all external components supported by LegacyLeon:

---

## 1. 7-Zip
- **Author:** Igor Pavlov
- **Official Source:** https://www.7-zip.org/
- **License:** GNU Lesser General Public License (LGPL) v2.1+ with unRAR license restriction (and BSD 3-clause / Public Domain portions).
- **Redistribution & Source Availability:** Binary redistribution is permitted under GNU LGPL v2.1+ terms provided copyright notices, the LGPL license text, the unRAR restriction notice, and source code availability from https://www.7-zip.org/ are preserved.

---

## 2. LAV Filters
- **Author:** Hendrik Leppkes (Nevcairiel)
- **Supported Version for Windows XP SP3:** `0.70.2` (Last Windows XP compatible release)
- **Official Source:** https://github.com/Nevcairiel/LAVFilters/releases/tag/0.70.2
- **License:** GNU General Public License (GPL) v2+ (incorporating FFmpeg libraries under LGPL/GPL).
- **Redistribution & Source Availability:** Any binary distribution of LAV Filters must be accompanied by the GNU GPL v2 license text and complete corresponding source code (available at the official GitHub repository above).

---

## 3. DSOAL & OpenAL Soft
- **Authors:** Chris Robinson (kcat) and contributors
- **Official Sources:**
  - https://github.com/kcat/dsoal
  - https://github.com/kcat/openal-soft
- **License:** GNU Lesser General Public License (LGPL) v2.1+
- **Redistribution & Source Availability:** DSOAL (`dsound.dll`, `dsoal-aldrv.dll`) and OpenAL Soft (`soft_oal.dll` / `openal32.dll`) are licensed under LGPL-2.1. When distributing binaries in an offline pack, you must include the LGPL-2.1 license notice and provide access to the corresponding source code for the exact build used.

---

## 4. OpenAL 1.1 Windows Installer (`oalinst.exe`)
- **Author:** Creative Labs / OpenAL Community
- **Official Source:** https://www.openal.org/downloads/
- **License:** Creative Labs OpenAL Redistributable License.
- **Redistribution:** The unmodified `oalinst.exe` redistributable installer may be distributed in accordance with Creative Labs' OpenAL redistribution terms.

---

## 5. Supermium & Mypal 68
- **Supermium:** Chromium-based browser maintained by Shane Fournier (`win32ss`) — https://github.com/win32ss/supermium (BSD-3-Clause / Chromium open-source licenses).
- **Mypal 68:** Gecko/Firefox Quantum-based browser maintained by Feodor2 — https://github.com/Feodor2/Mypal68 (Mozilla Public License 2.0 / MPL-2.0).

---

## 6. IrfanView
- **Author:** Irfan Skiljan
- **Official Source:** https://www.irfanview.com/
- **License:** Freeware for private, non-commercial, and educational use only.
- **Redistribution Policy:** IrfanView installers (`iview476_setup.exe` / `iview476_x64_setup.exe`) **must not** be bundled or redistributed inside LegacyLeon's repository without explicit written permission from the author. Users must download the installer directly from https://www.irfanview.com/ and place it in `tools\utilities\IrfanView\`.

---

## 7. Microsoft Updates, Redistributables, Themes & Fonts
- **Components:**
  - Windows XP exFAT Update (`KB955704`)
  - Security Update for Windows XP / Vista (`KB4012598` / `MS17-010`)
  - Windows Installer 4.5 (`KB942288`)
  - Microsoft XNA Framework Redistributable 4.0 Refresh (`xnafx40_redist.msi`)
  - DirectX 9.0c June 2010 Redistributable, Visual C++ Redistributables, .NET Framework 3.5 SP1 / 4.0
  - Windows XP Themes (`Royale`, `Embedded`) and TrueType/OpenType Fonts (`Segoe UI`, `Consolas`, `Calibri`, `Cambria`)
- **License & Redistribution Policy:** These components are proprietary Microsoft software governed by their respective Microsoft Software Supplemental License Terms. Do **not** commit proprietary Microsoft update packages, extracted Windows Vista/7 fonts, or leaked/unofficial themes (`Royale Noir`) into this source repository. Obtain official updates directly from the Microsoft Update Catalog or Microsoft Download Center.
