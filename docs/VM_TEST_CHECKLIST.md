# XP / Vista VM Smoke-Test Checklist

Use this 15-minute checklist on clean virtual machines before tagging a release or publishing VM test results.

Target matrix:

- Windows XP SP3 (x86) + .NET Framework 4.0
- Windows XP SP2 (x64) + .NET Framework 4.0
- Windows Vista SP2 (x86 / x64) + .NET Framework 4.0

## 1. Startup, UI & Report Export

- [ ] `LegacyLeon.exe` launches without CLR startup errors (`useLegacyV2RuntimeActivationPolicy="true"`).
- [ ] OS badge displays the expected OS, Service Pack, and architecture (`XP SP3 x86`, `XP SP2 x64`, or `Vista SP2 Build 6002`/`6003`).
- [ ] No clipped text or overflowing buttons at `800x600`, `1024x768`, and `125%` DPI.
- [ ] Collapsing/expanding the bottom activity log and exporting `.log`/`.txt` succeed cleanly.
- [ ] `SystemReportExporter` produces a `.md` or `.txt` report with `<REDACTED-HOST>` and `<REDACTED-USER>` when sanitization is enabled.

## 2. Registry Backup (`reg export`)

- [ ] Running a registry-modifying action creates a `.reg` backup under `tools\backups\`.
- [ ] On Windows XP (`reg.exe` v3.0), repeating the backup overwrites the existing `.reg` file cleanly without failing on unsupported `/y` syntax.

## 3. Certificates, `.sst` Import & `rootsupd.exe`

- [ ] Installing the 3 embedded root CAs succeeds and populates `ISRG Root X1`, `DigiCert Global Root G2`, and `Sectigo USERTrust RSA` in `LocalMachine\Root`.
- [ ] Importing an offline `WindowsRoot.sst` creates a pre-import thumbprint backup under `tools\backups\`.
- [ ] Using the `rootsupd.exe` fallback imports `roots.sst` / `authroots.sst` only and skips `delroots.sst` and `disallowed*.sst`.

## 4. CMOS Clock Skew & SNTP

- [ ] Setting the VM clock back by multiple years triggers the clock-skew warning without blocking startup.
- [ ] Running the UDP:123 SNTP check reports reachability and UTC offset accurately (read-only).
- [ ] Confirming time sync as Administrator updates the clock and logs the old/new UTC difference.

## 5. TLS 1.2, `KB4019276` & SHA-2 Readiness

- [ ] Before `KB4019276`, applying SCHANNEL keys reports `[KISMİ - KB4019276 GEREKLİ]` rather than claiming full TLS 1.2 support.
- [ ] After installing `KB4019276` (Vista SP2 / XP POSReady 2009), the badge switches to `[ETKİN]`.
- [ ] Optional WinHTTP `DefaultSecureProtocols` backup/write completes cleanly without errors.
- [ ] The SHA-2 code-signing badge reflects the actual state of `wintrust.dll` / `crypt32.dll` (and `KB4474419` on Vista).

## 6. Windows Update Cache Reset

- [ ] Resetting the Windows Update cache stops `wuauserv` and `BITS`, clears `SoftwareDistribution\Download`, and restarts both services cleanly.
- [ ] No stale locks or unhandled exceptions appear in the activity log.

## 7. Browsers & Portable Apps (Detached Launch)

- [ ] On SSE2 CPUs, `Mypal 68` launches detached without locking `_isBusy`; other UI buttons remain usable while the browser runs.
- [ ] On non-SSE2 CPUs (or simulated check), LegacyLeon warns against Supermium and recommends `Mypal 78 (-sse)`.
- [ ] `SumatraPDF 3.1.2` launches detached without blocking the UI thread.

## 8. Gaming Wrappers & Runtimes

- [ ] `cnc-ddraw v7.1.0.0` deploys `ddraw.dll` only into a selected x86 game folder, blocks `System32`/`SysWOW64`, creates `_LegacyLeon_GfxWrapper_Backup\`, and rolls back cleanly.
- [ ] `DSOAL` deploys into a selected game folder, detects PE architecture mismatch if given an incompatible binary, and rolls back cleanly.
- [ ] DirectX 9.0c extracts into a GUID-named temp directory, checks exit code, and deletes the temp folder on completion.
- [ ] On Vista SP2, the DirectPlay LAN game note displays properly on the `cnc-ddraw` card.

## 9. Network & WMI DNS

- [ ] Network diagnostics enumerate active adapters and wireless service state without freezing the UI.
- [ ] Applying Cloudflare/Google/custom DNS creates a WMI backup; clicking Restore Previous DNS returns the adapter to its prior settings.

## 10. Hardware, PCI / `xHCI` & Vista Tweaks

- [ ] Missing-driver PCI inspection lists errored devices (`ConfigManagerErrorCode != 0`) with copyable `PCI\VEN_...&DEV_...` IDs.
- [ ] When an error-state USB 3.0 `xHCI` controller is present, the USB 2.0 / vendor xHCI note is displayed.
- [ ] Selecting a PnP-only `.inf` file without `[DefaultInstall]` is blocked by the INF guard with Device Manager / `pnputil` guidance.
- [ ] Vista-only toggles (`SysMain`, `WSearch`, Sidebar) are disabled on XP and switch/restore cleanly on Vista SP2.
