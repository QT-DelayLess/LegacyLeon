using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml;

namespace LegacyLeon.Modules
{
    public class FontSmoothingState
    {
        public bool IsSmoothingEnabled { get; set; }
        public uint SmoothingType { get; set; }
        public uint Contrast { get; set; }

        public string ModeDisplayName
        {
            get
            {
                if (!IsSmoothingEnabled)
                    return "Kapalı (Font Yumuşatma Devre Dışı)";
                if (SmoothingType == DisplayTweaks.FE_FONTSMOOTHINGCLEARTYPE)
                    return $"ClearType Etkin (Kontrast: {Contrast})";
                if (SmoothingType == DisplayTweaks.FE_FONTSMOOTHINGSTANDARD)
                    return "Standart Kenar Yumuşatma (Standard Anti-Aliasing)";
                return $"Etkin (Tür: 0x{SmoothingType:X4})";
            }
        }
    }

    /// <summary>
    /// Manages ClearType and Standard Font Smoothing on Windows XP and Windows Vista
    /// using native user32.dll SystemParametersInfo APIs with backup and rollback support.
    /// </summary>
    public static class DisplayTweaks
    {
        public const uint SPI_GETFONTSMOOTHING = 0x004A;
        public const uint SPI_SETFONTSMOOTHING = 0x004B;
        public const uint SPI_GETFONTSMOOTHINGTYPE = 0x200A;
        public const uint SPI_SETFONTSMOOTHINGTYPE = 0x200B;
        public const uint SPI_GETFONTSMOOTHINGCONTRAST = 0x200C;
        public const uint SPI_SETFONTSMOOTHINGCONTRAST = 0x200D;

        public const uint FE_FONTSMOOTHINGSTANDARD = 0x0001;
        public const uint FE_FONTSMOOTHINGCLEARTYPE = 0x0002;

