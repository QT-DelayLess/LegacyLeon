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
    /// Owner-drawn Frutiger Aero button with glossy top-half highlight arcs,
    /// vibrant aqua gradients, and responsive hover/press interaction states.
    /// Compatible with .NET Framework 3.5 / 4.x GDI+ pipelines.
    /// </summary>
    [DefaultEvent("Click")]
    public class AeroButton : Button
    {
        private bool _isHovered;
        private bool _isPressed;
        private int _borderRadius = 6;
        private bool _isSuccessVariant;
        private bool _isPrimary = true;
        private Image _customIcon;

        public AeroButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            UpdateStyles();
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Font = AeroTheme.GetSafeFont(9f, FontStyle.Bold);
            Size = new Size(130, 34);
            Cursor = Cursors.Hand;
        }

        [Category("Appearance")]
        [Description("Corner radius for the rounded glass effect.")]
        [DefaultValue(6)]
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
        [Description("Uses soft emerald success tones instead of aqua blue.")]
        [DefaultValue(false)]
        public bool IsSuccessVariant
        {
            get => _isSuccessVariant;
            set
            {
                _isSuccessVariant = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [Description("Primary glossy button vs secondary subtle translucent button.")]
        [DefaultValue(true)]
        public bool IsPrimary
        {
            get => _isPrimary;
            set
            {
                _isPrimary = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [Description("Optional small icon rendered on the left of the button text.")]
        [DefaultValue(null)]
        public Image CustomIcon
        {
            get => _customIcon;
            set
            {
                _customIcon = value;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _isPressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;

            // Determine gradient colors based on state and style variant
            Color topColor, bottomColor, borderColor;

            if (!Enabled)
            {
                topColor = AeroTheme.ButtonDisabledTop;
                bottomColor = AeroTheme.ButtonDisabledBottom;
                borderColor = AeroTheme.ButtonDisabledBorder;
            }
            else if (_isSuccessVariant)
            {
                if (_isPressed)
                {
                    topColor = AeroTheme.SuccessDark;
                    bottomColor = Color.FromArgb(4, 120, 87);
                    borderColor = Color.FromArgb(6, 95, 70);
                }
                else if (_isHovered)
                {
                    topColor = Color.FromArgb(110, 231, 183);
                    bottomColor = Color.FromArgb(16, 185, 129);
                    borderColor = Color.FromArgb(5, 150, 105);
                }
                else
                {
                    topColor = AeroTheme.SuccessAccent;
                    bottomColor = AeroTheme.SuccessDark;
                    borderColor = Color.FromArgb(5, 150, 105);
                }
            }
            else if (!_isPrimary)
            {
                // Secondary subtle glass button
                if (_isPressed)
                {
                    topColor = Color.FromArgb(203, 213, 225);
                    bottomColor = Color.FromArgb(148, 163, 184);
                    borderColor = Color.FromArgb(100, 116, 139);
                }
                else if (_isHovered)
                {
                    topColor = Color.FromArgb(241, 245, 249);
                    bottomColor = Color.FromArgb(226, 232, 240);
                    borderColor = Color.FromArgb(56, 189, 248);
                }
                else
                {
                    topColor = Color.FromArgb(248, 250, 252);
                    bottomColor = Color.FromArgb(226, 232, 240);
                    borderColor = Color.FromArgb(203, 213, 225);
                }
            }
            else
            {
                // Standard Primary Aero Aqua Button
                if (_isPressed)
                {
                    topColor = AeroTheme.ButtonPressed;
                    bottomColor = Color.FromArgb(2, 132, 199);
                    borderColor = Color.FromArgb(3, 105, 161);
                }
                else if (_isHovered)
                {
                    topColor = AeroTheme.ButtonHoverTop;
                    bottomColor = AeroTheme.ButtonHoverBottom;
                    borderColor = Color.FromArgb(2, 132, 199);
                }
                else
                {
                    topColor = AeroTheme.ButtonBaseTop;
                    bottomColor = AeroTheme.ButtonBaseBottom;
                    borderColor = Color.FromArgb(2, 132, 199);
                }
            }

            // Draw outer glass glow and background fill
            using (var path = AeroTheme.CreateRoundedRectanglePath(rect, _borderRadius))
            {
                using (var brush = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                }

                // Glossy reflection arc (only when enabled and not pressed flat)
                if (Enabled && !_isPressed)
                {
                    AeroTheme.DrawGlossyHighlight(g, rect, _borderRadius, _isHovered ? 120 : 90, 20);
                }

                // Inner rim light (Vista Aero glass depth)
                if (rect.Width > 4 && rect.Height > 4 && Enabled)
                {
                    var innerRect = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
                    using (var innerPath = AeroTheme.CreateRoundedRectanglePath(innerRect, Math.Max(1, _borderRadius - 1)))
                    using (var innerPen = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
                    {
                        g.DrawPath(innerPen, innerPath);
                    }
                }

                // Border stroke
                using (var borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            // Text and Icon layout
            Color textColor;
            if (!Enabled)
            {
                textColor = Color.FromArgb(148, 163, 184);
            }
            else if (!_isPrimary)
            {
                textColor = AeroTheme.TextDark;
            }
            else
            {
                textColor = Color.White;
            }

            int contentX = 8;
            if (_customIcon != null)
            {
                int iconY = (Height - _customIcon.Height) / 2;
                if (_isPressed) iconY += 1;
                g.DrawImage(_customIcon, new Rectangle(contentX, iconY, _customIcon.Width, _customIcon.Height));
                contentX += _customIcon.Width + 6;
            }

            var textRect = new Rectangle(contentX, _isPressed ? 1 : 0, Width - contentX - 8, Height);

            // Subtle drop shadow for white text on glossy buttons
            if (textColor == Color.White && Enabled)
            {
                var shadowRect = new Rectangle(textRect.X, textRect.Y + 1, textRect.Width, textRect.Height);
                TextRenderer.DrawText(g, Text, Font, shadowRect, Color.FromArgb(90, 0, 50, 80),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
