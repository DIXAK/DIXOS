using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

// Een nette melding voor degene die installeert, in gewone taal
class Melding : Exception
{
    public Melding(string t) : base(t) { }
}

// Wat voor pc is dit, en kan DIXOS erop draaien?
static class Pc
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string naam, int n, byte[] d);

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(long p, uint f);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int soort, out uint x, out uint y);

    static object Waarde(string pad, string naam)
    {
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(pad)) return k == null ? null : k.GetValue(naam);
        }
        catch
        {
            return null;
        }
    }

    public static int Bouw
    {
        get
        {
            int n;
            return int.TryParse(
                Waarde(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber") as string,
                out n)
                ? n
                : 0;
        }
    }

    public static bool Windows11 { get { return Bouw >= 22000; } }

    public static string Ontbreekt()
    {
#if PROEF
        string nep = Environment.GetEnvironmentVariable("DIXOS_MIS");
        if (nep != null) return nep;
#endif
        if (!Environment.Is64BitOperatingSystem)
            return Taal.T("Deze pc heeft een 32-bits Windows. DIXOS werkt alleen op "
                + "Windows 10 en 11 met 64 bits, en dat hebben bijna alle "
                + "pc's van na 2010.", "This PC has a 32-bit Windows. DIXOS only works on 64-bit Windows 10 and 11, which almost every PC made after 2010 has.");
        if (Bouw < 17763)
            return Taal.T("Deze Windows is te oud voor DIXOS. Werk Windows eerst bij: "
                + "Instellingen, Bijwerken en beveiliging, Windows Update.", "This Windows is too old for DIXOS. Update Windows first: Settings, Update & Security, Windows Update.");
        object r = Waarde(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release");
        if (!(r is int) || (int)r < 528040)
            return Taal.T("Er ontbreekt een onderdeel van Windows (.NET Framework "
                + "4.8). Dat komt mee met de gewone updates: Instellingen, "
                + "Bijwerken en beveiliging, Windows Update.", "A part of Windows is missing (.NET Framework 4.8). It comes with the normal updates: Settings, Update & Security, Windows Update.");
        return null;
    }

    public static bool Beheerder
    {
        get
        {
            try
            {
                using (var i = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool WallpaperEngine
    {
        get
        {
            return Process.GetProcessesByName("wallpaper32").Length
                + Process.GetProcessesByName("wallpaper64").Length > 0;
        }
    }

    // Het Mac-balkje (Seelen UI), uit de Store of los geinstalleerd
    public const string SEELEN = "Seelen.SeelenUI_p6yyn03m1894e";

    public static bool Seelen
    {
        get
        {
            try
            {
                using (var k =
                    Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repositor"
                        + @"y\Packages"))
                    if (k != null
                        && k.GetSubKeyNames().Any(n =>
                            n.StartsWith("Seelen.SeelenUI_", StringComparison.OrdinalIgnoreCase)))
                        return true;
            }
            catch { }
            return Process.GetProcessesByName("seelen-ui").Length > 0
                || File.Exists(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    @"Seelen\Seelen UI\seelen-ui.exe"));
        }
    }

    // Het hoofdscherm in echte beeldpunten, en hoeveel Windows alles vergroot
    public static void Scherm(out int w, out int h, out double schaal)
    {
        w = 1920;
        h = 1080;
        schaal = 1;
        var d = new byte[220];
        BitConverter.GetBytes((ushort)220).CopyTo(d, 68);
        if (EnumDisplaySettings(null, -1, d))
        {
            w = BitConverter.ToInt32(d, 172);
            h = BitConverter.ToInt32(d, 176);
        }
        try
        {
            uint x, y;
            if (GetDpiForMonitor(MonitorFromPoint(0, 1), 0, out x, out y) == 0) schaal = x / 96.0;
        }
        catch { }
        if (w < 640 || h < 480)
        {
            w = 1920;
            h = 1080;
        }
    }

    // Onderdeel van Microsoft waarmee het scherm getekend wordt. Windows 11 en een bijgewerkte Windows 10 hebben het
    // al.
    public static bool WebView
    {
        get
        {
#if PROEF
            if (Environment.GetEnvironmentVariable("DIXOS_GEENWEBVIEW") != null) return false;
#endif
            foreach (var w in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (var v in new[] { RegistryView.Registry32, RegistryView.Registry64 })
                    try
                    {
                        using (var b = RegistryKey.OpenBaseKey(w, v))
                        using (var k =
                            b.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"))
                        {
                            string p = k == null ? null : k.GetValue("pv") as string;
                            if (!string.IsNullOrEmpty(p) && p != "0.0.0.0") return true;
                        }
                    }
                    catch { }
            return false;
        }
    }
}

// Het gewone Windows-venster om een map te kiezen
static class Kiezer
{
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class DialoogC
    {
    }

    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDialoog
    {
        [PreserveSig] int Show(IntPtr h);
        void a1();
        void a2();
        void a3();
        void a4();
        void a5();
        void SetOptions(uint o);
        void GetOptions(out uint o);
        void a8();
        void a9();
        void a10();
        void a11();
        void a12();
        void a13();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string t);
        void a15();
        void a16();
        void GetResult(out IItem i);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem
    {
        void b1();
        void b2();
        void GetDisplayName(uint s, [MarshalAs(UnmanagedType.LPWStr)] out string n);
    }

    public static string Map(IntPtr eigenaar)
    {
        var d = (IDialoog)new DialoogC();
        uint o;
        d.GetOptions(out o);
        d.SetOptions(o | 0x20 | 0x40);
        d.SetTitle(Taal.T("Waar moet DIXOS komen?", "Where should DIXOS go?"));
        if (d.Show(eigenaar) != 0) return null;
        IItem i;
        d.GetResult(out i);
        string n;
        i.GetDisplayName(0x80058000, out n);
        return n;
    }
}
