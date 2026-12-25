using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using LegacyLeon.Theme;

namespace LegacyLeon.Controls
{
    /// <summary>
    /// Frutiger Aero style glossy progress bar with aquatic cyan/emerald gradient fill,
    /// smooth rounded borders, and optional center percentage text.
    /// </summary>
    public class AeroProgressBar : Control
    {
        private int _value = 0;
        private int _minimum = 0;
        private int _maximum = 100;
        private int _borderRadius = 5;
        private bool _showPercentage = true;
        private string _statusText = string.Empty;

        public AeroProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            UpdateStyles();
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(200, 22);
            Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold);
        }

        [Category("Behavior")]
        [DefaultValue(0)]
        public int Value
        {
            get => _value;
            set
            {
                _value = Math.Max(_minimum, Math.Min(_maximum, value));
                Invalidate();
            }
        }

        [Category("Behavior")]
        [DefaultValue(0)]
        public int Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;
                if (_value < _minimum) _value = _minimum;
                Invalidate();
            }
        }

        [Category("Behavior")]
        [DefaultValue(100)]
        public int Maximum
        {
            get => _maximum;
            set
            {
                _maximum = Math.Max(_minimum + 1, value);
                if (_value > _maximum) _value = _maximum;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue(5)]
        public int BorderRadius
        {
            get => _borderRadius;
            set
            {
                _borderRadius = Math.Max(0, value);
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue(true)]
        public bool ShowPercentage
        {
            get => _showPercentage;
            set
            {
                _showPercentage = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue("")]
        public string StatusText
        {
            get => _statusText;
            set
            {
                _statusText = value ?? string.Empty;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;

            // Draw track background (translucent frosted glass)
            using (var trackPath = AeroTheme.CreateRoundedRectanglePath(rect, _borderRadius))
            {
                using (var trackBrush = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(215, 230, 242),
                    Color.FromArgb(235, 245, 252),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(trackBrush, trackPath);
                }

                // Inner track shadow
                using (var shadowPen = new Pen(Color.FromArgb(170, 195, 215), 1f))
                {
                    g.DrawPath(shadowPen, trackPath);
                }

                // Draw filled portion
                float percent = (float)(_value - _minimum) / (_maximum - _minimum);
                int fillWidth = (int)(rect.Width * percent);

                if (fillWidth > 2)
                {
                    var fillRect = new Rectangle(rect.X, rect.Y, fillWidth, rect.Height);
                    using (var fillPath = AeroTheme.CreateRoundedRectanglePath(fillRect, _borderRadius))
                    {
                        GraphicsState savedState = g.Save();
                        g.SetClip(trackPath);

                        // Glossy Aqua / Emerald progress gradient
                        using (var fillBrush = new LinearGradientBrush(
                            fillRect,
                            Color.FromArgb(52, 211, 153),
                            Color.FromArgb(6, 182, 212),
                            LinearGradientMode.Vertical))
                        {
                            g.FillPath(fillBrush, fillPath);
                        }

                        // Top-half glossy sheen
                        AeroTheme.DrawGlossyHighlight(g, fillRect, _borderRadius, 110, 25);

                        // Highlight border for the filled bar
                        using (var borderPen = new Pen(Color.FromArgb(14, 116, 144), 1f))
                        {
                            g.DrawPath(borderPen, fillPath);
                        }

                        g.Restore(savedState);
                    }
                }

                // Outer border
                using (var borderPen = new Pen(AeroTheme.CardBorder, 1f))
                {
                    g.DrawPath(borderPen, trackPath);
                }
            }

            // Status / Percentage text overlay
            if (_showPercentage || !string.IsNullOrEmpty(_statusText))
            {
                int pct = (int)((float)(_value - _minimum) / (_maximum - _minimum) * 100);
                string text;
                if (!string.IsNullOrEmpty(_statusText))
                {
                    text = (_value <= _minimum || !_showPercentage)
                        ? _statusText
                        : $"{_statusText} ({pct}%)";
                }
                else
                {
                    text = $"{pct}%";
                }

                // Shadow
                var shadowRect = new Rectangle(rect.X, rect.Y + 1, rect.Width, rect.Height);
                TextRenderer.DrawText(g, text, Font, shadowRect, Color.FromArgb(80, 255, 255, 255),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, text, Font, rect, AeroTheme.TextDark,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
