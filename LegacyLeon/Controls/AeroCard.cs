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
    /// Custom Frutiger Aero container card featuring translucent aquatic fills,
    /// soft 1px sky-blue borders, and an optional glossy header strip.
    /// </summary>
    public class AeroCard : Panel
    {
        private int _borderRadius = 8;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private Image _cardIcon;
        private bool _showHeader = true;
        private Color _headerColor = AeroTheme.CardHeaderFill;
        private Color _fillColor = AeroTheme.CardFill;
        private Color _borderColor = AeroTheme.CardBorder;

        public AeroCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            UpdateStyles();
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Padding = new Padding(12, 38, 12, 12);
        }

        [Category("Appearance")]
        [DefaultValue(8)]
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
        [DefaultValue("")]
        public string Title
        {
            get => _title;
            set
            {
                _title = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue("")]
        public string Subtitle
        {
            get => _subtitle;
            set
            {
                _subtitle = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue(null)]
        public Image CardIcon
        {
            get => _cardIcon;
            set
            {
                _cardIcon = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DefaultValue(true)]
        public bool ShowHeader
        {
            get => _showHeader;
            set
            {
                _showHeader = value;
                Padding = _showHeader ? new Padding(12, 38, 12, 12) : new Padding(12);
                Invalidate();
            }
        }

        [Category("Appearance")]
        public Color HeaderColor
        {
            get => _headerColor;
            set
            {
                _headerColor = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        public Color FillColor
        {
            get => _fillColor;
            set
            {
                _fillColor = value;
                Invalidate();
            }
        }

        [Category("Appearance")]
        public Color BorderColor
        {
            get => _borderColor;
            set
            {
                _borderColor = value;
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

            using (var path = AeroTheme.CreateRoundedRectanglePath(rect, _borderRadius))
            {
                // Main card translucent gradient fill
                using (var fillBrush = new LinearGradientBrush(
                    rect,
                    _fillColor,
                    Color.FromArgb(220, 245, 255),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(fillBrush, path);
                }

                // If Header enabled, draw top header band
                if (_showHeader && !string.IsNullOrEmpty(_title))
                {
                    int headerHeight = Math.Min(32, rect.Height);
                    var headerRect = new Rectangle(rect.X, rect.Y, rect.Width, headerHeight);

                    if (headerRect.Width > 0 && headerRect.Height > 0)
                    {
                        using (var clipPath = AeroTheme.CreateRoundedRectanglePath(rect, _borderRadius))
                        {
                            GraphicsState savedState = g.Save();
                            g.SetClip(clipPath);

                            using (var headerBrush = new LinearGradientBrush(
                                headerRect,
                                Color.FromArgb(240, 250, 255),
                                _headerColor,
                                LinearGradientMode.Vertical))
                            {
                                g.FillRectangle(headerBrush, headerRect);
                            }

                            // Subtle glossy highlight on the card header
                            AeroTheme.DrawGlossyHighlight(g, headerRect, _borderRadius, 60, 10);

                            // Divider line separating header and content
                            using (var divPen = new Pen(Color.FromArgb(180, 220, 245), 1f))
                            {
                                g.DrawLine(divPen, rect.X, headerHeight, rect.Right, headerHeight);
                            }

                            g.Restore(savedState);
                        }

                        // Render header title & icon
                        int titleX = rect.X + 12;
                        if (_cardIcon != null)
                        {
                            g.DrawImage(_cardIcon, titleX, (headerHeight - _cardIcon.Height) / 2, _cardIcon.Width, _cardIcon.Height);
                            titleX += _cardIcon.Width + 6;
                        }

                        int titleWidth = rect.Width - titleX - 10;
                        if (titleWidth > 0)
                        {
                            Font titleFont = AeroTheme.GetSafeFont(9.25f, FontStyle.Bold);
                            TextRenderer.DrawText(g, _title, titleFont,
                                new Rectangle(titleX, 2, titleWidth, headerHeight),
                                AeroTheme.HeaderAccentDark,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        }
                    }
                }

                // Inner glass sheen stroke
                if (rect.Width > 4 && rect.Height > 4)
                {
                    var innerRect = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
                    using (var innerPath = AeroTheme.CreateRoundedRectanglePath(innerRect, Math.Max(1, _borderRadius - 1)))
                    using (var innerPen = new Pen(Color.FromArgb(100, 255, 255, 255), 1f))
                    {
                        g.DrawPath(innerPen, innerPath);
                    }
                }

                // Outer border stroke
                using (var borderPen = new Pen(_borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }
        }
    }
}
