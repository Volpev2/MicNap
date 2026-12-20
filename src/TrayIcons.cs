// Draws the icons at run time (sharp at any screen scale):
// green microphone = mic awake; red microphone = mic napping (muted).
// In the tray the microphone stands alone, like Windows' own icons, in colours that read well on the
// taskbar's theme. The app icon (setup window) puts it on a dark tile, as a logo.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MicNap
{
    internal static class TrayIcons
    {
        public static readonly Color Background = Color.FromArgb(0x1E, 0x22, 0x28);
        public static readonly Color Green = Color.FromArgb(0x34, 0xD3, 0x6B);
        public static readonly Color Red = Color.FromArgb(0xFF, 0x6B, 0x6B);

        // Deeper colours for a light taskbar (at least 3:1 contrast on its light grey).
        private static readonly Color GreenOnLight = Color.FromArgb(0x14, 0x80, 0x4A);
        private static readonly Color RedOnLight = Color.FromArgb(0xC4, 0x2B, 0x1C);

        /// <summary>The tray icon: the microphone alone, coloured for a light or dark taskbar.</summary>
        public static Icon Create(bool blocked, int size, bool lightTaskbar)
        {
            using var bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                DrawGlyph(g, size, blocked, lightTaskbar);
            }

            IntPtr handle = bitmap.GetHicon();
            try
            {
                // Clone so the Icon owns its own copy and the raw handle can be freed now.
                using var temporary = Icon.FromHandle(handle);
                return (Icon)temporary.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }

        /// <summary>The app icon look: the microphone on a dark rounded tile.</summary>
        public static void Draw(Graphics g, int size, bool blocked)
        {
            Prepare(g);
            float s = size;
            using (GraphicsPath tile = RoundedRect(0, 0, s, s, s * 0.22f))
            using (var fill = new SolidBrush(Background))
            {
                g.FillPath(fill, tile);
            }

            DrawMicrophone(g, s, blocked ? Red : Green, scale: 1f, offsetX: 0, offsetY: 0);
        }

        /// <summary>The tray look: the microphone alone on a transparent background.</summary>
        public static void DrawGlyph(Graphics g, int size, bool blocked, bool lightTaskbar)
        {
            Prepare(g);
            float s = size;

            // Without a tile the microphone fills the icon, so it looks as big as Windows' own tray icons.
            Color color = blocked ? (lightTaskbar ? RedOnLight : Red) : (lightTaskbar ? GreenOnLight : Green);
            DrawMicrophone(g, s, color, scale: 1.38f, offsetX: 0, offsetY: s * 0.04f);
        }

        private static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
        }

        private static void DrawMicrophone(Graphics g, float s, Color color, float scale, float offsetX, float offsetY)
        {
            float k = scale;
            float stroke = Math.Max(1.5f, s * 0.085f * k);
            using var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var brush = new SolidBrush(color);

            float centerX = s * 0.5f + offsetX;
            float top = s * 0.14f * k + offsetY + s * (1 - k) * 0.5f;

            // Capsule
            float capW = s * 0.26f * k;
            float capH = s * 0.40f * k;
            using (GraphicsPath capsule = RoundedRect(centerX - capW / 2, top, capW, capH, capW / 2))
            {
                g.FillPath(brush, capsule);
            }

            // Holder (U shape), stem and base
            float holderW = s * 0.42f * k;
            float holderH = s * 0.40f * k;
            float holderY = top + s * 0.12f * k;
            float baseY = holderY + holderH + s * 0.14f * k;
            g.DrawArc(pen, centerX - holderW / 2, holderY, holderW, holderH, 0, 180);
            g.DrawLine(pen, centerX, holderY + holderH, centerX, baseY);
            g.DrawLine(pen, centerX - s * 0.13f * k, baseY, centerX + s * 0.13f * k, baseY);
        }

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            float d = Math.Min(r * 2, Math.Min(w, h));
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr handle);
    }
}
