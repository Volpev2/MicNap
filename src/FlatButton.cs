// The setup window's buttons.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MicNap
{
    /// <summary>A real Button (keyboard, Enter/Esc, screen readers) drawn flat with rounded corners.</summary>
    internal sealed class FlatButton : Button
    {
        private readonly Theme _theme;
        private Color _fill;
        private Color _text;
        private Color _border;
        private bool _hover;
        private bool _pressed;

        public FlatButton(Theme theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Font = new Font("Segoe UI Semibold", 10f);
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }

        public void SetColors(Color fill, Color text, Color border)
        {
            _fill = fill;
            _text = text;
            _border = border;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.Clear(_theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = DeviceDpi / 96f;
            float radius = 6f * scale;
            var rect = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);

            Color fill = _fill;
            if (!Enabled)
            {
                fill = Blend(_fill, _theme.Background, 0.45f);
            }
            else if (_pressed)
            {
                fill = Blend(_fill, Color.Black, 0.18f);
            }
            else if (_hover)
            {
                fill = Blend(_fill, _theme.IsDark ? Color.White : Color.Black, 0.10f);
            }

            using (GraphicsPath path = Shapes.RoundedRect(rect, radius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (_border != Color.Empty)
                {
                    using var borderPen = new Pen(_border, 1f);
                    g.DrawPath(borderPen, path);
                }
            }

            // Keyboard focus ring (only when the keyboard is in use, like Windows does).
            if (Focused && ShowFocusCues)
            {
                using var ring = new Pen(_theme.Text, 2f);
                var inner = RectangleF.Inflate(rect, -3 * scale, -3 * scale);
                using GraphicsPath ringPath = Shapes.RoundedRect(inner, Math.Max(1, radius - 2 * scale));
                g.DrawPath(ring, ringPath);
            }

            Color text = Enabled ? _text : Blend(_text, fill, 0.35f);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * amount),
            (int)(a.G + (b.G - a.G) * amount),
            (int)(a.B + (b.B - a.B) * amount));
    }
}
