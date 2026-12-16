using System;
using System.Runtime.InteropServices;

namespace PowerEyes
{
    internal static class Native
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        public static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint physAddrLen);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll")]
        public static extern bool AllocConsole();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        public const int EM_SETCUEBANNER = 0x1501;
        public const int WM_SETREDRAW = 0x000B;
        public const int ATTACH_PARENT_PROCESS = -1;

        public static void SetCueBanner(IntPtr handle, string text)
        {
            if (handle == IntPtr.Zero) return;
            SendMessage(handle, EM_SETCUEBANNER, new IntPtr(1), text);
        }

        public static void UseDarkTitleBar(IntPtr hwnd, bool dark)
        {
            try
            {
                int enabled = dark ? 1 : 0;
                // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 2004+), 19 = older Windows 10 builds.
                if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
                // Ask DWM to repaint the non-client frame immediately after the attribute change.
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
            }
            catch
            {
                // Visual nicety only.
            }
        }
    }
}
