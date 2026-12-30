using System;
using System.Runtime.InteropServices;
using System.Text;

// Aanroepen van Windows zelf
static class N
{
    // Windows 11 begint bij build 22000; in het register heet het soms nog "Windows 10"
    public static readonly bool Win11 =
        int.Parse((Microsoft.Win32.Registry.GetValue(
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
            "CurrentBuild",
            "0") ?? "0").ToString()) >= 22000;

    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate void WinEventProc(IntPtr haak, uint soort, IntPtr h, int obj, int kind, uint thread, uint tijd);

    [StructLayout(LayoutKind.Sequential)] public struct RECT
    {
        public int L, T, R, B;
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
    }

    [StructLayout(LayoutKind.Sequential)] public struct POINT
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS
    {
        public IntPtr hwnd, na;
        public int x, y, cx, cy;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)] public struct DWM_BLURBEHIND
    {
        public uint dwFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool aan;
        public IntPtr rgn;
        [MarshalAs(UnmanagedType.Bool)] public bool max;
    }

    [StructLayout(LayoutKind.Sequential)] public struct COPYDATA
    {
        public IntPtr soort;
        public int lengte;
        public IntPtr data;
    }

    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO
    {
        public int cb;
        public RECT vlak, werk;
        public uint flags;
    }

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string klasse, string titel);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr ouder, IntPtr na, string klasse, string titel);

    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr na, int x, int y, int w, int hh, uint f);

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int toets);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int c);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);

    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint f);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint van,
        uint tot,
        IntPtr mod,
        WinEventProc p,
        uint pid,
        uint thread,
        uint f);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr h,
        uint m,
        IntPtr w,
        ref COPYDATA l,
        uint f,
        uint ms,
        out IntPtr uit);

    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);

    [StructLayout(LayoutKind.Sequential)] public struct INVOER
    {
        public uint cb, tijd;
    }

    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref INVOER i);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateDIBSection(
        IntPtr dc,
        ref BITMAPINFOHEADER b,
        uint gebruik,
        out IntPtr bits,
        IntPtr sectie,
        uint plek);

    [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int n, IntPtr uit);
    [DllImport("dwmapi.dll")] public static extern int DwmEnableBlurBehindWindow(IntPtr h, ref DWM_BLURBEHIND b);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int w, int n);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int n);
    [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
    [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool diep, bool dwing, bool geenWek);

    public static readonly IntPtr BOVENOP = new IntPtr(-1),
        ONDER = new IntPtr(1);

    public const uint SWP_NOSIZE = 1,
        SWP_NOMOVE = 2,
        SWP_NOZORDER = 4,
        SWP_NOACTIVATE = 16,
        SWP_SHOWWINDOW = 64,
        SWP_NOOWNERZORDER = 0x200;

    public static string Klasse(IntPtr h)
    {
        var s = new StringBuilder(128);
        GetClassName(h, s, 128);
        return s.ToString();
    }

    public static uint Pid(IntPtr h)
    {
        uint p;
        GetWindowThreadProcessId(h, out p);
        return p;
    }

    public static bool Verhuld(IntPtr h)
    {
        int v;
        return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0;
    }

    public static long Stijl(IntPtr h) { return GetWindowLongPtr(h, -16).ToInt64(); }
    public static long ExStijl(IntPtr h) { return GetWindowLongPtr(h, -20).ToInt64(); }
}
