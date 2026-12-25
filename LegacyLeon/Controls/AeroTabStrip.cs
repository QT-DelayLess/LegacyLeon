using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using LegacyLeon.Theme;

namespace LegacyLeon.Controls
{
    /// <summary>
    /// Frutiger Aero glossy tab navigation strip. Renders glass-styled tab buttons
    /// with active aqua gradients and smooth hover transitions.
    /// </summary>
    [DefaultEvent("SelectedIndexChanged")]
    public class AeroTabStrip : Control
    {
        public class TabItem
        {
            public string Title { get; set; }
            public string Subtitle { get; set; }
            public Rectangle Bounds { get; set; }

            public TabItem(string title, string subtitle = "")
            {
                Title = title;
                Subtitle = subtitle;
            }
        }

        private readonly List<TabItem> _tabs = new List<TabItem>();
        private int _selectedIndex = 0;
        private int _hoveredIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public AeroTabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            UpdateStyles();
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Height = 44;
            Font = AeroTheme.GetSafeFont(8.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
        }

        public List<TabItem> Tabs => _tabs;

        [Category("Behavior")]
        [DefaultValue(0)]
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (value >= 0 && value < _tabs.Count && value != _selectedIndex)
                {
                    _selectedIndex = value;
                    Invalidate();
                    SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public void AddTab(string title, string subtitle = "")
        {
            _tabs.Add(new TabItem(title, subtitle));
            RecalculateLayout();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecalculateLayout();
        }

        private void RecalculateLayout()
        {
            if (_tabs.Count == 0 || Width <= 4 || Height <= 6) return;

            int tabSpacing = 6;
            int totalSpacing = tabSpacing * (_tabs.Count - 1);
            int availableWidth = Math.Max(_tabs.Count * 20, Width - totalSpacing - 4);
            int tabWidth = Math.Max(40, availableWidth / _tabs.Count);
            int tabHeight = Math.Max(4, Height - 6);

            int currentX = 2;
            for (int i = 0; i < _tabs.Count; i++)
            {
                int w = (i == _tabs.Count - 1) ? Math.Max(40, Width - currentX - 2) : tabWidth;
                _tabs[i].Bounds = new Rectangle(currentX, 3, w, tabHeight);
                currentX += tabWidth + tabSpacing;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int oldHover = _hoveredIndex;
            _hoveredIndex = -1;

            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].Bounds.Contains(e.Location))
                {
                    _hoveredIndex = i;
                    break;
                }
            }

            if (oldHover != _hoveredIndex)
            {
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoveredIndex = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < _tabs.Count; i++)
                {
                    if (_tabs[i].Bounds.Contains(e.Location))
                    {
                        SelectedIndex = i;
                        break;
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            for (int i = 0; i < _tabs.Count; i++)
            {
                var tab = _tabs[i];
                var rect = tab.Bounds;
                if (rect.Width <= 0 || rect.Height <= 0) continue;

                bool isSelected = (i == _selectedIndex);
                bool isHovered = (i == _hoveredIndex);

                Color topColor, bottomColor, borderColor, textColor;

                if (isSelected)
                {
                    // Glowing cyan-blue gradient with high sheen
                    topColor = AeroTheme.ButtonHoverTop;
                    bottomColor = AeroTheme.HeaderAccentDark;
                    borderColor = Color.FromArgb(14, 116, 144);
                    textColor = Color.White;
                }
                else if (isHovered)
                {
                    topColor = Color.FromArgb(240, 249, 255);
                    bottomColor = Color.FromArgb(215, 238, 250);
                    borderColor = AeroTheme.CardBorder;
                    textColor = AeroTheme.HeaderAccentDark;
                }
                else
                {
                    topColor = Color.FromArgb(230, 244, 254);
                    bottomColor = Color.FromArgb(205, 230, 248);
                    borderColor = Color.FromArgb(180, 215, 240);
                    textColor = AeroTheme.TextDark;
                }

                using (var path = AeroTheme.CreateRoundedRectanglePath(rect, 6))
                {
                    using (var brush = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.Vertical))
                    {
                        g.FillPath(brush, path);
                    }

                    // Glass highlight arc
                    AeroTheme.DrawGlossyHighlight(g, rect, 6, isSelected ? 110 : (isHovered ? 80 : 50), 15);

                    // Inner glass glow for selected
                    if (isSelected && rect.Width > 4 && rect.Height > 4)
                    {
                        var innerRect = new Rectangle(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
                        using (var innerPath = AeroTheme.CreateRoundedRectanglePath(innerRect, 5))
                        using (var innerPen = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
                        {
                            g.DrawPath(innerPen, innerPath);
                        }
                    }

                    using (var pen = new Pen(borderColor, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                // Render Title
                if (isSelected)
                {
                    // Drop shadow for white text
                    var shadowRect = new Rectangle(rect.X, rect.Y + 1, rect.Width, rect.Height);
                    TextRenderer.DrawText(g, tab.Title, Font, shadowRect, Color.FromArgb(80, 0, 40, 70),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }

                TextRenderer.DrawText(g, tab.Title, Font, rect, textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
