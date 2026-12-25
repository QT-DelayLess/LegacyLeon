# Offline Package Preparation Guide (`docs/OFFLINE_PACKAGE_GUIDE.md`)

LegacyLeon is designed for offline-first operation. Because proprietary Microsoft updates and third-party installers cannot be bundled in the source code repository, administrators prepare a local `tools/` directory on a USB drive or ISO image before provisioning target Windows XP SP3 or Windows Vista SP2 machines.

---

## Step 1: Folder Structure

Create the following folder hierarchy inside `LegacyLeon\tools\`:

```text
tools/
├── packages/
│   └── Packages.xml
├── updates/
│   ├── XP/
│   │   ├── WindowsXP-KB955704-v3-x86-ENU.exe
│   │   ├── WindowsXP-KB955704-v3-x86-TRK.exe
│   │   ├── WindowsXP-KB4012598-x86-Custom-ENU.exe
│   │   └── WindowsXP-KB942288-v3-x86.exe
│   └── Vista/
│       ├── Windows6.0-KB4012598-v2-x86.msu
│       └── Windows6.0-KB4012598-v2-x64.msu
├── utilities/
│   ├── 7zip/
│   │   ├── 7z-x86.exe
│   │   └── 7z-x64.exe
│   └── IrfanView/
│       ├── iview476_setup.exe
│       └── iview476_x64_setup.exe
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
├── themes/
└── backups/
```

---

## Step 2: Populating Trusted SHA-256 Hashes in `Packages.xml`

For security, LegacyLeon refuses to execute any package in `tools/packages/Packages.xml` if its `SHA256` attribute is blank (`""`) or does not match the actual binary on disk.

1. After downloading the official installer from the vendor's URL, compute its SHA-256 hash on your preparation machine:
   ```powershell
   Get-FileHash .\WindowsXP-KB4012598-x86-Custom-ENU.exe -Algorithm SHA256
   ```
   *(Or run LegacyLeon once — the UI card and log will display the computed SHA-256 of the local file when reporting `[SHA-256 DOĞRULANMADI]`.)*
2. Open `tools/packages/Packages.xml` in a text editor and paste the 64-character hex string into the `SHA256="..."` attribute of the corresponding `<Package>` element.
3. For Microsoft updates (`SignatureRequired="true"`), LegacyLeon also verifies the embedded X.509 Authenticode signature before execution.
