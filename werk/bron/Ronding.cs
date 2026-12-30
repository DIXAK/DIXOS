using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Ronde vensters, zoals op een Mac. Windows 10 kan dat zelf niet, dus dit knipt van elk gewoon venster de hoeken rond
// en legt er een dun glasrandje en een zachte schaduw achter. De titelbalk van Windows maakt plaats voor een glazen
// balk met de drie bolletjes (zie Balk.cs).
// Er gaat niets een ander programma in: alles gebeurt van buitenaf. Schermvullende vensters en games blijven zoals ze
// zijn. Uitzetten zet alles meteen terug.
class Ronding
{
    [StructLayout(LayoutKind.Sequential)] struct Punt
    {
        public int x, y;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Meng
    {
        public byte op, vlag, alfa, soort;
    }

    [DllImport("user32.dll")]
    static extern int SetWindowRgn(IntPtr h, IntPtr g, [MarshalAs(UnmanagedType.Bool)] bool teken);

    [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out N.RECT r);
    [DllImport("gdi32.dll")] static extern IntPtr ExtCreateRegion(IntPtr x, int n, int[] data);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    static extern int DwmVlak(IntPtr h, int a, out N.RECT r, int n);

    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Punt p);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr w);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int soort, out int x, out int y);

    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(
        IntPtr h,
        IntPtr naar,
        ref Punt plek,
        ref Punt maat,
        IntPtr van,
        ref Punt bron,
        int kleur,
        ref Meng m,
        int vlag);

    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int n);

    [DllImport("user32.dll")]
    static extern IntPtr DeferWindowPos(IntPtr d, IntPtr h, IntPtr na, int x, int y, int w, int hh, uint f);

    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr d);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint r, bool e, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);

    const string MERK = "DIXOS_rond";
    // hoek in Apple-stijl: iets voller dan een kwart cirkel
    const double STRAAL = 16, WAZIG = 11, ZAK = 7, MACHT = 2.35;
    const uint BLIJF = 0x10 | 0x200 | 0x400;
    static readonly IntPtr PERSCHERM = new IntPtr(-4);

    static readonly HashSet<string> NIET = new HashSet<string>
    {
        "WorkerW",
        "Progman",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow",
        "MultitaskingViewFrame",
        "XamlExplorerHostIslandWindow",
        "TaskSwitcherWnd",
        "ForegroundStaging",
        "NotifyIconOverflowWindow",
        "tooltips_class32",
        "#32768"
    };

    static readonly HashSet<string> NIETVAN = new HashSet<string>
    {
        "seelen-ui",
        "rainmeter",
        "textinputhost",
        "wallpaper32",
        "wallpaper64",
        "steam",
        "steamwebhelper",
        "moonlight",
        "nvidia overlay",
        "nvidia share",
        "lockapp",
        "screenclippinghost"
    };

    static readonly string[] SPELMAP =
    {
        @"\steamapps\common\",
        @"\epic games\",
        @"\riot games\",
        @"\rockstar games\grand",
        @"\rockstar games\red",
        @"\xboxgames\",
        @"\gog galaxy\games\",
        @"\gog games\",
        @"\ubisoft game launcher\games\",
        @"\world of warcraft\",
        @"\call of duty",
        @"\overwatch",
        @"\diablo"
    };

    // Soort 0: tekent zijn eigen bovenkant (Discord, Brave). Soort 1: gewone titelbalk van Windows. Soort 2: titelbalk
    // als onderdeel van het venster zelf (Verkenner). Soort 3: nieuwer type programma (iCloud), daar komt onze balk
    // erbovenop. Soort 4: datzelfde type, maar met een eigen bovenkant (Files)
    public class Doel
    {
        public IntPtr h;
        public Rand[] rand;
        public Balk balk;
        public Greep greep;
        public N.RECT vlak, marge;
        public int w, hh, ss, kap, soort, margeS;
        public bool actief, getekend, groot;
        public ulong sinds;
        public double zicht;
        public N.RECT doos;
        public int nazien;
        public bool nog, rek;
        public bool sleept; // wordt nu verplaatst of groter getrokken
    }

    public class Rand : NativeWindow
    {
        public Rand()
        {
            CreateHandle(new CreateParams
            {
                ClassName = null,
                Caption = "",
                Style = unchecked((int)0x80000000),
                ExStyle = 0x80000 | 0x20 | 0x80 | 0x8000000
            });
        }
    }

    readonly Dictionary<IntPtr, Doel> doelen = new Dictionary<IntPtr, Doel>();
    readonly Dictionary<IntPtr, bool> mag = new Dictionary<IntPtr, bool>();
    readonly Dictionary<uint, bool> proces = new Dictionary<uint, bool>();
    readonly List<IntPtr> haken = new List<IntPtr>();
    Thread draad;
    ApplicationContext lus;
    SynchronizationContext eigen;
    N.WinEventProc haak;
    System.Windows.Forms.Timer tel, vloei;
    IntPtr voor;
    static readonly uint zelf = (uint)Process.GetCurrentProcess().Id;
    public static Func<IntPtr, bool> Alleen; // voor proeven: raak alleen deze vensters aan
    public bool Loopt { get { return draad != null; } }

    public void Zet(bool aan)
    {
        if (aan && draad == null)
        {
            var klaar = new ManualResetEvent(false);
            draad = new Thread(() => Werk(klaar)) { IsBackground = true, Name = "ronding" };
            draad.SetApartmentState(ApartmentState.STA);
            draad.Start();
            klaar.WaitOne(3000);
            Log.Schrijf("Ronde vensters aan");
        }
        else if (!aan && draad != null)
        {
            var d = draad;
            draad = null;
            if (eigen != null)
                eigen.Post(_ =>
                {
                    Weg();
                    lus.ExitThread();
                }, null);
            d.Join(3000);
            Log.Schrijf("Ronde vensters uit");
        }
    }

    void Werk(ManualResetEvent klaar)
    {
        try
        {
            SetThreadDpiAwarenessContext(PERSCHERM);
            eigen = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(eigen);
            lus = new ApplicationContext();
            haak = Gebeurt;
            voor = N.GetForegroundWindow();
            N.EnumWindows((h, l) =>
            {
                if (GetProp(h, MERK) != IntPtr.Zero && (Alleen == null || Alleen(h))) Herstel(h);
                return true;
            }, IntPtr.Zero); // resten van een vorige keer
            foreach (var p in new[]
            {
                new[] { 3u, 3u },
                new[] { 0x0Au, 0x0Bu },
                new[] { 0x16u, 0x17u },
                new[] { 0x8001u, 0x8003u },
                new[] { 0x800Bu, 0x800Cu },
                new[] { 0x8017u, 0x8018u }
            })
                haken.Add(N.SetWinEventHook(p[0], p[1], IntPtr.Zero, haak, 0, 0, 2));
            tel = new System.Windows.Forms.Timer { Interval = 700 };
            tel.Tick += (s, e) => Veilig(Alles);
            vloei = new System.Windows.Forms.Timer { Interval = 15 };
            vloei.Tick += (s, e) => Veilig(Vloei);
            klaar.Set();
            Veilig(Alles);
            tel.Start();
        }
        catch (Exception e)
        {
            Log.Schrijf("Ronde vensters: " + e.Message);
        }
        klaar.Set();
        Application.Run(lus);
    }

    static void Veilig(Action f)
    {
        try
        {
            f();
        }
        catch (Exception e)
        {
            Log.Schrijf("Ronde vensters: " + e.Message);
        }
    }

    void Weg()
    {
        foreach (var k in haken) UnhookWinEvent(k);
        haken.Clear();
        tel.Dispose();
        vloei.Dispose();
        foreach (var d in new List<Doel>(doelen.Values)) Los(d, true);
    }

    void Gebeurt(IntPtr hk, uint soort, IntPtr h, int obj, int kind, uint th, uint ti)
    {
        if (obj != 0 || kind != 0 || h == IntPtr.Zero) return;
        Veilig(() =>
        {
            Doel d;
            if (soort == 3)
            {
                var oud = voor;
                voor = h;
                if (doelen.TryGetValue(oud, out d)) Bij(d);
                if (!doelen.ContainsKey(h)) Kijk(h);
                foreach (var x in new List<Doel>(doelen.Values)) Laag(x);
                return;
            }
            if (soort == 0x0A || soort == 0x0B)
            {
                if (!doelen.TryGetValue(h, out d)) return;
                d.sleept = soort == 0x0A;
                Bij(d);
                Laag(d);
                return;
            }
            if (soort == 0x800C)
            {
                if (doelen.TryGetValue(h, out d) && d.balk != null) d.balk.Titel();
                return;
            }
            if (soort == 0x800B)
            {
                if (doelen.TryGetValue(h, out d)) Bij(d);
                return;
            }
            if (soort == 0x8001)
            {
                mag.Remove(h);
                if (doelen.TryGetValue(h, out d)) Los(d, false);
                return;
            }
            if (doelen.TryGetValue(h, out d))
                Bij(d);
            else if (soort == 0x8002 || soort == 0x17 || soort == 0x8018) Kijk(h);
        });
    }

    // De titelbalken krijgen een vleugje van de kleur van je achtergrond
    public void Tint(float[] c)
    {
        if (c == null || c.Length < 3 || eigen == null) return;
        var k = Color.FromArgb(
            (int)Math.Max(0, Math.Min(255, c[0])),
            (int)Math.Max(0, Math.Min(255, c[1])),
            (int)Math.Max(0, Math.Min(255, c[2])));
        if (k == Balk.Kleur) return;
        Balk.Kleur = k;
        eigen.Post(_ => Veilig(() =>
        {
            foreach (var d in doelen.Values)
                if (d.balk != null) d.balk.Opnieuw();
        }), null);
    }

    // Valt DIXOS om, dan zet dit hulpje de titelbalken van Windows terug. Anders zou je vensters zonder knoppen
    // overhouden.
    public static void Bewaak(int pid)
    {
        try
        {
            using (var p = Process.GetProcessById(pid)) p.WaitForExit();
        }
        catch { }
        Thread.Sleep(1500);
        Mutex x;
        if (Mutex.TryOpenExisting("DixOS_enkel", out x))
        {
            x.Dispose();
            return;
        }
        Taakbalk.Toon();
        N.EnumWindows((h, l) =>
        {
            if (GetProp(h, MERK) != IntPtr.Zero) Herstel(h);
            return true;
        }, IntPtr.Zero);
    }

    void Alles()
    {
        voor = N.GetForegroundWindow();
        foreach (var d in new List<Doel>(doelen.Values))
            if (!N.IsWindow(d.h))
            {
                mag.Remove(d.h);
                Los(d, false);
            }
            else
            {
                Bij(d);
                Vorm(d);
                Laag(d);
            }
        N.EnumWindows((h, l) =>
        {
            if (!doelen.ContainsKey(h)) Kijk(h);
            return true;
        }, IntPtr.Zero);
        if (mag.Count > 3000) mag.Clear();
        if (proces.Count > 500) proces.Clear();
    }

    // ---- Welke vensters doen mee? ----
    void Kijk(IntPtr h)
    {
        if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.Verhuld(h) || Alleen != null && !Alleen(h)) return;
        bool m;
        if (mag.TryGetValue(h, out m) && !m) return;
        long st = N.Stijl(h), ex = N.ExStijl(h);
        if ((st & 0x40000000) != 0) return;
        if ((st & 0xC00000) != 0xC00000 && (st & 0x40000) == 0
            || (ex & 0x20) != 0
            || (ex & 0x80000) != 0 && Doorzichtig(h)
            || (ex & 0x40000) == 0 && V.InternalGetWindowText(h, new StringBuilder(8), 8) == 0)
            return; // geen titelbalk en geen rand: geen gewoon venster
        if (!m)
        {
            N.RECT r;
            m = !NIET.Contains(N.Klasse(h))
                && (GetProp(h, MERK) != IntPtr.Zero || GetWindowRgnBox(h, out r) == 0)
                && Proces(N.Pid(h));
            mag[h] = m;
            if (!m) return;
        }
        N.RECT v;
        if (!Vlak(h, out v) || v.W < 120 || v.H < 60) return;
        if (IsZoomed(h))
        {
            if (Vol(h, v) && (st & 0xC00000) != 0xC00000) return;
        }
        var d = new Doel { h = h, sinds = N.GetTickCount64() };
        if (!Meet(d, st)) return;
        doelen[h] = d;
        Bij(d);
        if (d.w == 0)
        {
            doelen.Remove(h);
            if (IsZoomed(h) || N.IsIconic(h) || Vol(h, v) || Vergroot(h)) return;
            if (!N.IsHungAppWindow(h)) mag[h] = false;
            return;
        }
        vloei.Start();
    }

    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out int k, out byte a, out int f);

    static bool Doorzichtig(IntPtr h)
    {
        int k, f;
        byte a;
        return !GetLayeredWindowAttributes(h, out k, out a, out f) || (f & 2) != 0 && a < 250 || (f & 1) != 0;
    } // hulpvensters die je niet of maar half ziet

    bool Proces(uint pid)
    {
        if (pid == zelf) return false;
        bool g;
        if (proces.TryGetValue(pid, out g)) return g;
        string pad = "";
        var p = OpenProcess(0x1000, false, pid);
        if (p != IntPtr.Zero)
        {
            var s = new StringBuilder(1024);
            int n = 1024;
            if (QueryFullProcessImageName(p, 0, s, ref n)) pad = s.ToString().ToLowerInvariant();
            CloseHandle(p);
        }
        g = pad != "" && !NIETVAN.Contains(System.IO.Path.GetFileNameWithoutExtension(pad));
        if (g)
            foreach (var x in SPELMAP)
                if (pad.Contains(x)) g = false;
        proces[pid] = g;
        return g;
    }

    static bool Vlak(IntPtr h, out N.RECT r) { return DwmVlak(h, 9, out r, 16) == 0 || N.GetWindowRect(h, out r); }

    [StructLayout(LayoutKind.Sequential)] struct MenuInfo
    {
        public int cb;
        public N.RECT vlak;
        public IntPtr menu, onder;
        public int vlag;
    }

    [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetMenuBarInfo(IntPtr h, int obj, int item, ref MenuInfo i);
    static readonly HashSet<string> LINT = new HashSet<string> { "CabinetWClass", "WordPadClass", "MSPaintApp" };

    // Voor het eerst: hoe breed is de onzichtbare rand om dit venster, en wie tekent de titelbalk?
    static bool Meet(Doel d, long st)
    {
        N.RECT b, v;
        if (!N.GetWindowRect(d.h, out b)) return false;
        double s = Schaal(d.h);
        d.margeS = (int)Math.Round(s * 100);
        bool rek = (st & 0x40000) != 0;
        if (IsZoomed(d.h) || !Vlak(d.h, out v))
        {
            int m = rek
                ? GetSystemMetricsForDpi(32, (uint)(s * 96)) + GetSystemMetricsForDpi(92, (uint)(s * 96)) - 1
                : 2;
            d.marge = new N.RECT { L = m, R = m, B = m };
        }
        else d.marge = new N.RECT { L = v.L - b.L, T = v.T - b.T, R = b.R - v.R, B = b.B - v.B };
        if (d.marge.L < 0 || d.marge.L > 40 || d.marge.T < 0 || d.marge.T > 40) return false;
        if (N.Win11 && N.Klasse(d.h) == "CabinetWClass")
        {
            if (IsZoomed(d.h)) return false;
            d.soort = 4;
            d.kap = (int)Math.Round(31 * s);
        }
        else if (LINT.Contains(N.Klasse(d.h)))
            d.soort = 2;
        else if ((st & 0xC00000) == 0xC00000)
        {
            var p = new Punt();
            ClientToScreen(d.h, ref p);
            d.soort = p.y - b.T > 14 * s ? 1 : 0;
            if (d.soort == 1 && N.Klasse(d.h) == "WinUIDesktopWin32WindowClass")
            {
                if ((st & 0x10000) != 0 || IsZoomed(d.h)) return false;
                d.soort = 3;
                d.kap = p.y - b.T - d.marge.T;
            }
            else if (d.soort == 0 && N.Klasse(d.h) == "WinUIDesktopWin32WindowClass")
            {
                if (IsZoomed(d.h)) return false;
                d.soort = 4;
                d.kap = (int)Math.Round(31 * s);
            }
        }
        d.rek = rek;
        return true;
    }

    static bool Plek(Doel d, out N.RECT v)
    {
        N.RECT b;
        v = b = new N.RECT();
        if (!N.GetWindowRect(d.h, out b)) return false;
        double s = Schaal(d.h), f = s * 100 / d.margeS;
        d.groot = IsZoomed(d.h);
        if (d.groot)
        {
            var i = new N.MONITORINFO { cb = 40 };
            N.GetMonitorInfo(N.MonitorFromWindow(d.h, 2), ref i);
            v = d.soort >= 3
                ? i.werk
                : new N.RECT
                {
                    L = Math.Max(b.L, i.werk.L),
                    T = Math.Max(b.T, i.werk.T),
                    R = Math.Min(b.R, i.werk.R),
                    B = Math.Min(b.B, i.werk.B)
                };
        }
        else
            v = new N.RECT
            {
                L = b.L + (int)Math.Round(d.marge.L * f),
                T = b.T + (int)Math.Round(d.marge.T * f),
                R = b.R - (int)Math.Round(d.marge.R * f),
                B = b.B - (int)Math.Round(d.marge.B * f)
            };
        if (d.soort >= 3)
        {
            if (d.w != 0 && !d.groot) v.T = b.T - d.kap;
            if (d.groot && (b.T != v.T + d.kap || b.L != v.L || b.B != v.B || b.R != v.R))
            {
                var i = new N.MONITORINFO { cb = 40 };
                N.GetMonitorInfo(N.MonitorFromWindow(d.h, 2), ref i);
                v = i.werk;
                N.SetWindowPos(d.h, IntPtr.Zero, v.L, v.T + d.kap, v.W, v.H - d.kap, 0x214);
            }
            return v.W > 0 && v.H > 0;
        }
        d.kap = 0;
        if (d.soort == 1)
        {
            var p = new Punt();
            ClientToScreen(d.h, ref p);
            d.kap = Math.Max(0, p.y - v.T);
            if (GetMenu(d.h) != IntPtr.Zero)
            {
                var m = new MenuInfo { cb = Marshal.SizeOf(typeof(MenuInfo)) };
                if (GetMenuBarInfo(d.h, -3, 0, ref m) && m.vlak.H > 0 && m.vlak.T > v.T && m.vlak.T < p.y)
                    d.kap = m.vlak.T - v.T;
            }
        }
        else if (d.soort == 2)
        {
            uint dpi = (uint)Math.Round(s * 96);
            d.kap =
                GetSystemMetricsForDpi(4, dpi)
                    + GetSystemMetricsForDpi(33, dpi)
                    + GetSystemMetricsForDpi(92, dpi) - (d.groot
                        ? v.T - b.T
                        : 0);
        }
        return v.W > 0 && v.H > 0;
    }

    static double Schaal(IntPtr h)
    {
        int x, y;
        return GetDpiForMonitor(N.MonitorFromWindow(h, 2), 0, out x, out y) == 0 && x > 0 ? x / 96.0 : 1;
    }

    // ---- Eén venster bijwerken ----
    void Bij(Doel d)
    {
        var h = d.h;
        if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.Verhuld(h))
        {
            Verstop(d);
            return;
        }
        N.RECT v;
        int kap = d.kap;
        bool groot = d.groot;
        if (!Plek(d, out v)) return;
        if (Vergroot(h))
        {
            Verstop(d);
            if (d.w != 0)
            {
                Herstel(h);
                d.w = 0;
            }
            return;
        }
        if (!d.groot && Vol(h, v) || d.groot && d.soort == 0)
        {
            Verstop(d);
            if (d.w > 0)
            {
                SetWindowRgn(h, IntPtr.Zero, true);
                d.w = -1;
            }
            return;
        } // schermvullend: niets eromheen
        double s = Schaal(h);
        int ss = (int)Math.Round(s * 100);
        bool maat = v.W != d.w || v.H != d.hh || ss != d.ss || kap != d.kap || groot != d.groot;
        if (maat)
        {
            bool eerst = d.w == 0;
            if (eerst && d.groot) d.margeS = ss;
            if (eerst && d.soort >= 3)
            {
                Kaal(d);
                d.w = -1;
                if (!Plek(d, out v)) return;
            }
            if (!Knip(d, s, v)) return;
            if (eerst)
            {
                Rand1(h, 1);
                Pas(h);
                if (!Knip(d, s, v)) return;
            }
            d.nazien = eerst ? 45 : 6;
            if (eerst) d.nog = true;
            vloei.Start();
            d.w = v.W;
            d.hh = v.H;
            d.ss = ss;
        }
        bool actief = h == voor, plek = v.L != d.vlak.L || v.T != d.vlak.T, wissel = actief != d.actief;
        d.vlak = v;
        d.actief = actief;
        if (d.kap > 0)
        {
            bool nieuw = d.balk == null;
            if (nieuw) d.balk = new Balk(d);
            if (nieuw || maat || plek || wissel) d.balk.Bij();
        }
        if (!d.groot && d.rek)
        {
            bool nieuw = d.greep == null;
            if (nieuw) d.greep = new Greep(d);
            if (nieuw || maat || plek) d.greep.Bij();
        }
        else if (d.greep != null) d.greep.Weg();
        if (d.groot)
        {
            Verberg(d);
            d.getekend = false;
            if (d.balk != null) Laag(d);
            return;
        }
        // De schaduw en het randje volgen van buitenaf en lopen bij het slepen achter: dan staat het oude kader er nog.
        // Daarom zijn ze even weg tot je loslaat.
        if (d.sleept)
        {
            Verberg(d);
            d.getekend = false;
            return;
        }
        if (d.zicht <= 0)
        {
            if (d.sinds == 0)
            {
                d.sinds = N.GetTickCount64();
                d.nazien = 45;
                d.nog = true;
                vloei.Start();
            }
            Laag(d);
            return;
        }
        if (maat || !d.getekend || wissel) Teken(d); else if (plek) Schuif(d);
    }

    static void Rand1(IntPtr h, int stand)
    {
        N.DwmSetWindowAttribute(h, 2, ref stand, 4);
        if (!N.Win11) return;
        int hoek = stand == 1 ? 1 : 0, rand = stand == 1 ? -2 : -1;
        N.DwmSetWindowAttribute(h, 33, ref hoek, 4);
        N.DwmSetWindowAttribute(h, 34, ref rand, 4);
    } // 1: Windows tekent zelf geen rand meer, 0: weer gewoon

    public static void Herstel(IntPtr h)
    {
        RemoveProp(h, MERK);
        Rand1(h, 0);
        if (N.IsHungAppWindow(h)) return;
        SetWindowRgn(h, IntPtr.Zero, true);
        long st = RemoveProp(h, STIJL).ToInt64();
        if (st == 0)
        {
            Pas(h);
            return;
        }
        N.RECT b;
        N.GetWindowRect(h, out b);
        int bl = b.L, bt = b.T;
        SetWindowLongPtr(h, -16, new IntPtr(N.Stijl(h) | st & 0xC40000));
        if ((st & 1) == 0)
            AdjustWindowRectExForDpi(
                ref b,
                (uint)(N.Stijl(h) & 0xFFFFFFFF),
                false,
                (uint)N.ExStijl(h),
                (uint)GetDpiForWindow(h));
        N.SetWindowPos(h, IntPtr.Zero, bl, bt, b.W, b.H, 0x214 | 0x20 | (N.IsIconic(h) ? 3u : 0));
    }

    const string STIJL = "DIXOS_stijl";

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr w);

    [DllImport("user32.dll")]
    static extern bool AdjustWindowRectExForDpi(ref N.RECT r, uint stijl, bool menu, uint ex, uint dpi);

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out N.RECT r);

    // De titelbalk van Windows eraf; het venster wordt precies zo groot als zijn inhoud. Files onthoudt zijn maat zelf
    // en houdt die daarom, anders wordt het bij elke keer openen kleiner. De plek blijft om dezelfde reden gelijk
    static void Kaal(Doel d)
    {
        N.RECT c;
        GetClientRect(d.h, out c);
        long st = N.Stijl(d.h);
        bool zelfde = d.soort == 4;
        N.RECT b;
        N.GetWindowRect(d.h, out b);
        SetProp(d.h, STIJL, new IntPtr(st & 0xC40000 | (zelfde ? 1L : 0)));
        SetProp(d.h, MERK, new IntPtr(1));
        d.marge = new N.RECT();
        SetWindowLongPtr(d.h, -16, new IntPtr(st & ~0xC40000L));
        var i = new N.MONITORINFO { cb = 40 };
        N.GetMonitorInfo(N.MonitorFromWindow(d.h, 2), ref i);
        int t = Math.Max(b.T, i.werk.T + d.kap);
        if (zelfde)
            N.SetWindowPos(
                d.h,
                IntPtr.Zero,
                b.L,
                t,
                b.W,
                Math.Max(100, Math.Min(b.H, Math.Max(i.werk.B, b.B) - t)),
                0x214 | 0x20);
        else N.SetWindowPos(d.h, IntPtr.Zero, b.L, t, c.W, c.H, 0x214 | 0x20);
    }

    // Een venster moet even horen dat de rand anders is, anders staat de inhoud scheef
    static void Pas(IntPtr h) { N.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x4000 | 0x214 | 0x20 | 3); }

    // Een ouder programma dat Windows zelf groter of kleiner maakt, laat zich niet netjes knippen. Dat blijft zoals het
    // is.
    static bool Vergroot(IntPtr h)
    {
        int d = GetDpiForWindow(h);
        return d > 0 && Math.Abs(d - Schaal(h) * 96) > 1;
    }

    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr h);

    static void Verberg(Doel d)
    {
        if (d.rand != null)
            foreach (var x in d.rand)
                if (N.IsWindowVisible(x.Handle)) N.ShowWindow(x.Handle, 0);
    }

    static bool Vol(IntPtr h, N.RECT r)
    {
        var i = new N.MONITORINFO { cb = 40 };
        N.GetMonitorInfo(N.MonitorFromWindow(h, 2), ref i);
        return r.L <= i.vlak.L && r.T <= i.vlak.T && r.R >= i.vlak.R && r.B >= i.vlak.B;
    }

    void Verstop(Doel d)
    {
        d.zicht = 0;
        d.sinds = 0;
        d.getekend = false;
        Verberg(d);
        if (d.balk != null) d.balk.Weg();
        if (d.greep != null) d.greep.Weg();
    }

    void Los(Doel d, bool terug)
    {
        doelen.Remove(d.h);
        if (terug && d.w != 0) Herstel(d.h);
        if (d.rand != null)
            foreach (var x in d.rand) x.DestroyHandle();
        if (d.balk != null) d.balk.Klaar();
        if (d.greep != null) d.greep.DestroyHandle();
        d.rand = null;
    }

    // Een nieuw venster zweeft bij Windows eerst even in beeld; de schaduw komt daar zacht achteraan
    // Windows zet bij sommige vensters na het vergroten zijn eigen vorm terug; dan de onze er weer op
    void Vorm(Doel d)
    {
        N.RECT q;
        if (d.w <= 0
            || GetWindowRgnBox(d.h, out q) != 0
                && q.L == d.doos.L
                && q.T == d.doos.T
                && q.R == d.doos.R
                && q.B == d.doos.B)
            return;
        N.RECT v;
        if (Plek(d, out v)) Knip(d, Schaal(d.h), v);
    }

    void Vloei()
    {
        bool nog = false;
        ulong nu = N.GetTickCount64();
        foreach (var d in new List<Doel>(doelen.Values))
            if (d.nazien > 0)
            {
                d.nazien--;
                if (d.nog && d.nazien % 14 == 2)
                {
                    N.RECT v;
                    if (d.nazien == 2) d.nog = false;
                    if (d.w > 0 && Plek(d, out v))
                    {
                        Rand1(d.h, 1);
                        Knip(d, Schaal(d.h), v);
                    }
                }
                else Vorm(d);
                nog = true;
            }
        foreach (var d in new List<Doel>(doelen.Values))
            if (d.sinds != 0)
            {
                if (nu - d.sinds < 170)
                {
                    nog = true;
                    continue;
                }
                double z = Math.Min(1, (nu - d.sinds - 170) / 140.0 + .1);
                d.zicht = z;
                if (z >= 1) d.sinds = 0; else nog = true;
                d.getekend = false;
                Bij(d);
                if (d.getekend) Laag(d);
            }
        if (!nog) vloei.Stop();
    }

    // De hoekvorm: hoeveel van beeldpunt (x, y), geteld vanaf de hoek, valt binnen de ronding? 0 tot 1
    static readonly Dictionary<int, double[,]> vormen = new Dictionary<int, double[,]>();

    static double[,] Vorm(int r, int rand)
    {
        double[,] t;
        int sleutel = r * 100 + rand;
        if (vormen.TryGetValue(sleutel, out t)) return t;
        int n = r + 1;
        t = new double[n, n];
        double straal = r - rand;
        const int F = 8;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int in_ = 0;
                for (int j = 0; j < F; j++)
                    for (int i = 0; i < F; i++)
                    {
                        double px = x + (i + .5) / F, py = y + (j + .5) / F;
                        if (px < rand || py < rand) continue;
                        if (px >= r
                            || py >= r
                            || Math.Pow((r - px) / straal, MACHT) + Math.Pow((r - py) / straal, MACHT) <= 1)
                            in_++;
                    }
                t[y, x] = in_ / (double)(F * F);
            }
        vormen[sleutel] = t;
        return t;
    }

    // Alleen het zichtbare deel blijft over, met ronde hoeken en zonder de titelbalk en het randje van Windows
    static bool Knip(Doel d, double s, N.RECT v)
    {
        var h = d.h;
        if (N.IsHungAppWindow(h)) return false;
        int rand = d.groot ? 0 : Math.Max(1, (int)Math.Round(s)), r = d.groot ? 0 : (int)Math.Round(STRAAL * s);
        var g = Gebied(h, v, r, rand, d.kap);
        if (g == IntPtr.Zero) return false;
        if (SetWindowRgn(h, g, true) == 0)
        {
            N.DeleteObject(g);
            return false;
        }
        GetWindowRgnBox(h, out d.doos);
        SetProp(h, MERK, new IntPtr(1));
        return true;
    }

    public static IntPtr Gebied(IntPtr h, N.RECT v, int r, int rand, int kap)
    {
        N.RECT e, b;
        N.GetWindowRect(h, out e);
        var oud = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(h));
        N.GetWindowRect(h, out b);
        SetThreadDpiAwarenessContext(oud);
        double f = e.W > 0 ? b.W / (double)e.W : 1;
        if (Math.Abs(f - 1) < .01) f = 1; // een ouder programma dat Windows vergroot, rekent in andere maten
        int L = v.L - e.L, T = v.T - e.T, R = v.R - e.L, B = v.B - e.T;
        r = Math.Min(r, Math.Min(v.W, v.H) / 2);
        var l = new List<int>();
        Action<int, int, int, int> vak = (x1, y1, x2, y2) =>
        {
            y1 = Math.Max(y1, T + kap);
            if (f != 1)
            {
                x1 = (int)Math.Ceiling(x1 * f);
                x2 = (int)Math.Floor(x2 * f);
                y1 = (int)Math.Ceiling(y1 * f);
                y2 = (int)Math.Ceiling(y2 * f);
            }
            if (x2 > x1 && y2 > y1)
            {
                l.Add(x1);
                l.Add(y1);
                l.Add(x2);
                l.Add(y2);
            }
        };
        if (r == 0)
            vak(L, T, R, B);
        else
        {
            var vorm = Vorm(r, rand);
            for (int y = 0; y < r; y++)
            {
                int i = Inham(vorm, r, y);
                if (i >= 0) vak(L + i, T + y, R - i, T + y + 1);
            }
            vak(L + rand, T + r, R - rand, B - r);
            for (int y = r - 1; y >= 0; y--)
            {
                int i = Inham(vorm, r, y);
                if (i >= 0) vak(L + i, B - 1 - y, R - i, B - y);
            }
        }
        var data = new int[8 + l.Count];
        data[0] = 32;
        data[1] = 1;
        data[2] = l.Count / 4;
        data[3] = l.Count * 4;
        data[6] = e.W + 8;
        data[7] = e.H + 8;
        l.CopyTo(data, 8);
        return ExtCreateRegion(IntPtr.Zero, data.Length * 4, data);
    }

    public static int Hoek(double s) { return (int)Math.Round(STRAAL * s); }

    public static void Rond(IntPtr h, IntPtr g)
    {
        if (SetWindowRgn(h, g, true) == 0) N.DeleteObject(g);
    }

    static int Inham(double[,] vorm, int r, int y)
    {
        for (int x = 0; x < r; x++)
            if (vorm[y, x] >= 1) return x;
        return vorm[y, r] >= 1 ? r : -1;
    }

    // ---- Glasrandje en schaduw: vier smalle stroken, net achter het venster ----
    static int Marge(double s) { return (int)Math.Ceiling((WAZIG * 2.4 + ZAK) * s); }

    static Rectangle[] Stroken(Doel d)
    {
        double s = d.ss / 100.0;
        int m = Marge(s), k = (int)Math.Round(STRAAL * s) + 2, i = 2 * Math.Max(1, (int)Math.Round(s));
        var v = d.vlak;
        k = Math.Min(k, v.H / 2);
        return new[]
        {
            new Rectangle(v.L - m, v.T - m, v.W + 2 * m, m + k),
            new Rectangle(v.L - m, v.B - k, v.W + 2 * m, m + k),
            new Rectangle(v.L - m, v.T + k, m + i, v.H - 2 * k),
            new Rectangle(v.R - i, v.T + k, m + i, v.H - 2 * k)
        };
    }

    void Schuif(Doel d)
    {
        if (d.rand == null) return;
        var p = BeginDeferWindowPos(4);
        var st = Stroken(d);
        for (int i = 0; i < 4 && p != IntPtr.Zero; i++)
            p = DeferWindowPos(p, d.rand[i].Handle, IntPtr.Zero, st[i].X, st[i].Y, 0, 0, BLIJF | 1 | 4);
        if (p != IntPtr.Zero) EndDeferWindowPos(p);
    }

    // Horen de stroken nog vlak achter hun venster? Zo niet, dan terugzetten
    void Laag(Doel d)
    {
        var rij = new List<IntPtr>();
        if (d.balk != null && N.IsWindowVisible(d.balk.Handle)) rij.Add(d.balk.Handle);
        if (d.greep != null && N.IsWindowVisible(d.greep.Handle)) rij.Add(d.greep.Handle);
        if (d.rand != null && d.getekend)
            foreach (var x in d.rand) rij.Add(x.Handle);
        if (rij.Count == 0) return;
        var n = d.h;
        bool goed = true;
        foreach (var x in rij)
        {
            n = N.GetWindow(n, 2);
            if (n != x || !N.IsWindowVisible(x))
            {
                goed = false;
                break;
            }
        }
        if (goed) return;
        var na = d.h;
        foreach (var x in rij)
        {
            N.SetWindowPos(x, na, 0, 0, 0, 0, BLIJF | 1 | 2 | 0x40);
            na = x;
        }
    }

    static double Golf(double x)
    {
        double t = 1 / (1 + .3275911 * Math.Abs(x)),
            y =
                1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - .284496736) * t
                    + .254829592) * t * Math.Exp(-x * x);
        return x < 0 ? -y : y;
    }

    static double[] Uitloop(int van, int n, double a, double b, double sig)
    {
        var u = new double[n];
        double q = sig * Math.Sqrt(2);
        for (int i = 0; i < n; i++)
        {
            double p = van + i + .5;
            u[i] = .5 * (Golf((p - a) / q) - Golf((p - b) / q));
        }
        return u;
    }

    unsafe void Teken(Doel d)
    {
        bool nieuw = d.rand == null;
        if (nieuw)
        {
            d.rand = new Rand[4];
            for (int i = 0; i < 4; i++) d.rand[i] = new Rand();
        }
        double s = d.ss / 100.0, sig = WAZIG * s, zak = ZAK * s, kracht = (d.actief ? .50 : .27) * d.zicht;
        int rand = Math.Max(1, (int)Math.Round(s)),
            w = d.w,
            hh = d.hh,
            r = Math.Min((int)Math.Round(STRAAL * s), Math.Min(w, hh) / 2);
        var buiten = Vorm(r, 0);
        var st = Stroken(d);
        double glas = d.zicht;
        int gk = d.actief ? 0x70 : 0x56;
        var dc = N.CreateCompatibleDC(IntPtr.Zero);
        for (int k = 0; k < 4; k++)
        {
            var q = st[k];
            int b = q.Width, g = q.Height;
            if (b <= 0 || g <= 0)
            {
                N.ShowWindow(d.rand[k].Handle, 0);
                continue;
            }
            int ox = q.X - d.vlak.L, oy = q.Y - d.vlak.T;
            var sx = Uitloop(ox, b, 2 * s, w - 2 * s, sig);
            var sy = Uitloop(oy, g, zak + 2 * s, hh + zak - 2 * s, sig);
            var kop = new N.BITMAPINFOHEADER { biSize = 40, biWidth = b, biHeight = -g, biPlanes = 1, biBitCount = 32 };
            IntPtr bits;
            var bm = N.CreateDIBSection(dc, ref kop, 0, out bits, IntPtr.Zero, 0);
            if (bm == IntPtr.Zero) continue;
            uint* p = (uint*)bits;
            for (int y = 0; y < g; y++)
            {
                int ry = oy + y, hy = ry < hh - 1 - ry ? ry : hh - 1 - ry;
                double ky = sy[y] * kracht;
                for (int x = 0; x < b; x++)
                {
                    int rx = ox + x, hx = rx < w - 1 - rx ? rx : w - 1 - rx;
                    double dek = hx < 0 || hy < 0 ? 0 : hx >= r || hy >= r ? 1 : buiten[hy, hx],
                        sa = sx[x] * ky,
                        a = dek * glas + sa * (1 - dek * glas);
                    int c = (int)(gk * dek * glas);
                    *p++ =
                        (uint)(int)(a * 255 + .5) << 24 | (uint)c << 16 | (uint)c << 8 | (uint)Math.Min(
                            (int)(a * 255),
                            c + (int)(6 * dek * glas));
                }
            }
            var was = N.SelectObject(dc, bm);
            var plek = new Punt { x = q.X, y = q.Y };
            var maat = new Punt { x = b, y = g };
            var bron = new Punt();
            var m = new Meng { alfa = 255, soort = 1 };
            UpdateLayeredWindow(d.rand[k].Handle, IntPtr.Zero, ref plek, ref maat, dc, ref bron, 0, ref m, 2);
            N.SelectObject(dc, was);
            N.DeleteObject(bm);
        }
        N.DeleteDC(dc);
        bool eerst = !d.getekend;
        d.getekend = true;
        if (eerst) Laag(d);
    }
}
