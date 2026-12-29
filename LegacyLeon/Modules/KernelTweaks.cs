using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LegacyLeon.Modules
{
    public class PciMissingDeviceInfo
    {
        public string Name { get; set; }
        public string PnpDeviceId { get; set; }
        public string HardwareIdShort { get; set; }
        public int ErrorCode { get; set; }
        public string ErrorDescription { get; set; }
        public bool IsUsb3Xhci { get; set; }
    }

    public class VistaUsabilityStatusInfo
    {
        public bool IsVista { get; set; }
        public bool SysMainExists { get; set; }
        public bool SysMainDisabled { get; set; }
        public string SysMainState { get; set; }
        public bool WSearchExists { get; set; }
        public bool WSearchDisabled { get; set; }
        public string WSearchState { get; set; }
        public bool SidebarDisabled { get; set; }
        public string SummaryText { get; set; }
    }

    /// <summary>
    /// Low-level kernel patching, storage driver injection (SATA AHCI / NVMe),
    /// PAE 4GB+ RAM unlocker, Vista Extended Kernel deployment, and legacy performance optimizations.
    /// </summary>
    public static class KernelTweaks
    {
        #region SATA AHCI & NVMe Driver Injection

        /// <summary>
        /// Pre-configures Windows AHCI storage controller services in registry so switching BIOS
        /// to AHCI mode will not cause BSOD 0x0000007B (INACCESSIBLE_BOOT_DEVICE).
        /// Differentiates Windows XP (no built-in msahci.sys) from Windows Vista (built-in msahci/iaStorV).
        /// </summary>
        public static bool PrepareAhciRegistry(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsAhciPrepSupportedOs)
            {
                logger($"[HATA] AHCI Kayıt Defteri Hazırlığı yalnızca Windows XP ve Windows Vista sistemler için tasarlanmıştır (Mevcut: {specs.OsName}). İşlem durduruldu.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("AHCI Kayıt Defteri Hazırlığı", logger))
                return false;

            logger("[AHCI] Depolama denetleyicisi servisleri AHCI önyüklemesi için kontrol ediliyor...", LogLevel.Info);

            if (specs.IsWindowsXP)
            {
                logger("[UYARI] Windows XP'de yerleşik 'msahci.sys' sürücüsü bulunmaz. Yalnızca mevcut IDE/SATA servisleri (pciide, atapi, iaStor, iaStorV) yedeklenip hazırlanacaktır.", LogLevel.Warning);
                logger("[ÖNEMLİ] BIOS'ta SATA modunu IDE'den AHCI'ye değiştirmeden önce anakartınızın AHCI/SATA .inf sürücüsünü 'Özel INF Sürücüsü Seç & Kur' butonuyla mutlaka kurmalısınız!", LogLevel.Warning);
            }

            string[] services = specs.IsWindowsXP
                ? new[] { "pciide", "atapi", "iaStor", "iaStorV" }
                : new[] { "msahci", "iaStorV", "iaStor", "pciide", "atapi" };

            int configured = 0;

            foreach (var svc in services)
            {
                string path = $@"SYSTEM\CurrentControlSet\Services\{svc}";
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(path, true))
                    {
                        if (key != null)
                        {
                            // Check if corresponding driver file actually exists before setting Boot Start (Start=0)
                            string imagePath = key.GetValue("ImagePath") as string;
                            if (!string.IsNullOrEmpty(imagePath))
                            {
                                string winDir = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\WINDOWS";
                                string normalizedRel = imagePath
                                    .Replace(@"\SystemRoot\", "")
                                    .Replace(@"SystemRoot\", "")
                                    .Replace(@"\\?\", "");
                                string fullDriverPath = Path.IsPathRooted(normalizedRel)
                                    ? normalizedRel
                                    : Path.Combine(winDir, normalizedRel);

                                if (!File.Exists(fullDriverPath))
                                {
                                    logger($"[ATLANDI] '{svc}' servisi bulundu ancak sürücü dosyası ('{fullDriverPath}') diskte mevcut değil; Start=0 yapılmadı.", LogLevel.Warning);
                                    continue;
                                }
                            }

                            ProcessRunner.BackupRegistryKey($@"HKLM\{path}", $"ahci_{svc}", logger);

                            // Start = 0 means Boot Start driver (loaded by OS bootloader)
                            key.SetValue("Start", 0, RegistryValueKind.DWord);
                            logger($"[BAŞARILI] '{svc}' servisi yedeklendi ve Start=0 (Boot Start) olarak ayarlandı.", LogLevel.Success);
                            configured++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger($"[UYARI] '{svc}' servisi güncellenemedi: {ex.Message}", LogLevel.Warning);
                }
            }

            if (configured > 0)
            {
                logger($"[AHCI] Kayıt defteri hazırlığı tamamlandı ({configured} denetleyici servisi doğrulandı).", LogLevel.Success);
                logger("[BİLGİ] NOT: Kayıt defteri hazırlığı ve BIOS SATA modunun değiştirilmesi ayrı işlemlerdir. Sürücü kurulumu tamamlandıktan sonra bilgisayarı yeniden başlatıp BIOS üzerinden AHCI moduna geçebilirsiniz.", LogLevel.Info);
                return true;
            }

            logger("[UYARI] Uygun ve sürücü dosyası mevcut olan hiçbir AHCI/IDE servisi yapılandırılamadı.", LogLevel.Warning);
            return false;
        }

        /// <summary>
        /// Validates and installs a storage INF driver using native Windows SetupAPI (rundll32.exe setupapi,InstallHinfSection).
        /// Verifies INF structure, [Version] signature, and PE architecture of accompanying .sys kernel binaries.
        /// </summary>
        public static bool InstallInfDriver(string infFilePath, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!ProcessRunner.RequireAdministrator("INF Sürücü Kurulumu", logger))
                return false;

            if (string.IsNullOrEmpty(infFilePath) || !File.Exists(infFilePath))
            {
                // Try finding default bundled driver in tools\storage
                infFilePath = ProcessRunner.ResolveToolPath(@"storage\stor_ahci.inf");
                if (string.IsNullOrEmpty(infFilePath))
                    infFilePath = ProcessRunner.ResolveToolPath("stor_ahci.inf");
            }

            if (string.IsNullOrEmpty(infFilePath) || !File.Exists(infFilePath))
            {
                logger("[HATA] Hedef depolama sürücüsü (.inf) dosyası bulunamadı.", LogLevel.Error);
                logger("Beklenen konum: 'tools\\storage\\stor_ahci.inf' veya dosya seçici ile özel bir .inf dosyası seçin.", LogLevel.Info);
                return false;
            }

            var specs = BrowserInstaller.InspectSystem();
            if (!ValidateInfAndSysFiles(infFilePath, specs, logger))
            {
                return false;
            }

            logger($"[INF] Sürücü kuruluyor: {Path.GetFileName(infFilePath)} (SetupAPI)...", LogLevel.Info);

            string args = $"setupapi,InstallHinfSection DefaultInstall 132 \"{infFilePath}\"";
            bool ok = ProcessRunner.ExecuteSystemCommand("rundll32.exe", args, $"Driver Install ({Path.GetFileName(infFilePath)})", logger);

            if (ok)
            {
                logger($"[BAŞARILI] '{Path.GetFileName(infFilePath)}' sürücü paketi SetupAPI aracılığıyla işlendi.", LogLevel.Success);
                logger("[ÖNEMLİ] Sürücü enjeksiyonu ile BIOS SATA/AHCI mod değişikliği ayrı adımlardır. Donanım Kimliği (PCI\\VEN_...) eşleşmesini Aygıt Yöneticisi'nden doğrulamadan BIOS modunu değiştirmeyin.", LogLevel.Info);
                return true;
            }

            logger($"[HATA] '{Path.GetFileName(infFilePath)}' sürücü kurulumu başarısız oldu.", LogLevel.Error);
            return false;
        }

        /// <summary>
        /// Validates an INF file's [Version] header, Signature, and verifies the PE architecture and SHA-256 of any accompanying .sys driver files.
        /// </summary>
        public static bool ValidateInfAndSysFiles(string infFilePath, BrowserInstaller.SystemSpecs specs, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            try
            {
                var info = new FileInfo(infFilePath);
                if (!info.Exists || info.Length == 0)
                {
                    logger($"[HATA] INF dosyası boş veya mevcut değil: '{infFilePath}'.", LogLevel.Error);
                    return false;
                }

                if (!string.Equals(info.Extension, ".inf", StringComparison.OrdinalIgnoreCase))
                {
                    logger($"[HATA] Seçilen dosya geçerli bir '.inf' uzantısına sahip değil: '{info.Name}'.", LogLevel.Error);
                    return false;
                }

                string content = File.ReadAllText(infFilePath);
                if (content.IndexOf("[Version]", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    logger($"[HATA] '{info.Name}' içerisinde zorunlu [Version] bölümü bulunamadı. Geçersiz INF dosyası.", LogLevel.Error);
                    return false;
                }

                bool validSignature = content.IndexOf("$WINDOWS NT$", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      content.IndexOf("$CHICAGO$", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!validSignature)
                {
                    logger($"[HATA] '{info.Name}' içerisinde geçerli bir Windows sürücü imzası ($WINDOWS NT$ veya $CHICAGO$) bulunamadı.", LogLevel.Error);
                    return false;
                }

                // Require an explicit [DefaultInstall] section; otherwise SetupAPI silently does nothing on PnP INFs
                if (!Regex.IsMatch(content, @"(?im)^\s*\[DefaultInstall(\.NT(x86|amd64)?)?\]\s*$"))
                {
                    logger($"[ENGEL / PnP SÜRÜCÜ] '{info.Name}' içerisinde [DefaultInstall] bölümü bulunamadı.", LogLevel.Error);
                    logger("rundll32 setupapi,InstallHinfSection DefaultInstall komutu PnP donanım INF'lerinde hiçbir şey kurmadan ExitCode=0 döner ve AHCI geçişinde 0x0000007B mavi ekranına yol açabilir.", LogLevel.Warning);
                    logger($"Çözüm: Bu sürücüyü Aygıt Yöneticisi ('Disketi Var') üzerinden veya Vista+ sistemlerde 'pnputil -i -a \"{infFilePath}\"' komutuyla kurun.", LogLevel.Info);
                    return false;
                }

                // Check architecture markers inside INF if present
                bool hasNtamd64 = content.IndexOf("NTamd64", StringComparison.OrdinalIgnoreCase) >= 0;
                bool hasNtx86 = content.IndexOf("NTx86", StringComparison.OrdinalIgnoreCase) >= 0;

                if (specs != null)
                {
                    if (specs.Is64Bit && hasNtx86 && !hasNtamd64)
                    {
                        logger($"[HATA] '{info.Name}' yalnızca 32-bit (NTx86) hedefleri içeriyor; 64-bit işletim sistemine kurulamaz.", LogLevel.Error);
                        return false;
                    }
                    if (!specs.Is64Bit && hasNtamd64 && !hasNtx86)
                    {
                        logger($"[HATA] '{info.Name}' yalnızca 64-bit (NTamd64) hedefleri içeriyor; 32-bit işletim sistemine kurulamaz.", LogLevel.Error);
                        return false;
                    }
                }

                string infSha = ProcessRunner.ComputeFileSha256(infFilePath);
                if (!string.IsNullOrEmpty(infSha))
                {
                    logger($"[DOĞRULAMA] INF: {info.Name} ({info.Length} bayt) | SHA-256: {infSha.Substring(0, 16)}...", LogLevel.Info);
                }

                // Inspect accompanying .sys kernel driver files in the same directory
                string dir = info.DirectoryName;
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    string[] sysFiles = Directory.GetFiles(dir, "*.sys", SearchOption.TopDirectoryOnly);
                    if (sysFiles.Length == 0)
                    {
                        logger("[UYARI] INF klasöründe eşlik eden bir '.sys' çekirdek sürücü dosyası bulunamadı. Sürücü dosyalarının eksik olmadığından emin olun.", LogLevel.Warning);
                    }
                    else
                    {
                        foreach (string sysFile in sysFiles)
                        {
                            if (!ProcessRunner.ValidatePeBinaryArchitecture(sysFile, true, out ushort machineType, out string archReason))
                            {
                                logger($"[HATA] Çekirdek sürücüsü mimari doğrulaması başarısız ({Path.GetFileName(sysFile)}): {archReason}", LogLevel.Error);
                                return false;
                            }

                            string sysSha = ProcessRunner.ComputeFileSha256(sysFile);
                            logger($"[DOĞRULAMA] SYS: {Path.GetFileName(sysFile)} (0x{machineType:X4}) | SHA-256: {(sysSha != null ? sysSha.Substring(0, 16) + "..." : "N/A")}", LogLevel.Info);
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] INF doğrulaması sırasında hata oluştu: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        #endregion

        #region PAE (Physical Address Extension) 4GB+ RAM Limit Unlocker

        /// <summary>
        /// Configures Physical Address Extension (PAE) boot parameters on supported 32-bit (x86)
        /// Windows XP SP2/SP3 and Windows Vista SP1/SP2 systems.
        /// Explicitly rejects 64-bit OS and unsupported Windows versions.
        /// </summary>
        public static bool UnlockPaeRamLimit(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            logger("[PAE] Sistem mimarisi ve işletim sistemi çekirdek uyumluluğu kontrol ediliyor...", LogLevel.Info);

            var specs = BrowserInstaller.InspectSystem();
            if (specs.Is64Bit || !specs.IsPaeSupportedOs)
            {
                logger($"[HATA] PAE önyükleme yapılandırması yalnızca 32-bit (x86) Windows XP SP2/SP3 ve Windows Vista SP1/SP2 sistemlerde desteklenir. Mevcut sistem ({specs.OsName} {specs.ServicePack} {(specs.Is64Bit ? "x64" : "x86")}) uygun olmadığından işlem reddedildi.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("PAE Önyükleme Yapılandırması", logger))
                return false;

            if (specs.IsWindowsXP)
            {
                return ApplyXpBootIniPae(logger);
            }
            else if (specs.IsWindowsVista)
            {
                return ApplyVistaBcdPae(logger);
            }

            return false;
        }

        private static bool ApplyXpBootIniPae(Action<string, LogLevel> logger)
        {
            string sysDrive = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:").TrimEnd('\\') + "\\";
            string bootIniPath = Path.Combine(sysDrive, "boot.ini");
            if (!File.Exists(bootIniPath))
            {
                logger($"[HATA] Birincil önyükleme sürücüsünde {bootIniPath} dosyası bulunamadı.", LogLevel.Error);
                return false;
            }

            FileAttributes originalAttr = FileAttributes.Normal;
            try
            {
                originalAttr = File.GetAttributes(bootIniPath);
                File.SetAttributes(bootIniPath, FileAttributes.Normal);

                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string localBackupPath = Path.Combine(sysDrive, $"boot.ini.bak_{timestamp}");
                File.Copy(bootIniPath, localBackupPath, true);

                if (!Directory.Exists(ProcessRunner.BackupsDirectory))
                    Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                string toolsBackupPath = Path.Combine(ProcessRunner.BackupsDirectory, $"boot.ini.bak_{timestamp}");
                File.Copy(bootIniPath, toolsBackupPath, true);

                logger($"[YEDEK] boot.ini yedeği oluşturuldu: '{localBackupPath}' ve '{toolsBackupPath}'.", LogLevel.Info);

                string[] lines = File.ReadAllLines(bootIniPath, Encoding.Default);
                bool modified = false;
                bool foundBootEntry = false;

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("multi(", StringComparison.OrdinalIgnoreCase) ||
                        trimmed.StartsWith("scsi(", StringComparison.OrdinalIgnoreCase))
                    {
                        foundBootEntry = true;
                        if ( line.IndexOf("/PAE", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            lines[i] = line + " /PAE";
                            modified = true;
                            logger($"[PAE] Önyükleme satırına /PAE anahtarı eklendi: {lines[i]}", LogLevel.Info);
                        }
                        else
                        {
                            logger($"[BİLGİ] {bootIniPath} içerisinde /PAE anahtarı zaten mevcut.", LogLevel.Info);
                        }
                    }
                }

                if (!foundBootEntry)
                {
                    File.SetAttributes(bootIniPath, originalAttr);
                    logger($"[HATA] {bootIniPath} içerisinde geçerli bir multi()/scsi() işletim sistemi satırı bulunamadı.", LogLevel.Error);
                    return false;
                }

                if (modified)
                {
                    File.WriteAllLines(bootIniPath, lines, Encoding.Default);
                }

                File.SetAttributes(bootIniPath, originalAttr);
                logger($"[BAŞARILI] {bootIniPath} içerisinde /PAE parametresi etkinleştirildi.", LogLevel.Success);
                logger("[ÖNEMLİ] Standart 32-bit Windows XP istemci çekirdeği (ntkrnlpa.exe) lisans politikası gereği fiziksel belleği 4 GB ile sınırlar. /PAE anahtarı donanımsal 36-bit adreslemeyi açar; ancak 4 GB üzeri RAM kullanımı için ek çekirdek yaması (PatchPAE2) ve 36-bit DMA uyumlu sürücüler gereklidir.", LogLevel.Info);
                return true;
            }
            catch (Exception ex)
            {
                try { File.SetAttributes(bootIniPath, originalAttr); } catch { }
                logger($"[HATA] {bootIniPath} güncellenemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static bool ApplyVistaBcdPae(Action<string, LogLevel> logger)
        {
            try
            {
                if (!Directory.Exists(ProcessRunner.BackupsDirectory))
                    Directory.CreateDirectory(ProcessRunner.BackupsDirectory);

                string bcdBackupFile = Path.Combine(ProcessRunner.BackupsDirectory, $"bcd_backup_{DateTime.Now:yyyyMMdd_HHmmss}.bcd");
                logger($"[YEDEK] BCD deposu yedekleniyor: '{bcdBackupFile}'...", LogLevel.Info);
                ProcessRunner.ExecuteSystemCommand("bcdedit.exe", $"/export \"{bcdBackupFile}\"", "BCD Backup Export", logger);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] BCD yedeği alınırken uyarı: {ex.Message}", LogLevel.Warning);
            }

            logger("[PAE] bcdedit üzerinden 'pae ForceEnable' uygulanıyor...", LogLevel.Info);
            bool bcdOk = ProcessRunner.ExecuteSystemCommand("bcdedit.exe", "/set {current} pae ForceEnable", "Enable BCD PAE", logger);

            if (bcdOk)
            {
                logger("[BAŞARILI] Windows Vista BCD deposuna 'pae ForceEnable' uygulandı.", LogLevel.Success);
                logger("[ÖNEMLİ] Tek başına PAE bayrağı 32-bit Vista istemci sürümlerindeki 4 GB lisans sınırını kaldırmaz; 4 GB üzeri bellek adreslemesi için PatchPAE2 çekirdek yaması ve uyumlu sürücüler gerekir.", LogLevel.Info);
                return true;
            }

            logger("[HATA] BCD PAE yapılandırması başarısız oldu.", LogLevel.Error);
            return false;
        }

        /// <summary>
        /// Launches the PatchPAE / PatchPAE2 kernel binary patcher if located in tools\pae on supported 32-bit OS.
        /// </summary>
        public static bool LaunchPatchPaeTool(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (specs.Is64Bit || !specs.IsPatchPaeSupportedOs)
            {
                logger($"[HATA] PatchPAE2 çekirdek aracı yalnızca 32-bit (x86) Windows XP SP2/SP3 ve Windows Vista SP1/SP2 sistemlerde çalıştırılabilir. Mevcut sistem ({specs.OsName} {(specs.Is64Bit ? "x64" : "x86")}) uygun olmadığından işlem reddedildi.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("PatchPAE2 Çekirdek Yaması", logger))
                return false;

            string patcher = ProcessRunner.ResolveToolPath(@"pae\PatchPAE2.exe");
            if (string.IsNullOrEmpty(patcher))
                patcher = ProcessRunner.ResolveToolPath(@"pae\PatchPAE.exe");
            if (string.IsNullOrEmpty(patcher))
                patcher = ProcessRunner.ResolveToolPath("PatchPAE2.exe");
            if (string.IsNullOrEmpty(patcher))
                patcher = ProcessRunner.ResolveToolPath("PatchPAE.exe");

            if (!string.IsNullOrEmpty(patcher) && File.Exists(patcher))
            {
                logger($"[PAE] PatchPAE aracı bulundu: '{patcher}'. Çekirdek dosyası yedeklenerek başlatılıyor...", LogLevel.Info);
                return ProcessRunner.ExecuteTool(patcher, "", "Kernel PAE Patch", logger);
            }
            else
            {
                logger("[UYARI] 'tools\\pae\\PatchPAE2.exe' dosyası bulunamadı. Bu araç olmadan yalnızca standart önyükleme PAE bayrağı kullanılabilir.", LogLevel.Warning);
                return false;
            }
        }

        #endregion

        #region Vista Extended Kernel Setup (win32ss)

        /// <summary>
        /// Strictly verifies that the current system is Windows Vista SP2 x64 and orchestrates Extended Kernel deployment.
        /// Refuses execution on any other OS or architecture without side effects.
        /// </summary>
        public static bool DeployVistaExtendedKernel(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            logger("[EXT-KERNEL] Windows Vista Extended Kernel sistem uygunluğu denetleniyor...", LogLevel.Info);

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsVistaSp2X64)
            {
                logger($"[HATA] Windows Vista Extended Kernel yalnızca 64-bit Windows Vista SP2 (NT 6.0 SP2 x64) sistemlerde kullanılabilir. Mevcut sistem ({specs.OsName} {specs.ServicePack} {(specs.Is64Bit ? "x64" : "x86")}) uygun olmadığından işlem kesin olarak reddedildi.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("Vista Extended Kernel Kurulumu", logger))
                return false;

            // Look for extended kernel setup binary
            string exkSetup = ProcessRunner.ResolveToolPath(@"extended_kernel\setup.exe");
            if (string.IsNullOrEmpty(exkSetup))
                exkSetup = ProcessRunner.ResolveToolPath("vista_exk_setup.exe");

            if (!string.IsNullOrEmpty(exkSetup) && File.Exists(exkSetup))
            {
                logger($"[EXT-KERNEL] Extended Kernel kurulum paketi bulundu: '{exkSetup}'. Doğrulanıyor ve başlatılıyor...", LogLevel.Info);
                return ProcessRunner.ExecuteTool(exkSetup, "", "Vista Extended Kernel Installer", logger);
            }
            else
            {
                logger("[UYARI] 'tools\\extended_kernel\\setup.exe' veya 'tools\\vista_exk_setup.exe' kurulum paketi bulunamadı.", LogLevel.Warning);
                logger("Lütfen win32ss Vista Extended Kernel kurulum dosyasını 'tools\\extended_kernel\\' klasörüne yerleştirin.", LogLevel.Info);
                return false;
            }
        }

        #endregion

        #region Read-Only PCI / PnP Missing-Driver Inspector

        /// <summary>
        /// Performs a 100% read-only WMI query for PnP devices reporting ConfigManagerErrorCode != 0
        /// so users can identify missing XP/Vista drivers by PCI\VEN_...&amp;DEV_... Hardware ID without risking BSOD.
        /// </summary>
        public static List<PciMissingDeviceInfo> ScanMissingPciDrivers()
        {
            var list = new List<PciMissingDeviceInfo>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, PNPDeviceID, ConfigManagerErrorCode, HardwareID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode != 0"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            string pnpId = (mo["PNPDeviceID"] as string) ?? string.Empty;
                            string name = (mo["Name"] as string) ?? "Bilinmeyen Aygıt";
                            int errCode = 0;
                            if (mo["ConfigManagerErrorCode"] != null)
                            {
                                try { errCode = Convert.ToInt32(mo["ConfigManagerErrorCode"]); } catch { }
                            }

                            string[] hwIds = mo["HardwareID"] as string[];
                            string shortId = ExtractPrimaryHardwareId(hwIds, pnpId);
                            bool isXhci = IsUsb3XhciDevice(name, pnpId, hwIds);

                            list.Add(new PciMissingDeviceInfo
                            {
                                Name = name,
                                PnpDeviceId = pnpId,
                                HardwareIdShort = shortId,
                                ErrorCode = errCode,
                                ErrorDescription = DescribeConfigManagerError(errCode),
                                IsUsb3Xhci = isXhci
                            });
                        }
                    }
                }
            }
            catch
            {
                // Return empty list if WMI is unavailable
            }

            return list;
        }

        private static string ExtractPrimaryHardwareId(string[] hardwareIds, string fallbackPnpId)
        {
            string source = null;
            if (hardwareIds != null && hardwareIds.Length > 0)
            {
                foreach (string h in hardwareIds)
                {
                    if (!string.IsNullOrEmpty(h) &&
                        h.StartsWith(@"PCI\VEN_", StringComparison.OrdinalIgnoreCase))
                    {
                        source = h;
                        break;
                    }
                }
                if (source == null)
                {
                    source = hardwareIds[0];
                }
            }

            if (string.IsNullOrEmpty(source))
            {
                source = fallbackPnpId ?? "Bilinmiyor";
            }

            Match pciMatch = Regex.Match(
                source,
                @"(PCI\\VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}(?:&SUBSYS_[0-9A-F]{8})?)",
                RegexOptions.IgnoreCase);
            if (pciMatch.Success)
            {
                return pciMatch.Groups[1].Value.ToUpperInvariant();
            }

            Match usbMatch = Regex.Match(
                source,
                @"(USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4})",
                RegexOptions.IgnoreCase);
            if (usbMatch.Success)
            {
                return usbMatch.Groups[1].Value.ToUpperInvariant();
            }

            return source;
        }

        public static bool HasMissingUsb3Xhci(List<PciMissingDeviceInfo> devices)
        {
            if (devices == null) return false;
            foreach (var d in devices)
            {
                if (d != null && d.IsUsb3Xhci) return true;
            }
            return false;
        }

        private static bool IsUsb3XhciDevice(string name, string pnpId, string[] hardwareIds)
        {
            string[] tokens = { "xhci", "usb 3.0", "usb 3.1", "usb3", "cc_0c0330", "extensible host controller" };
            string combined = (name ?? string.Empty) + " " + (pnpId ?? string.Empty);
            if (hardwareIds != null && hardwareIds.Length > 0)
            {
                combined += " " + string.Join(" ", hardwareIds);
            }
            foreach (string t in tokens)
            {
                if (combined.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string DescribeConfigManagerError(int code)
        {
            switch (code)
            {
                case 1: return "Yapılandırılmamış (Kod 1)";
                case 10: return "Başlatılamadı (Kod 10)";
                case 18: return "Sürücüyü yeniden yükleyin (Kod 18)";
                case 22: return "Devre dışı (Kod 22)";
                case 28: return "Sürücü yüklü değil (Kod 28)";
                case 31: return "Sürücü yüklenemedi (Kod 31)";
                case 43: return "Aygıt sorun bildirdi (Kod 43)";
                default: return $"Aygıt Hatası (Kod {code})";
            }
        }

        #endregion

        #region Vista Fluidity & RAM Usability Tweaks (Strictly Vista Only, Reversible)

        public static VistaUsabilityStatusInfo InspectVistaUsabilityState()
        {
            var specs = BrowserInstaller.InspectSystem();
            var info = new VistaUsabilityStatusInfo
            {
                IsVista = specs.IsWindowsVista,
                SysMainState = "Mevcut Değil",
                WSearchState = "Mevcut Değil"
            };

            if (!specs.IsWindowsVista)
            {
                info.SummaryText =
                    $"[DEVRE DIŞI] Bu ayarlar yalnızca Windows Vista (SP1/SP2) içindir (Mevcut: {specs.OsName}).";
                return info;
            }

            info.SysMainExists = ReadServiceStartDisabled("SysMain", out bool sysMainDis, out string sysMainText);
            info.SysMainDisabled = sysMainDis;
            info.SysMainState = sysMainText;

            info.WSearchExists = ReadServiceStartDisabled("WSearch", out bool wsearchDis, out string wsearchText);
            info.WSearchDisabled = wsearchDis;
            info.WSearchState = wsearchText;

            try
            {
                using (var pol = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\Windows\Sidebar", false))
                {
                    if (pol != null)
                    {
                        object v = pol.GetValue("TurnOffSidebar");
                        info.SidebarDisabled = v is int && (int)v == 1;
                    }
                }
            }
            catch { }

            info.SummaryText =
                $"Durum — SuperFetch (SysMain): {info.SysMainState} | Arama İndeksleme (WSearch): {info.WSearchState} | " +
                $"Sidebar: {(info.SidebarDisabled ? "Kapalı" : "Açık")}\r\n" +
                "Düşük RAM'li / SSD'li Vista makinelerinde disk ve bellek yükünü azaltır. Tüm değişiklikler yedeklenir ve geri alınabilir.";
            return info;
        }

        private static bool ReadServiceStartDisabled(string serviceName, out bool isDisabled, out string stateLabel)
        {
            isDisabled = false;
            stateLabel = "Mevcut Değil";
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false))
                {
                    if (key == null) return false;
                    object start = key.GetValue("Start");
                    if (start is int s)
                    {
                        if (s == 4) { isDisabled = true; stateLabel = "Devre Dışı"; }
                        else if (s == 2) stateLabel = "Otomatik";
                        else if (s == 3) stateLabel = "Elle";
                        else stateLabel = $"Start={s}";
                        return true;
                    }
                    stateLabel = "Kayıtlı";
                    return true;
                }
            }
            catch
            {
                stateLabel = "Okunamadı";
                return false;
            }
        }

        public static bool SetVistaServiceDisabled(
            System.Windows.Forms.Control uiOwner,
            string serviceName,
            string friendlyName,
            bool disable,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsWindowsVista)
            {
                logger($"[HATA] '{friendlyName}' ayarı yalnızca Windows Vista sistemlerde kullanılabilir.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator($"{friendlyName} ({serviceName})", logger))
                return false;

            string actionLabel = disable ? "Devre Dışı Bırak" : "Yeniden Etkinleştir (Otomatik)";
            var confirm = new PackageConfirmationInfo
            {
                PackageName = $"Vista Servis Ayarı: {friendlyName} ({serviceName})",
                Version = actionLabel,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "sc.exe / net.exe",
                ChangeSummary = $"'{serviceName}' servisi yedeklenerek '{actionLabel}' olarak yapılandırılacaktır.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger($"[İPTAL] '{friendlyName}' değişikliği iptal edildi.", LogLevel.Info);
                return false;
            }

            ProcessRunner.BackupRegistryKey($@"HKLM\SYSTEM\CurrentControlSet\Services\{serviceName}", $"vista_svc_{serviceName}", logger);
            string startMode = disable ? "disabled" : "auto";
            bool cfgOk = ProcessRunner.ExecuteSystemCommand("sc.exe", $"config {serviceName} start= {startMode}", $"{serviceName} start={startMode}", logger, 30000);
            ProcessRunner.ExecuteSystemCommand("net.exe", $"{(disable ? "stop" : "start")} {serviceName}", $"{(disable ? "Stop" : "Start")} {serviceName}", logger, 30000);
            return cfgOk;
        }

        public static bool SetVistaSidebarDisabled(
            System.Windows.Forms.Control uiOwner,
            bool disable,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsWindowsVista)
            {
                logger("[HATA] Windows Sidebar ayarı yalnızca Windows Vista sistemlerde kullanılabilir.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("Windows Vista Sidebar Ayarı", logger))
                return false;

            string actionLabel = disable ? "Başlangıçta Kapat (TurnOffSidebar=1)" : "Yeniden Etkinleştir (TurnOffSidebar=0)";
            var confirm = new PackageConfirmationInfo
            {
                PackageName = "Windows Vista Sidebar",
                Version = actionLabel,
                TargetOs = $"{specs.OsName} ({specs.ServicePack})",
                Architecture = "HKCU Policies\\Windows\\Sidebar",
                ChangeSummary = $"Windows Sidebar ilkesi yedeklenerek '{actionLabel}' olarak ayarlanacaktır.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger("[İPTAL] Sidebar ayarı iptal edildi.", LogLevel.Info);
                return false;
            }

            try
            {
                ProcessRunner.BackupRegistryKey(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Windows\Sidebar", "vista_sidebar_policy", logger);
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\Windows\Sidebar"))
                {
                    if (key == null) return false;
                    key.SetValue("TurnOffSidebar", disable ? 1 : 0, RegistryValueKind.DWord);
                }
                logger($"[BAŞARILI] Windows Sidebar ayarı güncellendi ({actionLabel}).", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Sidebar ayarı güncellenemedi: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        #endregion

        #region Legacy Performance Tweaks

        /// <summary>
        /// Safely backs up registry keys and disables resource-heavy legacy background services
        /// (Indexing Service / cisvc, Error Reporting / ERSvc) if present on the target system.
        /// </summary>
        public static bool ApplyPerformanceTweaks(Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            var specs = BrowserInstaller.InspectSystem();
            if (!specs.IsLegacyTargetOs)
            {
                logger($"[HATA] Eski Sistem Performans Ayarları yalnızca Windows XP ve Windows Vista için tasarlanmıştır (Mevcut: {specs.OsName}). İşlem durduruldu.", LogLevel.Error);
                return false;
            }

            if (!ProcessRunner.RequireAdministrator("Performans İnce Ayarları", logger))
                return false;

            logger("[TWEAKS] Eski sistem performans ve tepkisellik ayarları uygulanıyor...", LogLevel.Info);

            // 1. Disable Indexing Service (cisvc) if service exists
            DisableLegacyServiceIfPresent("cisvc", "Indexing Service", logger);

            // 2. Disable Error Reporting (ERSvc) if service exists
            DisableLegacyServiceIfPresent("ERSvc", "Windows Error Reporting", logger);

            // 3. Speed up desktop menu delay & disable XP Tour balloon (with Registry Backups)
            try
            {
                ProcessRunner.BackupRegistryKey(@"HKCU\Control Panel\Desktop", "perf_desktop", logger);
                using (var desktop = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    if (desktop != null)
                    {
                        desktop.SetValue("MenuShowDelay", "50", RegistryValueKind.String);
                        logger("[REG] MenuShowDelay değeri 50ms olarak ayarlandı.", LogLevel.Success);
                    }
                }

                if (specs.IsWindowsXP)
                {
                    ProcessRunner.BackupRegistryKey(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Applets\Tour", "perf_xptour", logger);
                    using (var tour = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Tour"))
                    {
                        if (tour != null)
                        {
                            tour.SetValue("NoTour", 1, RegistryValueKind.DWord);
                            logger("[REG] Windows XP Turu (Tour) balon bildirimi devre dışı bırakıldı.", LogLevel.Success);
                        }
                    }

                    ProcessRunner.BackupRegistryKey(@"HKLM\SOFTWARE\Microsoft\DrWatson", "perf_drwatson", logger);
                    using (var drw = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\DrWatson"))
                    {
                        if (drw != null)
                        {
                            drw.SetValue("CreateCrashDump", 0, RegistryValueKind.DWord);
                            logger("[REG] Dr. Watson tam bellek dökümü (CrashDump) oluşturma kapatıldı.", LogLevel.Success);
                        }
                    }
                }

                logger("[BAŞARILI] Performans ve tepkisellik ince ayarları başarıyla tamamlandı.", LogLevel.Success);
                return true;
            }
            catch (Exception ex)
            {
                logger($"[HATA] Performans ayarları uygulanırken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static void DisableLegacyServiceIfPresent(string serviceName, string friendlyName, Action<string, LogLevel> logger)
        {
            try
            {
                using (var svcKey = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", false))
                {
                    if (svcKey == null)
                    {
                        logger($"[BİLGİ] '{serviceName}' ({friendlyName}) servisi bu işletim sisteminde mevcut değil; atlandı.", LogLevel.Info);
                        return;
                    }
                }

                ProcessRunner.BackupRegistryKey($@"HKLM\SYSTEM\CurrentControlSet\Services\{serviceName}", $"svc_{serviceName}", logger);
                logger($"[SERVİS] {friendlyName} ({serviceName}) devre dışı bırakılıyor...", LogLevel.Info);
                ProcessRunner.ExecuteSystemCommand("sc.exe", $"config {serviceName} start= disabled", $"Disable {friendlyName}", logger);
                ProcessRunner.ExecuteSystemCommand("net.exe", $"stop {serviceName}", $"Stop {friendlyName}", logger);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] '{serviceName}' servisi yapılandırılamadı: {ex.Message}", LogLevel.Warning);
            }
        }

        #endregion
    }
}