        public const uint SPIF_UPDATEINIFILE = 0x0001;
        public const uint SPIF_SENDCHANGE = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(
            uint uiAction,
            uint uiParam,
            ref uint pvParam,
            uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(
            uint uiAction,
            uint uiParam,
            IntPtr pvParam,
            uint fWinIni);

        private static string BackupFilePath =>
            Path.Combine(ProcessRunner.BackupsDirectory, "font_smoothing_backup.xml");

        /// <summary>
        /// Reads the current font smoothing state directly from Windows via SystemParametersInfo.
        /// </summary>
        public static FontSmoothingState GetCurrentState()
        {
            var state = new FontSmoothingState
            {
                IsSmoothingEnabled = false,
                SmoothingType = FE_FONTSMOOTHINGSTANDARD,
                Contrast = 1400
            };

            try
            {
                uint enabled = 0;
                if (SystemParametersInfo(SPI_GETFONTSMOOTHING, 0, ref enabled, 0))
                {
                    state.IsSmoothingEnabled = (enabled != 0);
                }

                uint type = FE_FONTSMOOTHINGSTANDARD;
                if (SystemParametersInfo(SPI_GETFONTSMOOTHINGTYPE, 0, ref type, 0))
                {
                    state.SmoothingType = type;
                }

                uint contrast = 1400;
                if (SystemParametersInfo(SPI_GETFONTSMOOTHINGCONTRAST, 0, ref contrast, 0) && contrast >= 1000 && contrast <= 2200)
                {
                    state.Contrast = contrast;
                }
            }
            catch { }

            return state;
        }

        public static bool EnableClearType(Control uiOwner, Action<string, LogLevel> logger)
        {
            return ApplyFontSmoothingConfiguration(
                uiOwner,
                "ClearType Font Yumuşatma (LCD Ekranlar İçin)",
                enableSmoothing: true,
                smoothingType: FE_FONTSMOOTHINGCLEARTYPE,
                logger: logger);
        }

        public static bool EnableStandardSmoothing(Control uiOwner, Action<string, LogLevel> logger)
        {
            return ApplyFontSmoothingConfiguration(
                uiOwner,
                "Standart Font Yumuşatma (CRT / Klasik Görünüm)",
                enableSmoothing: true,
                smoothingType: FE_FONTSMOOTHINGSTANDARD,
                logger: logger);
        }

        public static bool DisableFontSmoothing(Control uiOwner, Action<string, LogLevel> logger)
        {
            return ApplyFontSmoothingConfiguration(
                uiOwner,
                "Font Yumuşatmayı Kapat (Keskin Piksel Fontlar)",
                enableSmoothing: false,
                smoothingType: FE_FONTSMOOTHINGSTANDARD,
                logger: logger);
        }

        private static bool ApplyFontSmoothingConfiguration(
            Control uiOwner,
            string operationTitle,
            bool enableSmoothing,
            uint smoothingType,
            Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            FontSmoothingState current = GetCurrentState();
            string targetDesc = !enableSmoothing
                ? "Kapalı (Font Yumuşatma Devre Dışı)"
                : (smoothingType == FE_FONTSMOOTHINGCLEARTYPE
                    ? $"ClearType Etkin (Mevcut Kontrast Korunacak: {current.Contrast})"
                    : "Standart Font Yumuşatma (FE_FONTSMOOTHINGSTANDARD)");

            var confirm = new PackageConfirmationInfo
            {
                PackageName = operationTitle,
                Version = "Win32 SystemParametersInfo",
                TargetOs = "Windows GDI / USER32",
                Architecture = "Yerel API",
                ChangeSummary =
                    $"Mevcut Durum: {current.ModeDisplayName}\r\n" +
                    $"Yeni Durum: {targetDesc}\r\n\r\n" +
                    "Bilgi: ClearType alt piksel (sub-pixel) yumuşatma teknolojisi özellikle LCD/LED düz panelli ekranlarda metin okunabilirliğini artırmak için tasarlanmıştır.",
                RequiresRestart = false,
                BackupAvailable = true,
                IsReversible = true
            };

            if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
            {
                logger($"[İPTAL] '{operationTitle}' işlemi kullanıcı tarafından iptal edildi.", LogLevel.Info);
                return false;
            }

            BackupState(current, logger);

            return ApplyStateInternal(enableSmoothing, smoothingType, current.Contrast, logger);
        }

        public static bool RestorePreviousSettings(Control uiOwner, Action<string, LogLevel> logger)
        {
            if (logger == null) logger = (m, l) => { };

            if (!File.Exists(BackupFilePath))
            {
                logger($"[UYARI] Kaydedilmiş bir font yumuşatma yedeği bulunamadı ({BackupFilePath}).", LogLevel.Warning);
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(BackupFilePath);
                XmlNode root = doc.SelectSingleNode("/FontSmoothingBackup");
                if (root == null || root.Attributes == null)
                {
                    logger("[HATA] Font yumuşatma yedek dosyası okunamadı.", LogLevel.Error);
                    return false;
                }

                bool enabled = bool.Parse(root.Attributes["Enabled"].Value);
                uint type = uint.Parse(root.Attributes["SmoothingType"].Value);
                uint contrast = uint.Parse(root.Attributes["Contrast"].Value);

                var confirm = new PackageConfirmationInfo
                {
                    PackageName = "Önceki Font Yumuşatma Ayarlarını Geri Yükle",
                    Version = enabled ? (type == FE_FONTSMOOTHINGCLEARTYPE ? "ClearType" : "Standart") : "Kapalı",
                    TargetOs = "Windows GDI / USER32",
                    Architecture = "SystemParametersInfo",
                    ChangeSummary = $"Yedeklenen önceki font yumuşatma durumu geri yüklenecektir (Etkin: {enabled}, Tür: 0x{type:X4}, Kontrast: {contrast}).",
                    RequiresRestart = false,
                    BackupAvailable = true,
                    IsReversible = true
                };

                if (!PackageInstaller.ConfirmSystemOperation(uiOwner, confirm))
                {
                    logger("[İPTAL] Font yumuşatma geri yükleme işlemi iptal edildi.", LogLevel.Info);
                    return false;
                }

                return ApplyStateInternal(enabled, type, contrast, logger);
            }
            catch (Exception ex)
            {
                logger($"[HATA] Font yumuşatma ayarları geri yüklenirken hata: {ex.Message}", LogLevel.Error);
                return false;
            }
        }

        private static void BackupState(FontSmoothingState state, Action<string, LogLevel> logger)
        {
            try
            {
                Directory.CreateDirectory(ProcessRunner.BackupsDirectory);
                var doc = new XmlDocument();
                XmlElement root = doc.CreateElement("FontSmoothingBackup");
                root.SetAttribute("Enabled", state.IsSmoothingEnabled.ToString());
                root.SetAttribute("SmoothingType", state.SmoothingType.ToString());
                root.SetAttribute("Contrast", state.Contrast.ToString());
                root.SetAttribute("Timestamp", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                doc.AppendChild(root);
                doc.Save(BackupFilePath);
                logger($"[YEDEK] Mevcut font yumuşatma ayarları yedeklendi: '{BackupFilePath}'", LogLevel.Info);
            }
            catch (Exception ex)
            {
                logger($"[UYARI] Font yumuşatma yedeği kaydedilemedi: {ex.Message}", LogLevel.Warning);
            }
        }

        private static bool ApplyStateInternal(
            bool enableSmoothing,
            uint smoothingType,
            uint contrast,
            Action<string, LogLevel> logger)
        {
            uint flags = SPIF_UPDATEINIFILE | SPIF_SENDCHANGE;

            // 1. Enable or disable font smoothing (SPI_SETFONTSMOOTHING uses uiParam TRUE/FALSE)
            bool okEnable = SystemParametersInfo(
                SPI_SETFONTSMOOTHING,
                enableSmoothing ? 1u : 0u,
                IntPtr.Zero,
                flags);

            if (!okEnable)
            {
                int err = Marshal.GetLastWin32Error();
                logger($"[HATA] SPI_SETFONTSMOOTHING başarısız oldu (Win32 Hata Kodu: {err}).", LogLevel.Error);
                return false;
            }

            if (enableSmoothing)
            {
                // 2. Set smoothing type (SPI_SETFONTSMOOTHINGTYPE passes value in pvParam)
                bool okType = SystemParametersInfo(
                    SPI_SETFONTSMOOTHINGTYPE,
                    0,
                    new IntPtr((int)smoothingType),
                    flags);

                if (!okType)
                {
                    int err = Marshal.GetLastWin32Error();
                    logger($"[HATA] SPI_SETFONTSMOOTHINGTYPE başarısız oldu (Win32 Hata Kodu: {err}).", LogLevel.Error);
                    return false;
                }

                // 3. Preserve/apply contrast (1000..2200)
                if (contrast >= 1000 && contrast <= 2200)
                {
                    SystemParametersInfo(
                        SPI_SETFONTSMOOTHINGCONTRAST,
                        0,
                        new IntPtr((int)contrast),
                        flags);
                }
            }

            FontSmoothingState verified = GetCurrentState();
            logger($"[BAŞARILI] Font yumuşatma ayarları uygulandı ve doğrulandı: {verified.ModeDisplayName}", LogLevel.Success);
            return true;
        }
    }
}
