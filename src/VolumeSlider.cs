// The sound volume slider shown inside the tray menu: a speaker, a bar to drag and the value in %.
// Works with the mouse (click, drag, wheel), the keyboard (arrows, Page Up/Down, Home/End) and
// screen readers. The choice is reported once the user stops moving it, so the test tick plays once.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace MicNap
{
    internal sealed class VolumeSlider : Control
    {
        private const int Step = 5;

        private readonly Timer _settle = new() { Interval = 220 };
        private int _value = 50;
        private bool _dragging;
        private Color _background = Color.White;
        private Color _text = Color.Black;
        private Color _track = Color.LightGray;
        private Color _accent = Color.Green;

        public VolumeSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Font = new Font("Segoe UI", 9f);
            Text = "50%";
            AccessibleName = "Sound volume";
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
            _settle.Tick += (_, _) =>
            {
                _settle.Stop();
                Committed?.Invoke(this, _value);
            };
        }

        /// <summary>Raised with the new volume once the user stopped changing it (or released the mouse).</summary>
        public event EventHandler<int>? Committed;

        /// <summary>0 (no sound) to 100.</summary>
        [DefaultValue(50)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, 0, 100);
                if (clamped != _value)
                {
                    _value = clamped;
                    Text = _value.ToString(CultureInfo.InvariantCulture) + "%"; // read by screen readers
                    AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                    Invalidate();
                }
            }
        }

        public void SetColors(Color background, Color text, Color track, Color accent)
        {
            (_background, _text, _track, _accent) = (background, text, track, accent);
            Invalidate();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new SliderAccessibleObject(this);

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & ~Keys.Shift) is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
            || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int? next = e.KeyCode switch
            {
                Keys.Left => _value - Step,
                Keys.Right => _value + Step,
                Keys.PageDown => _value - 25,
                Keys.PageUp => _value + 25,
                Keys.Home => 0,
                Keys.End => 100,
                _ => null,
            };

            if (next is int value)
            {
                ChangeBy(value);
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                Capture = true;
                Value = ValueAt(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                Value = ValueAt(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                _settle.Stop();
                Committed?.Invoke(this, _value);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ChangeBy(_value + Math.Sign(e.Delta) * Step);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            float midY = Height / 2f;

            DrawSpeaker(g, TrackLeft - 22 * s, midY, s);

            // The bar: grey track, coloured up to the value, round knob.
            RectangleF track = new(TrackLeft, midY - 2 * s, TrackWidth, 4 * s);
            using (var brush = new SolidBrush(_track))
            using (GraphicsPath path = Shapes.RoundedRect(track, 2 * s))
            {
                g.FillPath(brush, path);
            }

            float knobX = TrackLeft + TrackWidth * _value / 100f;
            if (_value > 0)
            {
                using var brush = new SolidBrush(_accent);
                using GraphicsPath path = Shapes.RoundedRect(new RectangleF(track.X, track.Y, knobX - track.X, track.Height), 2 * s);
                g.FillPath(brush, path);
            }

            float knob = (Focused ? 16 : 14) * s;
            using (var brush = new SolidBrush(_accent))
            using (var ring = new Pen(_background, 2 * s))
            {
                g.FillEllipse(brush, knobX - knob / 2, midY - knob / 2, knob, knob);
                g.DrawEllipse(ring, knobX - knob / 2, midY - knob / 2, knob, knob);
            }

            string label = _value == 0 ? "Off" : _value.ToString(CultureInfo.InvariantCulture) + "%";
            var textRect = new Rectangle((int)(TrackLeft + TrackWidth + 10 * s), 0, (int)(40 * s), Height);
            TextRenderer.DrawText(g, label, Font, textRect, _text, _background,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _settle.Dispose();
            }

            base.Dispose(disposing);
        }

        private float TrackLeft => 40 * DeviceDpi / 96f;

        private float TrackWidth => Math.Max(10, Width - TrackLeft - 54 * DeviceDpi / 96f);

        private int ValueAt(int x) => (int)Math.Round((x - TrackLeft) / TrackWidth * 100);

        private void ChangeBy(int value)
        {
            int before = _value;
            Value = value;
            if (_value != before)
            {
                // Wait until the user stops pressing or scrolling, then report once.
                _settle.Stop();
                _settle.Start();
            }
        }

        private void DrawSpeaker(Graphics g, float x, float y, float s)
        {
            using var brush = new SolidBrush(_text);
            using var pen = new Pen(_text, 1.5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillPolygon(brush, new[]
            {
                new PointF(x - 6 * s, y - 2.5f * s), new PointF(x - 2.5f * s, y - 2.5f * s), new PointF(x + 1.5f * s, y - 6.5f * s),
                new PointF(x + 1.5f * s, y + 6.5f * s), new PointF(x - 2.5f * s, y + 2.5f * s), new PointF(x - 6 * s, y + 2.5f * s),
            });

            if (_value == 0)
            {
                // Muted: a small cross instead of the sound waves.
                g.DrawLine(pen, x + 4.5f * s, y - 3 * s, x + 10 * s, y + 3 * s);
                g.DrawLine(pen, x + 10 * s, y - 3 * s, x + 4.5f * s, y + 3 * s);
                return;
            }

            g.DrawArc(pen, x - 1 * s, y - 4 * s, 7 * s, 8 * s, -55, 110);
            if (_value > 50)
            {
                g.DrawArc(pen, x - 1 * s, y - 7 * s, 11 * s, 14 * s, -55, 110);
            }
        }

        private sealed class SliderAccessibleObject : ControlAccessibleObject
        {
            private readonly VolumeSlider _owner;

            public SliderAccessibleObject(VolumeSlider owner)
                : base(owner) => _owner = owner;

            public override string? Value
            {
                get => _owner.Value + "%";
                set
                {
                    if (int.TryParse(value?.TrimEnd('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    {
                        _owner.ChangeBy(v);
                    }
                }
            }
        }
    }
}
