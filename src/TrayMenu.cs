// The right-click menu of the tray icon, drawn in MicNap's own light or dark colours (following the
// taskbar, like Windows' own tray menus), with rounded corners on Windows 11 and a status line on top.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MicNap
{
    internal sealed class TrayMenu : ContextMenuStrip
    {
        private readonly ToolStripLabel _status;
        private readonly ToolStripLabel _volumeLabel;
        private MenuRenderer _renderer;
        private bool _lightTaskbar;
        private bool _blocked;
        private int _microphones;

        public TrayMenu(bool lightTaskbar)
        {
            _lightTaskbar = lightTaskbar;
            _renderer = new MenuRenderer(lightTaskbar);
            Renderer = _renderer;
            Font = new Font("Segoe UI", 10f);
            ShowCheckMargin = false;
            ShowImageMargin = true;
            Padding = new Padding(4, 6, 4, 6);

            _status = new ToolStripLabel
            {
                Font = new Font("Segoe UI Semibold", 10f),
                ImageScaling = ToolStripItemImageScaling.None,
                Padding = new Padding(0, 4, 0, 6),
            };
            ToggleItem = NewItem(string.Empty);
            ToggleItem.Font = new Font("Segoe UI Semibold", 10f);
            AutostartItem = NewItem("Start with Windows");

            // "Sound volume" and the slider under it. Clicking the slider does not close the menu.
            _volumeLabel = new ToolStripLabel("Sound volume") { Tag = MenuRenderer.Muted, Padding = new Padding(0, 4, 0, 0) };
            float scale = DeviceDpi / 96f;
            Volume = new VolumeSlider { Size = new Size((int)(230 * scale), (int)(32 * scale)) };
            var volumeHost = new ToolStripControlHost(Volume)
            {
                AutoSize = false,
                Size = Volume.Size,
                Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                AccessibleName = "Sound volume",
            };
            QuitItem = NewItem("Quit");

            Items.Add(_status);
            Items.Add(new ToolStripSeparator());
            Items.Add(ToggleItem);
            Items.Add(AutostartItem);
            Items.Add(new ToolStripSeparator());
            Items.Add(_volumeLabel);
            Items.Add(volumeHost);
            Items.Add(new ToolStripSeparator());
            Items.Add(QuitItem);
            ApplySliderColors();
        }

        public ToolStripMenuItem ToggleItem { get; }

        public ToolStripMenuItem AutostartItem { get; }

        public VolumeSlider Volume { get; }

        public ToolStripMenuItem QuitItem { get; }

        /// <summary>Shows the microphones' state in the menu.</summary>
        public void SetState(bool blocked, int microphones, string shortcut)
        {
            _blocked = blocked;
            _microphones = microphones;
            ToggleItem.Text = blocked ? "Wake up mic" : "Put mic to sleep";
            ToggleItem.ShortcutKeyDisplayString = shortcut;
            UpdateStatus();
        }

        /// <summary>Switches between the light and dark look (when the Windows theme changes).</summary>
        public void SetTheme(bool lightTaskbar)
        {
            _lightTaskbar = lightTaskbar;
            _renderer = new MenuRenderer(lightTaskbar) { Rounded = _renderer.Rounded };
            Renderer = _renderer;
            ApplySliderColors();
            if (IsHandleCreated)
            {
                SetBorderColor();
            }

            UpdateStatus();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // Windows 11 rounds the corners and draws a thin border; older Windows keep square corners
            // and the renderer draws the border itself.
            _renderer.Rounded = Dwm.Set(Handle, Dwm.WindowCornerPreference, Dwm.CornerRound);
            SetBorderColor();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _status.Image?.Dispose();
            }

            base.Dispose(disposing);
        }

        private static ToolStripMenuItem NewItem(string text) => new(text)
        {
            Padding = new Padding(0, 5, 0, 5),
        };

        private void UpdateStatus()
        {
            _status.Text = _microphones == 0 ? "No mic found"
                : _blocked ? "Mic is napping"
                : "Mic is awake";
            _status.ForeColor = _renderer.Text;

            int size = (int)Math.Round(18 * DeviceDpi / 96f);
            var image = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(image))
            {
                TrayIcons.DrawGlyph(g, size, _blocked, _lightTaskbar);
            }

            Image? old = _status.Image;
            _status.Image = image;
            old?.Dispose();
        }

        private void ApplySliderColors() =>
            Volume.SetColors(_renderer.Background, _renderer.Text, _renderer.Border, _renderer.Accent);

        private void SetBorderColor()
        {
            _ = Dwm.Set(Handle, Dwm.BorderColor, Dwm.ColorRef(_renderer.Border));
        }

        /// <summary>Flat colours, rounded highlight, a green check mark: no grey gutter, no 3D lines.</summary>
        private sealed class MenuRenderer : ToolStripRenderer
        {
            public MenuRenderer(bool light)
            {
                Background = light ? Color.White : Color.FromArgb(0x2C, 0x32, 0x3A);
                Hover = light ? Color.FromArgb(0xEE, 0xF0, 0xF3) : Color.FromArgb(0x3C, 0x44, 0x4F);
                Text = light ? Theme.Light.Text : Theme.Dark.Text;
                SecondaryText = light ? Theme.Light.SecondaryText : Theme.Dark.SecondaryText;
                Border = light ? Theme.Light.Border : Theme.Dark.Border;
                Accent = light ? Theme.Light.Accent : Theme.Dark.Accent;
            }

            /// <summary>Put in an item's Tag to draw its text in the softer colour (e.g. a small heading).</summary>
            public static readonly object Muted = new();

            public bool Rounded { get; set; }

            public Color Background { get; }

            public Color Hover { get; }

            public Color Text { get; }

            public Color SecondaryText { get; }

            public Color Border { get; }

            public Color Accent { get; }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.Clear(Background);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                if (!Rounded)
                {
                    using var pen = new Pen(Border);
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                }
            }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
            {
                // No grey strip on the left.
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected || !e.Item.Enabled)
                {
                    return;
                }

                float scale = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
                var rect = new RectangleF(2 * scale, 1, e.Item.Width - 4 * scale, e.Item.Height - 2);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using GraphicsPath path = Shapes.RoundedRect(rect, 4 * scale);
                using var brush = new SolidBrush(Hover);
                e.Graphics.FillPath(brush, path);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                // The shortcut ("Ctrl+Alt+M") is drawn by the same call, in a softer colour.
                bool shortcut = e.Item is ToolStripMenuItem item && e.Text == item.ShortcutKeyDisplayString;
                bool muted = ReferenceEquals(e.Item.Tag, Muted);
                e.TextColor = !e.Item.Enabled || shortcut || muted ? SecondaryText : Text;

                // WinForms places a menu item's text a few pixels too high: centre it in the item, so it
                // lines up with the check mark and the highlight.
                if (e.Item is ToolStripMenuItem)
                {
                    Rectangle r = e.TextRectangle;
                    e.TextRectangle = new Rectangle(r.X, (e.Item.Height - r.Height) / 2, r.Width, r.Height);
                }

                base.OnRenderItemText(e);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                float scale = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
                int y = e.Item.Height / 2;
                using var pen = new Pen(Border);
                e.Graphics.DrawLine(pen, 10 * scale, y, e.Item.Width - 10 * scale, y);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                float scale = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
                RectangleF r = e.ImageRectangle;
                float s = Math.Min(r.Width, r.Height);
                // A little to the right of its column, so it does not hug the menu's left edge.
                float x = r.X + (r.Width - s) / 2 + 7 * scale;
                float y = r.Y + (r.Height - s) / 2;

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Accent, 2f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                e.Graphics.DrawLines(pen, new[]
                {
                    new PointF(x + s * 0.18f, y + s * 0.52f),
                    new PointF(x + s * 0.40f, y + s * 0.74f),
                    new PointF(x + s * 0.82f, y + s * 0.28f),
                });
            }
        }
    }
}
