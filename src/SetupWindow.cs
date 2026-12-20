// The install / update / uninstall window: one small window that follows the Windows theme
// (light or dark), with the app icon, three lines on what will happen, and two buttons.
// After the action the same window shows the result ("done" or the error).

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MicNap
{
    internal enum SetupMode
    {
        Install,
        Update,
        Uninstall,
    }

    internal sealed class SetupWindow : Form
    {
        // Layout in 96-dpi units, scaled by _scale.
        private const int Width96 = 460;
        private const int Pad = 32;
        private const int IconSize = 64;
        private const int TextLeft = Pad + IconSize + 20;
        private const int BulletsTop = 132;
        private const int BulletRow = 32;
        private const int ButtonHeight = 38;
        private const int BarHeight = 8;

        // Each step stays on screen at least this long, so its text can be read (the real work takes a moment).
        private const int MinStepMs = 400;

        private readonly SetupMode _mode;
        private readonly Theme _theme;
        private readonly float _scale;
        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly Label _message;
        private readonly Label[] _bullets;
        private readonly FlatButton _primary;
        private readonly FlatButton _secondary;
        private readonly Bitmap _appIcon;
        private readonly Label _status;
        private readonly Label _stepCount;
        private readonly System.Windows.Forms.Timer _animation;
        private Rectangle _barRect;
        private float _progressTarget;
        private float _progressShown;
        private bool _working;
        private HeaderKind _header = HeaderKind.AppIcon;
        private bool _finished;
        private TrayGuide? _guide;
        private string? _errorDetails;

        public SetupWindow(SetupMode mode)
        {
            _mode = mode;
            _theme = Theme.FromWindows();
            AutoScaleMode = AutoScaleMode.None;
            _scale = DeviceDpi / 96f;

            Text = mode == SetupMode.Uninstall ? "Uninstall MicNap" : "MicNap";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = _theme.Background;
            ForeColor = _theme.Text;
            Font = new Font("Segoe UI", 10f);
            DoubleBuffered = true;
            TryUseAppIcon();

            _appIcon = new Bitmap(S(IconSize), S(IconSize));
            using (Graphics g = Graphics.FromImage(_appIcon))
            {
                TrayIcons.Draw(g, S(IconSize), blocked: false);
            }

            _title = NewLabel(new Font("Segoe UI Semibold", 15f), _theme.Text);
            _subtitle = NewLabel(Font, _theme.SecondaryText);
            _message = NewLabel(Font, _theme.Text);
            _message.Visible = false;

            _bullets = new Label[3];
            for (int i = 0; i < _bullets.Length; i++)
            {
                _bullets[i] = NewLabel(Font, _theme.Text);
            }

            _status = NewLabel(Font, _theme.Text);
            _status.Visible = false;
            _stepCount = NewLabel(new Font("Segoe UI", 9f), _theme.SecondaryText);
            _stepCount.Visible = false;

            // Moves the bar smoothly towards the current step instead of jumping.
            _animation = new System.Windows.Forms.Timer { Interval = 15 };
            _animation.Tick += (_, _) => AnimateBar();

            _primary = new FlatButton(_theme) { TabIndex = 0 };
            _secondary = new FlatButton(_theme) { TabIndex = 1, Text = "Cancel" };
            _secondary.SetColors(_theme.SecondaryButton, _theme.Text, _theme.Border);
            _primary.Click += (_, _) => OnPrimary();
            _secondary.Click += (_, _) => OnSecondary();
            Controls.Add(_primary);
            Controls.Add(_secondary);
            AcceptButton = _primary;
            CancelButton = _secondary;

            FillConfirmTexts();
            LayoutContent();
        }

        private enum HeaderKind
        {
            AppIcon,
            Success,
            Error,
        }

        /// <summary>True once the action finished without errors.</summary>
        public bool Succeeded { get; private set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // Dark title bar when Windows uses dark mode (Windows 10 2004+ / Windows 11).
            _ = Dwm.Set(Handle, Dwm.UseImmersiveDarkMode, _theme.IsDark ? 1 : 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var iconRect = new Rectangle(S(Pad), S(Pad), S(IconSize), S(IconSize));
            switch (_header)
            {
                case HeaderKind.AppIcon:
                    g.DrawImage(_appIcon, iconRect);
                    break;
                case HeaderKind.Success:
                    DrawBadge(g, iconRect, _theme.Accent, _theme.OnAccent, success: true);
                    break;
                case HeaderKind.Error:
                    DrawBadge(g, iconRect, _theme.Danger, _theme.OnDanger, success: false);
                    break;
            }

            if (_status.Visible)
            {
                DrawProgressBar(g);
            }

            // Plain grey dots in front of the bullet lines, in every mode: a check mark would look like
            // something already done before the user has clicked anything.
            using var dot = new SolidBrush(_theme.SecondaryText);
            foreach (Label bullet in _bullets)
            {
                if (!bullet.Visible)
                {
                    continue;
                }

                float d = 6f * _scale;
                float x = S(TextLeft) - 19 * _scale;
                float y = bullet.Top + bullet.Height / 2f;
                g.FillEllipse(dot, x - d / 2, y - d / 2, d, d);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _appIcon.Dispose();
                _animation.Dispose();
            }

            base.Dispose(disposing);
        }

        // ---- Texts ---------------------------------------------------------------------------------

        private void FillConfirmTexts()
        {
            string hotkey = Settings.Hotkey;
            switch (_mode)
            {
                case SetupMode.Install:
                    SetTexts("Install MicNap", "Puts every microphone on this PC to sleep with one click.",
                        "One click or " + hotkey + " puts mics to sleep",
                        "Other apps can't wake them up",
                        "Starts with Windows, no admin, no internet");
                    _primary.Text = "Install";
                    _primary.SetColors(_theme.Accent, _theme.OnAccent, Color.Empty);
                    break;

                case SetupMode.Update:
                    SetTexts("Update MicNap", "MicNap is already installed. This replaces it with the new version.",
                        "Your settings stay as they are",
                        "MicNap closes and reopens by itself",
                        "It only takes a few seconds");
                    _primary.Text = "Update";
                    _primary.SetColors(_theme.Accent, _theme.OnAccent, Color.Empty);
                    break;

                case SetupMode.Uninstall:
                    SetTexts("Uninstall MicNap", "Removes MicNap from this PC.",
                        "Your mics will be woken up before MicNap leaves",
                        "Removes autostart and the Start menu icon",
                        "Deletes the program and its settings");
                    _primary.Text = "Uninstall";
                    _primary.SetColors(_theme.Danger, _theme.OnDanger, Color.Empty);
                    break;
            }
        }

        private void SetTexts(string title, string subtitle, string b1, string b2, string b3)
        {
            _title.Text = title;
            _subtitle.Text = subtitle;
            _bullets[0].Text = b1;
            _bullets[1].Text = b2;
            _bullets[2].Text = b3;
        }

        // ---- Actions -------------------------------------------------------------------------------

        private async void OnPrimary()
        {
            if (_finished)
            {
                Close();
                return;
            }

            bool uninstall = _mode == SetupMode.Uninstall;
            SetupStep[] steps = uninstall ? Installer.UninstallSteps() : Installer.InstallSteps();

            _working = true;
            _primary.Text = uninstall ? "Uninstalling…" : (_mode == SetupMode.Update ? "Updating…" : "Installing…");
            _primary.Enabled = false;
            _secondary.Enabled = false;
            UseWaitCursor = true;
            foreach (Label bullet in _bullets)
            {
                bullet.Visible = false;
            }

            _status.Visible = true;
            _stepCount.Visible = true;
            _progressTarget = 0;
            _progressShown = 0;
            LayoutContent();
            Invalidate(); // repaint everything: the bullets' dots are drawn on the window itself
            _animation.Start();

            try
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    _status.Text = steps[i].Label + "…";
                    _stepCount.Text = "Step " + (i + 1) + " of " + steps.Length;
                    _progressTarget = (i + 1) / (float)steps.Length;
                    LayoutContent();

                    Task minimum = Task.Delay(MinStepMs);
                    if (steps[i].Background)
                    {
                        await Task.Run(steps[i].Run);
                    }
                    else
                    {
                        steps[i].Run();
                    }

                    await minimum;
                }

                _status.Text = "Done";
                await Task.Delay(300); // let the bar reach the end before the result appears

                if (uninstall)
                {
                    ShowResult(HeaderKind.Success, "MicNap is uninstalled", "MicNap is gone. Sweet dreams!",
                        "Your microphones are awake, and MicNap won't start with Windows anymore.");
                }
                else
                {
                    bool update = _mode == SetupMode.Update;
                    string leftover = "The file you opened to " + (update ? "update" : "install")
                        + " isn't needed anymore: you can delete it.";

                    // Windows hides new tray icons behind the ^ arrow: teach how to bring MicNap out,
                    // unless (after an update) the user already did.
                    if (!update || !TrayGuide.IsIconOnTaskbar())
                    {
                        ShowResult(HeaderKind.Success,
                            update ? "MicNap is updated" : "MicNap is installed",
                            "One last step: keep the icon in sight.",
                            "Windows hides new icons behind the ^ arrow. Drag MicNap onto the taskbar "
                            + "to always see if your mic is awake or napping.\n\n" + leftover,
                            showGuide: true);
                    }
                    else
                    {
                        ShowResult(HeaderKind.Success, "MicNap is updated",
                            "All set! MicNap is waiting in your tray.", leftover);
                    }
                }

                Succeeded = true;
            }
#pragma warning disable CA1031 // Any failure, expected or not, must end on the error screen, never a crash half-way.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _errorDetails = ErrorLog.Describe(ex, _mode.ToString());
                ErrorLog.Write(_errorDetails);
                ShowResult(HeaderKind.Error, "Something went wrong",
                    uninstall ? "The uninstall didn't finish." : "The installation didn't finish.",
                    "Close this window and try again. If it keeps happening, report it on GitHub "
                    + "with the details (Copy details). They are also saved in:\n" + ErrorLog.FilePath);
            }
            finally
            {
                _working = false;
                _animation.Stop();
                UseWaitCursor = false;
            }
        }

        private void OnSecondary()
        {
            if (_errorDetails == null)
            {
                Close(); // "Cancel"
                return;
            }

            try
            {
                Clipboard.SetText(_errorDetails);
                _secondary.Text = "Copied";
            }
            catch (ExternalException)
            {
                _secondary.Text = "Try again"; // another program is using the clipboard
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Never stop half-way through installing or uninstalling (the X button, Alt+F4, another program).
            if (_working && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }

        private void AnimateBar()
        {
            float gap = _progressTarget - _progressShown;
            _progressShown = Math.Abs(gap) < 0.002f ? _progressTarget : _progressShown + gap * 0.12f;
            Invalidate(Rectangle.Inflate(_barRect, 2, 2));
        }

        private void DrawProgressBar(Graphics g)
        {
            Color track = _theme.IsDark ? Color.FromArgb(0x33, 0x3A, 0x44) : Color.FromArgb(0xE1, 0xE5, 0xEB);
            Color fill = _mode == SetupMode.Uninstall ? _theme.Danger : _theme.Accent;
            float radius = _barRect.Height / 2f;

            using (var brush = new SolidBrush(track))
            using (GraphicsPath path = Shapes.RoundedRect(_barRect, radius))
            {
                g.FillPath(brush, path);
            }

            float width = Math.Max(_barRect.Height, _barRect.Width * Math.Clamp(_progressShown, 0f, 1f));
            if (_progressShown > 0)
            {
                using var brush = new SolidBrush(fill);
                using GraphicsPath path = Shapes.RoundedRect(new RectangleF(_barRect.X, _barRect.Y, width, _barRect.Height), radius);
                g.FillPath(brush, path);
            }
        }

        private void ShowResult(HeaderKind header, string title, string subtitle, string message, bool showGuide = false)
        {
            _finished = true;
            if (showGuide)
            {
                _guide = new TrayGuide(_theme, _scale);
                Controls.Add(_guide);
            }

            _header = header;
            _title.Text = title;
            _subtitle.Text = subtitle;
            _message.Text = message;
            _message.Visible = true;
            _status.Visible = false;
            _stepCount.Visible = false;
            foreach (Label bullet in _bullets)
            {
                bullet.Visible = false;
            }

            _primary.Text = "Close";
            _primary.SetColors(_theme.SecondaryButton, _theme.Text, _theme.Border);
            _primary.Enabled = true;
            if (_errorDetails != null)
            {
                _secondary.Text = "Copy details";
                _secondary.Enabled = true;
            }
            else
            {
                _secondary.Visible = false;
            }

            CancelButton = _primary;
            LayoutContent();
            _primary.Focus();
            Invalidate();
        }

        // ---- Layout and drawing --------------------------------------------------------------------

        private void LayoutContent()
        {
            int textWidth = S(Width96 - TextLeft - Pad);
            Place(_title, S(TextLeft), S(Pad) - S(2), textWidth);
            Place(_subtitle, S(TextLeft), _title.Bottom + S(4), textWidth);

            int top = Math.Max(S(BulletsTop), _subtitle.Bottom + S(24));
            int bottom;
            if (_message.Visible && _guide != null)
            {
                // Result with the tray guide: picture and text use the full width, under the header.
                int fullWidth = S(Width96 - 2 * Pad);
                int guideTop = Math.Max(S(Pad + IconSize), _subtitle.Bottom) + S(20);
                _guide.SetBounds(S(Pad), guideTop, fullWidth, S(TrayGuide.SceneHeight96 + TrayGuide.CaptionHeight96));
                Place(_message, S(Pad), _guide.Bottom + S(14), fullWidth);
                bottom = _message.Bottom;
            }
            else if (_message.Visible)
            {
                Place(_message, S(TextLeft), top, textWidth);
                bottom = _message.Bottom;
            }
            else if (_status.Visible)
            {
                Place(_status, S(TextLeft), top, textWidth);
                _barRect = new Rectangle(S(TextLeft), _status.Bottom + S(10), textWidth, S(BarHeight));
                Place(_stepCount, S(TextLeft), _barRect.Bottom + S(8), textWidth);

                // Same height as the three bullet lines, so the window does not jump.
                bottom = Math.Max(_stepCount.Bottom, top + 3 * S(BulletRow) - S(8));
            }
            else
            {
                bottom = top;
                foreach (Label bullet in _bullets)
                {
                    Place(bullet, S(TextLeft), bottom, textWidth);
                    bottom = Math.Max(bottom + S(BulletRow), bullet.Bottom + S(8));
                }
            }

            int buttonsTop = bottom + S(24);
            int primaryWidth = Math.Max(S(124), TextRenderer.MeasureText(_primary.Text, _primary.Font).Width + S(40));
            _primary.SetBounds(S(Width96 - Pad) - primaryWidth, buttonsTop, primaryWidth, S(ButtonHeight));
            int secondaryWidth = Math.Max(S(110), TextRenderer.MeasureText(_secondary.Text, _secondary.Font).Width + S(32));
            _secondary.SetBounds(_primary.Left - S(12) - secondaryWidth, buttonsTop, secondaryWidth, S(ButtonHeight));

            ClientSize = new Size(S(Width96), buttonsTop + S(ButtonHeight) + S(28));
        }

        private static void Place(Label label, int x, int y, int width)
        {
            label.MaximumSize = new Size(width, 0);
            label.Location = new Point(x, y);
        }

        private Label NewLabel(Font font, Color color)
        {
            var label = new Label
            {
                AutoSize = true,
                Font = font,
                ForeColor = color,
                BackColor = _theme.Background,
                UseMnemonic = false,
            };
            Controls.Add(label);
            return label;
        }

        private void DrawBadge(Graphics g, Rectangle r, Color fill, Color mark, bool success)
        {
            using (var brush = new SolidBrush(fill))
            {
                g.FillEllipse(brush, r);
            }

            using var pen = new Pen(mark, 5f * _scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float s = r.Width;
            if (success)
            {
                g.DrawLines(pen, new[]
                {
                    new PointF(r.X + s * 0.28f, r.Y + s * 0.52f),
                    new PointF(r.X + s * 0.44f, r.Y + s * 0.67f),
                    new PointF(r.X + s * 0.73f, r.Y + s * 0.36f),
                });
            }
            else
            {
                g.DrawLine(pen, r.X + s * 0.5f, r.Y + s * 0.26f, r.X + s * 0.5f, r.Y + s * 0.56f);
                using var dot = new SolidBrush(mark);
                float d = 6f * _scale;
                g.FillEllipse(dot, r.X + s * 0.5f - d / 2, r.Y + s * 0.70f - d / 2, d, d);
            }
        }

        private void TryUseAppIcon()
        {
            try
            {
                if (Environment.ProcessPath != null)
                {
                    Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                ShowIcon = false;
            }
        }

        private int S(int value) => (int)Math.Round(value * _scale);
    }
}
