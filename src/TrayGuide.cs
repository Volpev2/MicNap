// A small animated picture, shown after installing, that teaches how to bring the MicNap icon out of
// the hidden icons (the ^ arrow next to the clock) onto the taskbar. Windows hides new tray icons
// there by default, and an app is not supposed to move itself out: the user has to do it once.
// Drawn in code, so it follows the light or dark theme and stays sharp at any screen scale.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MicNap
{
    internal sealed class TrayGuide : Control
    {
        // Height of the picture and of the caption under it, in 96-dpi units.
        public const int SceneHeight96 = 140;
        public const int CaptionHeight96 = 30;

        private const int LoopMs = 6400;

        private readonly Theme _theme;
        private readonly float _scale;
        private readonly Bitmap _micIcon;
        private readonly Timer _timer;
        private readonly bool _animate;
        private readonly DateTime _start = DateTime.UtcNow;
        private readonly Font _clockFont = new("Segoe UI", 8.5f);

        public TrayGuide(Theme theme, float scale)
        {
            _theme = theme;
            _scale = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = theme.Background;
            Font = new Font("Segoe UI", 10f);
            AccessibleRole = AccessibleRole.Animation;
            AccessibleName = "Click the ^ arrow next to the clock, then drag the MicNap microphone onto the taskbar.";

            _micIcon = new Bitmap(S(18), S(18));
            using (Graphics g = Graphics.FromImage(_micIcon))
            {
                // Same look as the real tray icon on a taskbar of this theme.
                TrayIcons.DrawGlyph(g, S(18), blocked: false, lightTaskbar: !theme.IsDark);
            }

            // People who turned off animations in Windows get one still picture that shows both steps.
            _animate = AnimationsEnabled();
            _timer = new Timer { Interval = 33 }; // about 30 frames a second: smooth enough, half the work of 60
            _timer.Tick += (_, _) => Invalidate();
            if (_animate)
            {
                _timer.Start();
            }
        }

        /// <summary>True if the user already moved the MicNap icon out of the hidden icons (Windows 11).
        /// Windows keeps one key per tray icon under NotifyIconSettings, with IsPromoted = 1 when it is shown.</summary>
        public static bool IsIconOnTaskbar()
        {
            try
            {
                using RegistryKey? root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
                if (root == null)
                {
                    return false;
                }

                foreach (string name in root.GetSubKeyNames())
                {
                    using RegistryKey? key = root.OpenSubKey(name);
                    if (key?.GetValue("ExecutablePath") is string path
                        && path.EndsWith(@"\MicNap.exe", StringComparison.OrdinalIgnoreCase)
                        && key.GetValue("IsPromoted") is int promoted && promoted == 1)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or System.IO.IOException or UnauthorizedAccessException)
            {
                // Can't tell: show the guide, it does no harm.
            }

            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _micIcon.Dispose();
                _clockFont.Dispose();
            }

            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            _timer.Enabled = Visible && _animate;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float t = _animate ? (float)((DateTime.UtcNow - _start).TotalMilliseconds % LoopMs) : 2900f;
            var scene = new RectangleF(0, 0, Width, S(SceneHeight96));
            DrawScene(g, scene, t);

            string caption = !_animate ? "Click ^ next to the clock, then drag the microphone onto the taskbar"
                : t < 1300 ? "1.  Click the ^ arrow next to the clock"
                : t < 4100 ? "2.  Drag the microphone onto the taskbar"
                : "Done: MicNap stays in sight";
            var captionRect = new Rectangle(0, (int)scene.Bottom + S(6), Width, S(CaptionHeight96) - S(6));
            TextRenderer.DrawText(g, caption, Font, captionRect, _theme.Text, _theme.Background,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix
                | TextFormatFlags.WordBreak);
        }

        // Timeline of one loop (ms): cursor to ^ (0-900), click (900-1100, the hidden icons open),
        // cursor to the microphone (1100-2000), press (2000-2200), drag it down onto the taskbar
        // (2200-3500), drop and the hidden icons close (3500-3800), pause, then start again.
        private void DrawScene(Graphics g, RectangleF r, float t)
        {
            bool dark = _theme.IsDark;
            Color desktop = dark ? Color.FromArgb(0x14, 0x17, 0x1C) : Color.FromArgb(0xE4, 0xE8, 0xEE);
            Color taskbar = dark ? Color.FromArgb(0x24, 0x27, 0x2D) : Color.FromArgb(0xF9, 0xF9, 0xFB);
            Color line = dark ? Color.FromArgb(0x3A, 0x40, 0x48) : Color.FromArgb(0xD0, 0xD5, 0xDC);
            Color glyph = dark ? Color.FromArgb(0xC8, 0xCD, 0xD4) : Color.FromArgb(0x4A, 0x50, 0x58);
            Color other = dark ? Color.FromArgb(0x55, 0x5C, 0x66) : Color.FromArgb(0xB4, 0xBA, 0xC3);
            Color highlight = Color.FromArgb(dark ? 60 : 45, _theme.Accent);

            using (GraphicsPath clip = Shapes.RoundedRect(r, S(8)))
            using (var brush = new SolidBrush(desktop))
            {
                g.FillPath(brush, clip);
                g.SetClip(clip);
            }

            // Taskbar with, from the right: clock, speaker, ^ arrow, and the free spot for MicNap.
            float barH = S(38);
            var bar = new RectangleF(r.X, r.Bottom - barH, r.Width, barH);
            using (var brush = new SolidBrush(taskbar))
            using (var pen = new Pen(line, 1f))
            {
                g.FillRectangle(brush, bar);
                g.DrawLine(pen, bar.Left, bar.Top, bar.Right, bar.Top);
            }

            float midY = bar.Top + barH / 2;
            float clockX = r.Right - S(58);
            TextRenderer.DrawText(g, "12:30", _clockFont, new Rectangle((int)clockX, (int)bar.Top, S(48), (int)barH),
                glyph, taskbar, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            float speakerX = clockX - S(22);
            DrawSpeaker(g, speakerX, midY, glyph);

            // Like Windows 11, an icon brought out of the hidden icons sits between the ^ arrow and the
            // speaker: the arrow slides left to make room when it is dropped, and back when the loop restarts.
            float baseChevronX = speakerX - S(34);
            float room = t < 3100 ? 0 : t < 5800 ? Ease((t - 3100) / 400f) : 1 - Ease((t - 5800) / 500f);
            float chevronX = baseChevronX - room * S(32);
            bool open = t >= 1000 && t < 3700;
            var chevronBox = new RectangleF(chevronX - S(13), midY - S(13), S(26), S(26));
            if (open || (t >= 900 && t < 1100))
            {
                using var brush = new SolidBrush(Color.FromArgb(dark ? 40 : 22, dark ? Color.White : Color.Black));
                using GraphicsPath box = Shapes.RoundedRect(chevronBox, S(4));
                g.FillPath(brush, box);
            }

            using (var pen = new Pen(glyph, 1.6f * _scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float w = S(5);
                float dy = open ? S(2) : -S(2); // ^ when closed, v when open, like Windows 11
                g.DrawLines(pen, new[]
                {
                    new PointF(chevronX - w, midY - dy), new PointF(chevronX, midY + dy), new PointF(chevronX + w, midY - dy),
                });
            }

            var slot = new PointF(speakerX - S(30), midY);
            float icon = _micIcon.Width;

            // The hidden icons: a small panel above the ^ arrow with a 3 x 2 grid of icons.
            float cell = S(18);
            float gap = S(12);
            float popW = 3 * cell + 4 * gap;
            float popH = 2 * cell + 3 * gap;
            var pop = new RectangleF(baseChevronX - popW / 2, bar.Top - S(8) - popH, popW, popH);
            PointF CellCenter(int col, int row) =>
                new(pop.X + gap + col * (cell + gap) + cell / 2, pop.Y + gap + row * (cell + gap) + cell / 2);
            PointF micHome = CellCenter(0, 0);

            if (open)
            {
                using (GraphicsPath panel = Shapes.RoundedRect(pop, S(8)))
                using (var brush = new SolidBrush(taskbar))
                using (var pen = new Pen(line, 1f))
                {
                    g.FillPath(brush, panel);
                    g.DrawPath(pen, panel);
                }

                using var otherBrush = new SolidBrush(other);
                for (int row = 0; row < 2; row++)
                {
                    for (int col = 0; col < 3; col++)
                    {
                        if (row == 0 && col == 0)
                        {
                            continue;
                        }

                        PointF c = CellCenter(col, row);
                        float d = S(13);
                        if ((row + col) % 2 == 0)
                        {
                            g.FillEllipse(otherBrush, c.X - d / 2, c.Y - d / 2, d, d);
                        }
                        else
                        {
                            using GraphicsPath sq = Shapes.RoundedRect(new RectangleF(c.X - d / 2, c.Y - d / 2, d, d), S(3));
                            g.FillPath(otherBrush, sq);
                        }
                    }
                }
            }

            // Where the microphone icon is: in the hidden icons, being dragged, or on the taskbar.
            PointF micAt;
            bool micVisible;
            if (t < 2200)
            {
                micAt = micHome;
                micVisible = open;
            }
            else if (t < 3500)
            {
                micAt = Lerp(micHome, slot, Ease((t - 2200) / 1300f));
                micVisible = true;
            }
            else
            {
                micAt = slot;
                micVisible = t < 5800;
            }

            if (t >= 3500)
            {
                // A soft glow on the taskbar spot for a moment after the drop.
                float glow = Math.Clamp(1 - (t - 3500) / 1400f, 0, 1);
                if (glow > 0)
                {
                    float d = icon + S(12);
                    using var brush = new SolidBrush(Color.FromArgb((int)(highlight.A * glow * 2.2f), highlight));
                    g.FillEllipse(brush, slot.X - d / 2, slot.Y - d / 2, d, d);
                }
            }

            if (micVisible)
            {
                bool lifted = t >= 2000 && t < 3500;
                if (lifted)
                {
                    float d = icon + S(10);
                    using var brush = new SolidBrush(highlight);
                    g.FillEllipse(brush, micAt.X - d / 2, micAt.Y - d / 2, d, d);
                }

                g.DrawImage(_micIcon, micAt.X - icon / 2, micAt.Y - icon / 2, icon, icon);
            }

            // The mouse pointer.
            var start = new PointF(r.X + r.Width * 0.38f, r.Y + r.Height * 0.30f);
            var onChevron = new PointF(chevronX + S(2), midY + S(2));
            var onMic = new PointF(micHome.X + S(3), micHome.Y + S(3));
            PointF cursor;
            if (t < 900)
            {
                cursor = Lerp(start, onChevron, Ease(t / 900f));
            }
            else if (t < 1100)
            {
                cursor = onChevron;
            }
            else if (t < 2000)
            {
                cursor = Lerp(onChevron, onMic, Ease((t - 1100) / 900f));
            }
            else if (t < 2200)
            {
                cursor = onMic;
            }
            else if (t < 3500)
            {
                cursor = new PointF(micAt.X + S(3), micAt.Y + S(3));
            }
            else
            {
                var rest = new PointF(slot.X + S(3), slot.Y + S(3));
                var away = new PointF(slot.X + S(40), slot.Y - S(46));
                cursor = t < 4100 ? rest : Lerp(rest, away, Ease(Math.Min(1, (t - 4100) / 800f)));
            }

            bool pressed = (t >= 900 && t < 1100) || (t >= 2000 && t < 3500);
            DrawPointer(g, cursor, pressed ? 0.88f : 1f);

            g.ResetClip();
        }

        private void DrawSpeaker(Graphics g, float x, float y, Color color)
        {
            using var brush = new SolidBrush(color);
            using var pen = new Pen(color, 1.4f * _scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillPolygon(brush, new[]
            {
                new PointF(x - S(6), y - S(2)), new PointF(x - S(3), y - S(2)), new PointF(x + S(1), y - S(6)),
                new PointF(x + S(1), y + S(6)), new PointF(x - S(3), y + S(2)), new PointF(x - S(6), y + S(2)),
            });
            g.DrawArc(pen, x - S(1), y - S(4), S(6), S(8), -50, 100);
        }

        private void DrawPointer(Graphics g, PointF tip, float size)
        {
            float k = _scale * 1.15f * size;
            PointF P(float x, float y) => new(tip.X + x * k, tip.Y + y * k);
            PointF[] arrow =
            {
                P(0, 0), P(0, 16), P(4, 12.5f), P(6.8f, 18.5f), P(9.2f, 17.4f), P(6.4f, 11.5f), P(11.5f, 11.5f),
            };
            using var fill = new SolidBrush(Color.White);
            using var outline = new Pen(Color.Black, Math.Max(1f, 1.1f * _scale)) { LineJoin = LineJoin.Round };
            g.FillPolygon(fill, arrow);
            g.DrawPolygon(outline, arrow);
        }

        private static float Ease(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3 - 2 * x);
        }

        private static PointF Lerp(PointF a, PointF b, float k) => new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k);

        private int S(int value) => (int)Math.Round(value * _scale);

        private static bool AnimationsEnabled()
        {
            // Settings > Accessibility > Visual effects > Animation effects.
            return !SystemParametersInfo(SpiGetClientAreaAnimation, 0, out bool enabled, 0) || enabled;
        }

        private const uint SpiGetClientAreaAnimation = 0x1042;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint action, uint param, [MarshalAs(UnmanagedType.Bool)] out bool value, uint winIni);
    }
}
