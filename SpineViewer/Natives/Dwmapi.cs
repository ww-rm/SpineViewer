using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace SpineViewer.Natives
{
    /// <summary>
    /// dwmapi.dll 包装类
    /// </summary>
    public static class Dwmapi
    {
        private const uint DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const uint DWMWA_CAPTION_COLOR = 35;
        private const uint DWMWA_TEXT_COLOR = 36;
        private const uint DWMWA_COLOR_DEFAULT = 0xFFFFFFFF;

        private const uint DWM_BB_ENABLE = 0x01;
        private const uint DWM_BB_BLURREGION = 0x02;

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_BLURBEHIND
        {
            public uint dwFlags;
            public int fEnable;
            public nint hRgnBlur;
            public int fTransitionOnMaximized;
        }

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmEnableBlurBehindWindow(nint hwnd, ref DWM_BLURBEHIND blurBehind);

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmSetWindowAttribute(nint hwnd, uint dwAttribute, ref int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmSetWindowAttribute(nint hwnd, uint dwAttribute, ref uint pvAttribute, int cbAttribute);

        public static bool SetWindowCaptionColor(nint hwnd, byte r, byte g, byte b)
        {
            int c = r | g << 8 | b << 16;
            return 0 == DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref c, sizeof(uint));
        }

        public static bool SetWindowTextColor(nint hwnd, byte r, byte g, byte b)
        {
            int c = r | g << 8 | b << 16;
            return 0 == DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref c, sizeof(uint));
        }

        public static bool SetWindowDarkMode(nint hwnd, bool darkMode)
        {
            int b = darkMode ? 1 : 0;
            uint c = DWMWA_COLOR_DEFAULT;
            DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref c, sizeof(uint));
            DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref c, sizeof(uint));
            return 0 == DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref b, sizeof(int));
        }

        public static bool EnableBlurBehindWindow(nint hwnd)
        {
            // 与 GLFW 使用相同的空 Region
            nint region = Gdi32.CreateRectRgn(0, 0, -1, -1);

            if (region == nint.Zero)
                return false;

            try
            {
                var blur = new DWM_BLURBEHIND
                {
                    dwFlags = DWM_BB_ENABLE | DWM_BB_BLURREGION,
                    fEnable = 1,
                    hRgnBlur = region,
                    fTransitionOnMaximized = 0
                };
                return 0 == DwmEnableBlurBehindWindow(hwnd, ref blur);
            }
            catch 
            { 
                return false; 
            }
            finally
            {
                Gdi32.DeleteObject(region);
            }
        }
    }
}
