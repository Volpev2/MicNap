// Shared drawing helpers: rounded shapes and the Windows 11 window look.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MicNap
{
    internal static class Shapes
    {
        /// <summary>A rectangle with rounded corners. The caller disposes the path.</summary>
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>Window attributes of the Desktop Window Manager (Windows 10 2004+ / Windows 11).</summary>
    internal static class Dwm
    {
        public const int UseImmersiveDarkMode = 20;
        public const int WindowCornerPreference = 33;
        public const int BorderColor = 34;
        public const int CornerRound = 2;

        /// <summary>Sets one attribute; false if this Windows version doesn't know it.</summary>
        public static bool Set(IntPtr window, int attribute, int value) =>
            DwmSetWindowAttribute(window, attribute, ref value, sizeof(int)) == 0;

        public static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
