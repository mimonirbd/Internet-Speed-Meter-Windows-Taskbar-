using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InternetSpeedMeter
{
    public static class TaskbarHelper
    {
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOPMOST = 0x00000008;

        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const int ULW_ALPHA = 0x02;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int Width;
            public int Height;
            public SIZE(int w, int h) { Width = w; Height = h; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        public static void ApplyPerPixelAlphaBitmap(IntPtr hwnd, Bitmap bitmap, Point location)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(memDc, hBitmap);

                SIZE size = new SIZE(bitmap.Width, bitmap.Height);
                POINT pointSource = new POINT(0, 0);
                POINT topPos = new POINT(location.X, location.Y);
                BLENDFUNCTION blend = new BLENDFUNCTION
                {
                    BlendOp = AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = AC_SRC_ALPHA
                };

                UpdateLayeredWindow(hwnd, screenDc, ref topPos, ref size, memDc, ref pointSource, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    SelectObject(memDc, oldBitmap);
                    DeleteObject(hBitmap);
                }
                DeleteDC(memDc);
            }
        }

        public static void EnsureTopMost(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static Point CalculatePresetPosition(PositionPreset preset, Size widgetSize)
        {
            Screen primary = Screen.PrimaryScreen;
            Rectangle screenBounds = primary.Bounds;
            Rectangle workArea = primary.WorkingArea;

            IntPtr taskbarHwnd = FindWindow("Shell_TrayWnd", null);
            RECT taskbarRect = new RECT();
            bool hasTaskbar = taskbarHwnd != IntPtr.Zero && GetWindowRect(taskbarHwnd, out taskbarRect) && taskbarRect.Width > 0 && taskbarRect.Height > 0;

            if (preset == PositionPreset.TaskbarRight)
            {
                if (hasTaskbar)
                {
                    IntPtr trayHwnd = FindWindowEx(taskbarHwnd, IntPtr.Zero, "TrayNotifyWnd", null);
                    RECT trayRect;
                    int x;
                    if (trayHwnd != IntPtr.Zero && GetWindowRect(trayHwnd, out trayRect) && trayRect.Left > taskbarRect.Left)
                    {
                        x = trayRect.Left - widgetSize.Width - 10;
                    }
                    else
                    {
                        x = taskbarRect.Right - widgetSize.Width - 160;
                    }
                    int y = taskbarRect.Top + Math.Max(0, (taskbarRect.Height - widgetSize.Height) / 2);
                    return ClampToVirtualScreen(new Point(x, y), widgetSize);
                }
                return ClampToVirtualScreen(new Point(workArea.Right - widgetSize.Width - 12, workArea.Bottom - widgetSize.Height - 12), widgetSize);
            }

            if (preset == PositionPreset.TaskbarLeft)
            {
                if (hasTaskbar)
                {
                    int x = taskbarRect.Left + 12;
                    int y = taskbarRect.Top + Math.Max(0, (taskbarRect.Height - widgetSize.Height) / 2);
                    return ClampToVirtualScreen(new Point(x, y), widgetSize);
                }
                return ClampToVirtualScreen(new Point(workArea.Left + 12, workArea.Bottom - widgetSize.Height - 12), widgetSize);
            }

            if (preset == PositionPreset.TopRight)
            {
                return ClampToVirtualScreen(new Point(workArea.Right - widgetSize.Width - 12, workArea.Top + 12), widgetSize);
            }
            if (preset == PositionPreset.TopLeft)
            {
                return ClampToVirtualScreen(new Point(workArea.Left + 12, workArea.Top + 12), widgetSize);
            }
            if (preset == PositionPreset.BottomLeft)
            {
                return ClampToVirtualScreen(new Point(workArea.Left + 12, workArea.Bottom - widgetSize.Height - 12), widgetSize);
            }
            if (preset == PositionPreset.BottomRight)
            {
                return ClampToVirtualScreen(new Point(workArea.Right - widgetSize.Width - 12, workArea.Bottom - widgetSize.Height - 12), widgetSize);
            }

            return ClampToVirtualScreen(new Point(screenBounds.Right - widgetSize.Width - 200, screenBounds.Bottom - widgetSize.Height - 8), widgetSize);
        }

        public static Point ClampToVirtualScreen(Point pt, Size widgetSize)
        {
            Rectangle v = SystemInformation.VirtualScreen;
            int minX = v.Left;
            int minY = v.Top;
            int maxX = Math.Max(minX, v.Right - widgetSize.Width);
            int maxY = Math.Max(minY, v.Bottom - widgetSize.Height);

            int x = pt.X < minX ? minX : (pt.X > maxX ? maxX : pt.X);
            int y = pt.Y < minY ? minY : (pt.Y > maxY ? maxY : pt.Y);
            return new Point(x, y);
        }

        public static bool IsFullscreenAppActive(IntPtr ownHwnd)
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == ownHwnd)
                    return false;

                System.Text.StringBuilder cls = new System.Text.StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string className = cls.ToString();

                // Desktop or taskbar are not fullscreen apps
                if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd")
                    return false;

                RECT fgRect;
                if (!GetWindowRect(fg, out fgRect))
                    return false;

                Rectangle fgBounds = new Rectangle(fgRect.Left, fgRect.Top, fgRect.Width, fgRect.Height);
                Screen screen = Screen.FromRectangle(fgBounds);
                Rectangle mon = screen.Bounds;

                return fgRect.Left <= mon.Left &&
                       fgRect.Top <= mon.Top &&
                       fgRect.Right >= mon.Right &&
                       fgRect.Bottom >= mon.Bottom;
            }
            catch
            {
                return false;
            }
        }
    }
}
