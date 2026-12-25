using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LegacyLeon.Theme
{
    /// <summary>
    /// Frutiger Aero design system and centralized rendering utilities for LegacyLeon.
    /// Captures the authentic mid-2000s Windows Aero / Vista aesthetic:
    /// glossy surfaces, aquatic turquoise/sky blue hues, glass highlights, and organic curves.
    /// Includes GDI+ zero-dimension guards and Windows XP font fallback caching.
    /// </summary>
    public static class AeroTheme
    {
        #region Palette Definitions

        // Background Gradient
        public static readonly Color BgGradientTop = Color.FromArgb(224, 242, 254);
        public static readonly Color BgGradientBottom = Color.FromArgb(186, 230, 253);

        // Header / Accent Blues
        public static readonly Color HeaderAccentDark = Color.FromArgb(14, 116, 144);
        public static readonly Color HeaderAccentLight = Color.FromArgb(6, 182, 212);

        // Card Colors
        public static readonly Color CardFill = Color.FromArgb(235, 250, 255);
        public static readonly Color CardBorder = Color.FromArgb(125, 211, 252);
        public static readonly Color CardHeaderFill = Color.FromArgb(210, 240, 252);

        // Button States
        public static readonly Color ButtonBaseTop = Color.FromArgb(56, 189, 248);
        public static readonly Color ButtonBaseBottom = Color.FromArgb(2, 132, 199);

        public static readonly Color ButtonHoverTop = Color.FromArgb(125, 211, 252);
        public static readonly Color ButtonHoverBottom = Color.FromArgb(14, 165, 233);

        public static readonly Color ButtonPressed = Color.FromArgb(3, 105, 161);

        public static readonly Color ButtonDisabledTop = Color.FromArgb(226, 232, 240);
        public static readonly Color ButtonDisabledBottom = Color.FromArgb(203, 213, 225);
        public static readonly Color ButtonDisabledBorder = Color.FromArgb(148, 163, 184);

        // Success / Emerald Accent
        public static readonly Color SuccessAccent = Color.FromArgb(52, 211, 153);
        public static readonly Color SuccessDark = Color.FromArgb(5, 150, 105);

        // Warning & Danger Accents
        public static readonly Color WarningAccent = Color.FromArgb(245, 158, 11);
        public static readonly Color DangerAccent = Color.FromArgb(239, 68, 68);

        // Text Colors
        public static readonly Color TextDark = Color.FromArgb(15, 23, 42);
        public static readonly Color TextMuted = Color.FromArgb(71, 85, 105);
        public static readonly Color TextLight = Color.FromArgb(248, 250, 252);

        // Console / Activity Log
        public static readonly Color ConsoleBackground = Color.FromArgb(10, 25, 41);
        public static readonly Color ConsoleBorder = Color.FromArgb(30, 58, 138);

        // Glass Sheen & Highlights
        public static readonly Color GlassHighlight = Color.FromArgb(80, 255, 255, 255);
        public static readonly Color GlassSheenTop = Color.FromArgb(120, 255, 255, 255);
        public static readonly Color GlassSheenBottom = Color.FromArgb(20, 255, 255, 255);

        #endregion

        #region Font Management & XP Fallback Cache

        private static readonly object _fontLock = new object();
        private static readonly Dictionary<string, Font> _fontCache = new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);
        private static string _resolvedUiFontFamily;
        private static string _resolvedMonoFontFamily;

        /// <summary>
        /// Checks whether a specific font family is installed and supports the requested style.
        /// </summary>
        public static bool IsFontAvailable(string familyName, FontStyle style = FontStyle.Regular)
        {
            if (string.IsNullOrEmpty(familyName)) return false;

            try
            {
                using (var family = new FontFamily(familyName))
                {
                    return family.IsStyleAvailable(style);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string GetResolvedUiFontFamily()
        {
            if (_resolvedUiFontFamily != null) return _resolvedUiFontFamily;

            if (IsFontAvailable("Segoe UI", FontStyle.Regular))
                _resolvedUiFontFamily = "Segoe UI";
            else if (IsFontAvailable("Tahoma", FontStyle.Regular))
                _resolvedUiFontFamily = "Tahoma";
            else
                _resolvedUiFontFamily = FontFamily.GenericSansSerif.Name;

            return _resolvedUiFontFamily;
        }

        private static string GetResolvedMonoFontFamily()
        {
            if (_resolvedMonoFontFamily != null) return _resolvedMonoFontFamily;

            if (IsFontAvailable("Consolas", FontStyle.Regular))
                _resolvedMonoFontFamily = "Consolas";
            else if (IsFontAvailable("Courier New", FontStyle.Regular))
                _resolvedMonoFontFamily = "Courier New";
            else
                _resolvedMonoFontFamily = FontFamily.GenericMonospace.Name;

            return _resolvedMonoFontFamily;
        }

        /// <summary>
        /// Retrieves a cached UI font: Segoe UI if installed (Windows Vista+),
        /// falling back to Tahoma (Windows XP) or GenericSansSerif.
        /// Cached to prevent GDI font handle leaks during paint/layout cycles.
        /// </summary>
        public static Font GetSafeFont(float size, FontStyle style = FontStyle.Regular)
        {
            if (size <= 0f) size = 9f;

            string family = GetResolvedUiFontFamily();
            string cacheKey = string.Format("UI|{0}|{1:F2}|{2}", family, size, (int)style);

            lock (_fontLock)
            {
                Font cached;
                if (_fontCache.TryGetValue(cacheKey, out cached) && cached != null)
                {
                    return cached;
                }

                Font created = CreateFontWithFallback(family, "Tahoma", FontFamily.GenericSansSerif, size, style);
                _fontCache[cacheKey] = created;
                return created;
            }
        }

        /// <summary>
        /// Retrieves a cached terminal/monospace font: Consolas if installed (Windows Vista+),
        /// falling back to Courier New (Windows XP) or GenericMonospace.
        /// </summary>
        public static Font GetSafeMonospaceFont(float size, FontStyle style = FontStyle.Regular)
        {
            if (size <= 0f) size = 9f;

            string family = GetResolvedMonoFontFamily();
            string cacheKey = string.Format("MONO|{0}|{1:F2}|{2}", family, size, (int)style);

            lock (_fontLock)
            {
                Font cached;
                if (_fontCache.TryGetValue(cacheKey, out cached) && cached != null)
                {
                    return cached;
                }

                Font created = CreateFontWithFallback(family, "Courier New", FontFamily.GenericMonospace, size, style);
                _fontCache[cacheKey] = created;
                return created;
            }
        }

        private static Font CreateFontWithFallback(string primary, string secondary, FontFamily genericFallback, float size, FontStyle style)
        {
            try
            {
                if (IsFontAvailable(primary, style))
                    return new Font(primary, size, style);
            }
            catch { }

            try
            {
                if (IsFontAvailable(secondary, style))
                    return new Font(secondary, size, style);
            }
            catch { }

            try
            {
                return new Font(genericFallback, size, style);
            }
            catch
            {
                return SystemFonts.DefaultFont;
            }
        }

        #endregion

        #region Geometry & Drawing Helpers

        /// <summary>
        /// Creates a rounded rectangle GraphicsPath with configurable corner radius and zero-dimension guards.
        /// </summary>
        public static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return path;
            }

            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            int diameter = radius * 2;
            int maxDiameter = Math.Min(bounds.Width, bounds.Height);
            if (diameter > maxDiameter)
            {
                diameter = maxDiameter;
            }

            if (diameter <= 1)
            {
                path.AddRectangle(bounds);
                return path;
            }

            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

            // Top-left
            path.AddArc(arc, 180, 90);

            // Top-right
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);

            // Bottom-right
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);

            // Bottom-left
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);

            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// Draws the authentic Frutiger Aero glossy reflection arc along the top half of a control.
        /// </summary>
        public static void DrawGlossyHighlight(Graphics g, Rectangle bounds, int radius, int topAlpha = 90, int bottomAlpha = 15)
        {
            if (g == null || bounds.Width <= 2 || bounds.Height <= 4) return;

            int highlightHeight = Math.Max(2, bounds.Height / 2);
            var highlightRect = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, highlightHeight);

            if (highlightRect.Width <= 0 || highlightRect.Height <= 0) return;

            int clampedTopAlpha = Math.Max(0, Math.Min(255, topAlpha));
            int clampedBottomAlpha = Math.Max(0, Math.Min(255, bottomAlpha));

            using (var path = CreateTopRoundedPath(highlightRect, Math.Max(1, radius - 1)))
            {
                using (var brush = new LinearGradientBrush(
                    highlightRect,
                    Color.FromArgb(clampedTopAlpha, 255, 255, 255),
                    Color.FromArgb(clampedBottomAlpha, 255, 255, 255),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                }
            }

            // Subtle curved sheen line at the bottom of the highlight
            int x1 = bounds.X + Math.Max(0, radius);
            int x2 = bounds.Right - Math.Max(0, radius);
            if (x2 > x1)
            {
                int sheenAlpha = Math.Max(0, Math.Min(255, clampedBottomAlpha + 20));
                using (var sheenPen = new Pen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f))
                {
                    g.DrawLine(sheenPen, x1, bounds.Y + highlightHeight, x2, bounds.Y + highlightHeight);
                }
            }
        }

        /// <summary>
        /// Creates a path with rounded top corners and flat bottom corners for the glossy upper half.
        /// </summary>
        private static GraphicsPath CreateTopRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return path;
            }

            int diameter = radius * 2;
            if (diameter > bounds.Width) diameter = bounds.Width;
            if (diameter > bounds.Height * 2) diameter = bounds.Height * 2;

            if (diameter <= 1)
            {
                path.AddRectangle(bounds);
                return path;
            }

            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

            // Top-left
            path.AddArc(arc, 180, 90);

            // Top-right
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);

            // Bottom-right and bottom-left straight lines
            path.AddLine(bounds.Right, bounds.Bottom, bounds.Left, bounds.Bottom);
            path.CloseFigure();

            return path;
        }

        /// <summary>
        /// Renders a multi-layer Frutiger Aero glass glow with smooth gradients and border stroke.
        /// </summary>
        public static void DrawGlassGlow(Graphics g, Rectangle bounds, Color topColor, Color bottomColor, Color borderColor, int radius)
        {
            if (g == null || bounds.Width <= 1 || bounds.Height <= 1) return;

            using (var path = CreateRoundedRectanglePath(bounds, radius))
            {
                // Gradient fill
                using (var brush = new LinearGradientBrush(bounds, topColor, bottomColor, LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                }

                // Top glossy highlight
                DrawGlossyHighlight(g, bounds, radius);

                // Outer border
                using (var pen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(pen, path);
                }

                // Inner soft translucent reflection stroke (Vista Aero glass depth)
                if (bounds.Width > 4 && bounds.Height > 4)
                {
                    var innerRect = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2);
                    if (innerRect.Width > 0 && innerRect.Height > 0)
                    {
                        using (var innerPath = CreateRoundedRectanglePath(innerRect, Math.Max(1, radius - 1)))
                        using (var innerPen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
                        {
                            g.DrawPath(innerPen, innerPath);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Paints the full-window Frutiger Aero aqua background gradient.
        /// </summary>
        public static void PaintBackgroundGradient(Graphics g, Rectangle bounds)
        {
            if (g == null || bounds.Width <= 0 || bounds.Height <= 0) return;

            using (var brush = new LinearGradientBrush(bounds, BgGradientTop, BgGradientBottom, 90f))
            {
                g.FillRectangle(brush, bounds);
            }

            // Subtle aqua glass atmospheric light effect in upper quadrant
            int radialWidth = bounds.Width + 200;
            int radialHeight = bounds.Height / 2;
            if (radialWidth > 4 && radialHeight > 4)
            {
                var radialBounds = new Rectangle(bounds.X - 100, bounds.Y - 50, radialWidth, radialHeight);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(radialBounds);
                    using (var pgb = new PathGradientBrush(path))
                    {
                        pgb.CenterColor = Color.FromArgb(65, 255, 255, 255);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 255, 255) };
                        g.FillRectangle(pgb, bounds);
                    }
                }
            }
        }

        #endregion
    }
}
