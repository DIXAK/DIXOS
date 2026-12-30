using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Muis en toetsen nadoen (alleen voor de controller) en toestemming krijgen om een venster naar voren te halen
static class Invoer
{
    [StructLayout(LayoutKind.Sequential)] struct MI
    {
        public int dx, dy, data;
        public uint vlag, tijd;
        public IntPtr extra;
    }

    [StructLayout(LayoutKind.Sequential)] struct KI
    {
        public ushort vk, scan;
        public uint vlag, tijd;
        public IntPtr extra;
    }

    [StructLayout(LayoutKind.Explicit)] struct U
    {
        [FieldOffset(0)] public MI m;
        [FieldOffset(0)] public KI k;
    }

    [StructLayout(LayoutKind.Sequential)] struct IN
    {
        public uint soort;
        public U u;
    }

    [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] i, int maat);
    static readonly int maat = Marshal.SizeOf(typeof(IN));

    static void M(int dx, int dy, int data, uint vlag)
    {
        var i = new IN[1];
        i[0].u.m = new MI { dx = dx, dy = dy, data = data, vlag = vlag };
        SendInput(1, i, maat);
    }

    public static void Leeg() { M(0, 0, 0, 0); }
    public static void Muis(int dx, int dy) { M(dx, dy, 0, 1); }
    public static void Links(bool neer) { M(0, 0, 0, neer ? 2u : 4u); }
    public static void Rechts(bool neer) { M(0, 0, 0, neer ? 8u : 16u); }

    public static void Terug()
    {
        M(0, 0, 1, 0x80);
        M(0, 0, 1, 0x100);
    }

    public static void Wiel(int d) { M(0, 0, d, 0x800); }
    public static void WielZij(int d) { M(0, 0, d, 0x1000); }

    public static void Toets(params ushort[] vk)
    {
        var l = new List<IN>();
        foreach (var v in vk) l.Add(K(v, false));
        for (int i = vk.Length - 1; i >= 0; i--) l.Add(K(vk[i], true));
        SendInput((uint)l.Count, l.ToArray(), maat);
    }

    static IN K(ushort v, bool op)
    {
        var i = new IN { soort = 1 };
        bool ver = v >= 0x21 && v <= 0x2E;
        i.u.k = new KI { vk = v, vlag = (op ? 2u : 0) | (ver ? 1u : 0) };
        return i;
    }

    [ComImport, Guid("4ce576fa-83dc-4F88-951c-9d0782b4e376")] class ToetsC
    {
    }

    [ComImport, Guid("37c994e7-432b-4834-a2f7-dce1f13b834b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IToets
    {
        void Toggle(IntPtr h);
    }

    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();

    public static void Schermtoetsen()
    {
        Kern.Ui.Post(_ =>
        {
            for (int k = 0; k < 2; k++)
                try
                {
                    var t = (IToets)new ToetsC();
                    t.Toggle(GetDesktopWindow());
                    Marshal.ReleaseComObject(t);
                    return;
                }
                catch
                {
                    if (k == 0)
                        try
                        {
                            Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%CommonProgramFiles%\microsoft shared\ink\TabTip.exe")) { UseShellExecute = true });
                            Thread.Sleep(350);
                        }
                        catch { }
                }
        }, null);
    }
}

// Xbox- (XInput) en PlayStation-controllers (rechtstreeks, zonder extra programma). Leest alleen; een game merkt hier
// niets van.
class Controllers
{
    [StructLayout(LayoutKind.Sequential)] struct XPAD
    {
        public ushort k;
        public byte lt, rt;
        public short lx, ly, rx, ry;
        public uint rest;
    }

    [StructLayout(LayoutKind.Sequential)] struct XSTAND
    {
        public uint nr;
        public XPAD p;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "#100")] static extern int XInputGetStateEx(int i, out XSTAND s);

    public const uint OMHOOG = 1,
        OMLAAG = 2,
        LINKS = 4,
        RECHTS = 8,
        MENU = 16,
        KIES = 32,
        L1 = 0x100,
        R1 = 0x200,
        THUIS = 0x400,
        OK = 0x1000,
        TERUG = 0x2000,
        X = 0x4000,
        Y = 0x8000;

    class Bron
    {
        public string naam, soort;
        public uint k;
        public float lx, ly, rx, ry, lt, rt;
        public long laatst;

        public bool Rust
        {
            get
            {
                return k == 0
                    && Math.Abs(lx) < .25f
                    && Math.Abs(ly) < .25f
                    && Math.Abs(rx) < .25f
                    && Math.Abs(ry) < .25f;
            }
        }
    }

    readonly Kern kern;
    readonly object slot = new object();
    readonly Dictionary<string, Bron> bronnen = new Dictionary<string, Bron>();
    Bron meester;
    public string Soort = "ps";
    uint ingedrukt, stokRichting, richting;
    long herhaal, laatstKnop = -99999, laatstPs = -99999, thuisSinds, actiefTot;
    int keer;
    bool thuisGedaan;
    IntPtr voor;
    bool muis;
    string muisProces;
    long wachtMuis;
    double mx, my, wy, wx;
    float sx, sy;
    long stokTijd;
    readonly bool[] vast = new bool[4];
    readonly uint[] nr = new uint[4];
    Oor oor;

    static readonly HashSet<string> GEENMUIS = new HashSet<string>
    {
        "remoteplay",
        "chiaki",
        "chiaki-ng",
        "steam",
        "steamwebhelper",
        "moonlight",
        "parsecd",
        "geforcenow",
        "xboxpcapp",
        "applicationframehost.game",
        "dixos",
        "seelen-ui",
        "rainmeter",
        "shellexperiencehost",
        "searchapp",
        "lockapp"
    };

    static readonly HashSet<string> BROWSER = new HashSet<string>
    {
        "brave",
        "chrome",
        "msedge",
        "firefox",
        "opera",
        "vivaldi"
    };

    static readonly KeyValuePair<uint, string>[] NAMEN =
    {
        P(OK, "ok"),
        P(TERUG, "terug"),
        P(X, "x"),
        P(Y, "y"),
        P(MENU, "menu"),
        P(L1, "l1"),
        P(R1, "r1")
    };

    static KeyValuePair<uint, string> P(uint k, string s) { return new KeyValuePair<uint, string>(k, s); }
    public Controllers(Kern k) { kern = k; }
    static long Nu { get { return (long)N.GetTickCount64(); } }
    public bool NetGebruikt { get { return Nu - laatstKnop < 2500; } }

    bool Aan(string n)
    {
        object o = kern.Alg(n);
        return !(o is bool) || (bool)o;
    }

    public void VerwachtMuis()
    {
        lock (slot) wachtMuis = Aan("muis") ? Nu + 25000 : 0;
    }

    public void Start()
    {
        new Thread(Lus) { IsBackground = true, Name = "Controllers" }.Start();
        var t = new Thread(() =>
        {
            try
            {
                oor = new Oor(this);
                Application.Run();
            }
            catch (Exception e)
            {
                Log.Schrijf("PlayStation-controller: " + e.Message);
            }
        }) { IsBackground = true, Name = "PlayStation" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    // ---- Uitlezen ----
    void Lus()
    {
        long zoek = 0;
        int beurt = 0;
        var klok = Stopwatch.StartNew();
        double vorig = 0;
        string fout = null;
        while (true)
        {
            bool er = false;
            try
            {
                long nu = Nu;
                if (nu >= zoek)
                {
                    zoek = nu + 700;
                    beurt = (beurt + 1) % 4;
                }
                for (int i = 0; i < 4; i++)
                {
                    if (!vast[i] && !(i == beurt && zoek == nu + 700)) continue;
                    XSTAND s;
                    if (XInputGetStateEx(i, out s) != 0)
                    {
                        if (vast[i])
                        {
                            vast[i] = false;
                            lock (slot) bronnen.Remove("x" + i);
                        }
                        continue;
                    }
                    er = true;
                    if (vast[i] && s.nr == nr[i]) continue;
                    vast[i] = true;
                    nr[i] = s.nr;
                    Verwerk(
                        "x" + i,
                        "xbox",
                        s.p.k,
                        As(s.p.lx),
                        As(s.p.ly),
                        As(s.p.rx),
                        As(s.p.ry),
                        s.p.lt / 255f,
                        s.p.rt / 255f);
                }
                double t = klok.Elapsed.TotalSeconds;
                lock (slot) Tik(Math.Min(.05, t - vorig));
                vorig = t;
                fout = null;
            }
            catch (Exception e)
            {
                if (fout != e.Message)
                {
                    fout = e.Message;
                    Log.Schrijf("Controller: " + e.Message);
                }
                Thread.Sleep(1000);
            }
            Thread.Sleep(Nu < actiefTot ? 6 : er ? 14 : 120);
        }
    }

    static float As(short v) { return Math.Max(-1f, v / 32767f); }

    class Oor : NativeWindow
    {
        [StructLayout(LayoutKind.Sequential)] struct RID
        {
            public ushort pagina, gebruik;
            public uint vlag;
            public IntPtr h;
        }

        [StructLayout(LayoutKind.Sequential)] struct INFO
        {
            public uint n, soort, vid, pid, versie;
            public ushort pagina, gebruik;
            public uint a, b;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterRawInputDevices(RID[] r, uint n, uint maat);

        [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr h, uint wat, IntPtr b, ref uint n, uint kop);
        [DllImport("user32.dll")] static extern int GetRawInputDeviceInfo(IntPtr h, uint wat, ref INFO i, ref uint n);
        readonly Controllers c;
        IntPtr buf = Marshal.AllocHGlobal(4096);
        readonly Dictionary<IntPtr, uint> ps = new Dictionary<IntPtr, uint>();
        readonly byte[] r = new byte[4096];

        public Oor(Controllers k)
        {
            c = k;
            CreateHandle(new CreateParams { Caption = "DixOS-controller", Parent = new IntPtr(-3) });
            uint m = (uint)Marshal.SizeOf(typeof(RID));
            var l = new[]
            {
                new RID { pagina = 1, gebruik = 4, vlag = 0x2100, h = Handle },
                new RID { pagina = 1, gebruik = 5, vlag = 0x2100, h = Handle }
            };
            if (!RegisterRawInputDevices(l, 2, m))
                Log.Schrijf("Controllers luisteren lukt niet: " + Marshal.GetLastWin32Error());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xFF)
            {
                try { Lees(m.LParam); } catch { }
            }
            else if (m.Msg == 0xFE)
            {
                ps.Clear();
                if (m.WParam == new IntPtr(2))
                    lock (c.slot) c.bronnen.Remove("p" + m.LParam);
            }
            base.WndProc(ref m);
        }

        void Lees(IntPtr h)
        {
            uint n = 4096;
            int kop = 8 + 2 * IntPtr.Size;
            if (GetRawInputData(h, 0x10000003, buf, ref n, (uint)kop) <= 0 || Marshal.ReadInt32(buf) != 2) return;
            IntPtr d = Marshal.ReadIntPtr(buf, 8);
            uint pid;
            if (!ps.TryGetValue(d, out pid))
            {
                var i = new INFO { n = 32 };
                uint k = 32;
                pid = GetRawInputDeviceInfo(d, 0x2000000b, ref i, ref k) > 0 && i.vid == 0x054C ? i.pid : 0;
                ps[d] = pid;
            }
            if (pid == 0) return;
            int maat = Marshal.ReadInt32(buf, kop), aantal = Marshal.ReadInt32(buf, kop + 4);
            if (maat < 10 || maat > 2048 || aantal < 1) return;
            Marshal.Copy(buf + kop + 8 + (aantal - 1) * maat, r, 0, maat);
            c.Sony("p" + d, pid, r, maat);
        }
    }

    // Accu en kabel van een DualSense; via bluetooth staat de accu alleen in het uitgebreide bericht (bijvoorbeeld als
    // Steam draait)
    long kabelTijd = -99999, accuTijd = -99999;
    int accuPs;
    bool laadtPs;
    public bool PsKabel { get { return Nu - kabelTijd < 2500; } }
    public int? AccuPs { get { return Nu - accuTijd < 60000 ? accuPs : (int?)null; } }
    public bool PsLaadt { get { return laadtPs; } }

    void SonyAccu(byte s)
    {
        int k = s >> 4;
        if (k > 2) return;
        accuPs = k == 2 ? 100 : Math.Min(100, (s & 15) * 10 + 5);
        laadtPs = k != 0;
        accuTijd = Nu;
    }

    // Knoppen uit het bericht van een DualSense of DualShock 4 halen (via kabel en bluetooth net anders ingedeeld)
    internal void Sony(string naam, uint pid, byte[] r, int n)
    {
        bool ds5 = pid == 0x0CE6 || pid == 0x0DF2;
        int a, b, t;
        if (r[0] == 0x31 && n >= 12)
        {
            a = 2;
            b = 9;
            t = 6;
            if (ds5 && n >= 55) SonyAccu(r[54]);
        }
        else if (r[0] == 0x01 && ds5 && n == 64)
        {
            a = 1;
            b = 8;
            t = 5;
            kabelTijd = Nu;
            SonyAccu(r[53]);
        }
        else if (r[0] == 0x01)
        {
            a = 1;
            b = 5;
            t = 8;
        }
        else if (r[0] == 0x11 && n >= 12)
        {
            a = 3;
            b = 7;
            t = 10;
        }
        else return;
        uint k = 0;
        int d = r[b] & 15;
        if (d == 0 || d == 1 || d == 7) k |= OMHOOG;
        if (d >= 1 && d <= 3) k |= RECHTS;
        if (d >= 3 && d <= 5) k |= OMLAAG;
        if (d >= 5 && d <= 7) k |= LINKS;
        int e = r[b], f = r[b + 1], g = r[b + 2];
        if ((e & 16) != 0) k |= X;
        if ((e & 32) != 0) k |= OK;
        if ((e & 64) != 0) k |= TERUG;
        if ((e & 128) != 0) k |= Y;
        if ((f & 1) != 0) k |= L1;
        if ((f & 2) != 0) k |= R1;
        if ((f & 16) != 0) k |= KIES;
        if ((f & 32) != 0) k |= MENU;
        if ((g & 1) != 0) k |= THUIS;
        Verwerk(
            naam,
            "ps",
            k,
            (r[a] - 128) / 127f,
            (128 - r[a + 1]) / 127f,
            (r[a + 2] - 128) / 127f,
            (128 - r[a + 3]) / 127f,
            r[t] / 255f,
            r[t + 1] / 255f);
    }

#if PROEF
    // Nagemaakte controller voor de test: zelfde weg als een echte, vanaf de ruwe berichten
    public void Proef(string soort, string[] reeks)
    {
        new Thread(() =>
        {
            Action<string> zet = k =>
            {
                float lx = k == "stokrechts" ? 1 : k == "stoklinks" ? -1 : k == "stokbeetje" ? .4f : 0;
                uint b = 0;
                foreach (var q in new Dictionary<string, uint>
                {
                { "omhoog", OMHOOG },
                { "omlaag", OMLAAG },
                { "links", LINKS },
                { "rechts", RECHTS },
                { "menu", MENU },
                { "l1", L1 },
                { "r1", R1 },
                { "thuis", THUIS },
                { "ok", OK },
                { "terug", TERUG },
                { "x", X },
                { "y", Y }
                })
                    if (q.Key == k) b = q.Value;
                if (soort == "xbox")
                {
                    Verwerk("proefx", "xbox", b, lx, 0, 0, 0, 0, 0);
                    return;
                }
                bool usb = soort == "usb", kort = soort == "kort";
                var r = new byte[usb ? 64 : 78];
                int a = usb || kort ? 1 : 2, d = usb ? 8 : kort ? 5 : 9;
                r[0] = (byte)(usb || kort ? 1 : 0x31);
                r[a] = (byte)(128 + lx * 127);
                r[a + 1] = r[a + 2] = r[a + 3] = 128;
                r[d] =
                    (byte)((b == OMHOOG
                        ? 0
                        : b == RECHTS
                        ? 2
                        : b == OMLAAG
                        ? 4
                        : b == LINKS
                        ? 6
                        : 8) | (b == X ? 16 : b == OK ? 32 : b == TERUG ? 64 : b == Y ? 128 : 0));
                r[d + 1] = (byte)(b == L1 ? 1 : b == R1 ? 2 : b == MENU ? 32 : 0);
                r[d + 2] = (byte)(b == THUIS ? 1 : 0);
                Sony("proefp", 0x0CE6, r, r.Length);
            };
            zet("");
            Thread.Sleep(200);
            foreach (var s in reeks)
            {
                var d = s.Split(':');
                int ms = d.Length > 1 ? int.Parse(d[1]) : 50;
                if (d[0] == "wacht")
                {
                    Thread.Sleep(ms);
                    continue;
                }
                zet(d[0]);
                Thread.Sleep(ms);
                zet("");
                Thread.Sleep(110);
            }
        }) { IsBackground = true }.Start();
    }
#endif

    // ---- Verwerken ----
    void Verwerk(string naam, string soort, uint k, float lx, float ly, float rx, float ry, float lt, float rt)
    {
        lock (slot)
        {
            long nu = Nu;
            Bron b;
            if (!bronnen.TryGetValue(naam, out b)) bronnen[naam] = b = new Bron { naam = naam, soort = soort, k = k };
            b.k = k;
            b.lx = lx;
            b.ly = ly;
            b.rx = rx;
            b.ry = ry;
            b.lt = lt;
            b.rt = rt;
            bool rust = b.Rust;
            if (!rust)
            {
                b.laatst = nu;
                if (soort == "ps") laatstPs = nu;
            }
            // Komt dezelfde controller dubbel binnen (bijvoorbeeld via DS4Windows), dan telt alleen de eerste
            if (meester != b)
            {
                if (rust || (meester != null && bronnen.ContainsKey(meester.naam) && nu - meester.laatst < 700)) return;
                Los();
                meester = b;
            }
            if (!rust) actiefTot = nu + 4000;
            string s = nu - laatstPs < 5000 ? "ps" : b.soort;
            if (!rust) Soort = s;
            uint nieuw = k & ~ingedrukt, los = ingedrukt & ~k;
            ingedrukt = k;
            if (nieuw != 0) laatstKnop = nu;
            if ((nieuw & THUIS) != 0)
            {
                thuisSinds = nu;
                thuisGedaan = false;
            }
            if ((los & THUIS) != 0 && !thuisGedaan)
            {
                if (Thuis)
                    Stuur("thuis");
                else if (kern.Bureau && voor == IntPtr.Zero) Kern.Ui.Post(_ => kern.Thuis(), null);
            }
            foreach (var q in NAMEN)
            {
                if ((nieuw & q.Key) != 0) Neer(q.Key, q.Value);
                if ((los & q.Key) != 0) Op(q.Key);
            }
            // Stok als richting, met speling zodat hij niet trilt op de grens
            float g = Math.Max(Math.Abs(lx), Math.Abs(ly)), grens = stokRichting != 0 ? .42f : .56f;
            stokRichting = g < grens
                ? 0
                : Math.Abs(lx) > Math.Abs(ly)
                ? (lx < 0 ? LINKS : RECHTS)
                : (ly > 0 ? OMHOOG : OMLAAG);
            uint dp = k & 15;
            uint r = (dp & OMHOOG) != 0
                ? OMHOOG
                : (dp & OMLAAG) != 0
                ? OMLAAG
                : (dp & LINKS) != 0
                ? LINKS
                : (dp & RECHTS) != 0
                ? RECHTS
                : muis && !Thuis
                ? 0
                : stokRichting;
            if (r != richting)
            {
                richting = r;
                keer = 0;
                if (r != 0)
                {
                    laatstKnop = nu;
                    Richting(r);
                    herhaal = nu + 360;
                }
            }
            if (Thuis && nu - stokTijd > 15)
            {
                float tx = Math.Abs(rx) > .12f ? rx : g < .56f && g > .12f ? lx * 1.3f : 0,
                    ty = Math.Abs(ry) > .12f ? -ry : g < .56f && g > .12f ? -ly * 1.3f : 0;
                if (Math.Abs(tx - sx) > .025f
                    || Math.Abs(ty - sy) > .025f
                    || (tx == 0 && ty == 0 && (sx != 0 || sy != 0)))
                {
                    sx = tx;
                    sy = ty;
                    stokTijd = nu;
                    kern.Home.Post("{\"t\":\"stick\",\"x\":"
                        + tx.ToString("0.##", CultureInfo.InvariantCulture)
                        + ",\"y\":"
                        + ty.ToString("0.##", CultureInfo.InvariantCulture)
                        + "}");
                }
            }
        }
    }

    void Los()
    {
        if ((ingedrukt & OK) != 0 && muis) Invoer.Links(false);
        if ((ingedrukt & X) != 0 && muis) Invoer.Rechts(false);
        ingedrukt = 0;
        richting = stokRichting = 0;
    }

    static string Naam(uint r)
    {
        return r == OMHOOG ? "omhoog" : r == OMLAAG ? "omlaag" : r == LINKS ? "links" : "rechts";
    }

    // Luistert het startscherm nu naar de controller?
    bool Thuis
    {
        get
        {
            return kern.Altijd
                || !kern.Bureau
                    && (voor == IntPtr.Zero
                        || !muis
                            && kern.Home != null
                            && kern.Home.Zichtbaar
                            && N.IsWindow(voor)
                            && !kern.IsVol(voor)
                            && N.MonitorFromWindow(voor, 2) != N.MonitorFromWindow(kern.Home.Greep, 2));
        }
    } // op je bureaublad brengt alleen de PS- of Xbox-knop je terug

    void Stuur(string k)
    {
        kern.Home.Post("{\"t\":\"knop\",\"k\":\"" + k + "\",\"soort\":\"" + Soort + "\"}");
        if (!kern.Altijd && !kern.IsEigen(N.GetForegroundWindow())) Kern.Ui.Post(_ => kern.Home.NaarVoren(), null);
    }

    void Richting(uint r)
    {
        if (Thuis)
            Stuur(Naam(r));
        else if (muis) Invoer.Toets((ushort)(r == OMHOOG ? 0x26 : r == OMLAAG ? 0x28 : r == LINKS ? 0x25 : 0x27));
    }

    void Neer(uint k, string naam)
    {
        if (Thuis)
        {
            Stuur(naam);
            return;
        }
        if (!muis) return;
        bool br = BROWSER.Contains(muisProces);
        if (k == OK)
            Invoer.Links(true);
        else if (k == X)
            Invoer.Rechts(true);
        else if (k == TERUG)
        {
            if (br) Invoer.Terug(); else Invoer.Toets(0x1B);
        }
        else if (k == Y)
            Invoer.Schermtoetsen();
        else if (k == MENU)
            Invoer.Toets(0x0D);
        else if (k == L1 && br) Invoer.Toets(0x11, 0x10, 0x09); else if (k == R1 && br) Invoer.Toets(0x11, 0x09);
    }

    void Op(uint k)
    {
        if (!muis || Thuis) return;
        if (k == OK) Invoer.Links(false); else if (k == X) Invoer.Rechts(false);
    }

    void Tik(double dt)
    {
        long nu = Nu;
        if (richting != 0 && nu >= herhaal)
        {
            keer++;
            herhaal = nu + (keer > 10 ? 70 : 105);
            if (Thuis || muis) Richting(richting);
            laatstKnop = nu;
        }
        if ((ingedrukt & THUIS) != 0 && !thuisGedaan && nu - thuisSinds > 560)
        {
            thuisGedaan = true;
            if (Aan("thuisknop"))
            {
                bool t = Thuis;
                Kern.Ui.Post(_ =>
                {
                    if (!t || !kern.TerugNaarApp()) kern.Thuis();
                }, null);
            }
        }
        var b = meester;
        if (!muis || b == null || Thuis)
        {
            mx = my = wx = wy = 0;
            return;
        }
        double m = Math.Sqrt(b.lx * b.lx + b.ly * b.ly);
        if (m > .14)
        {
            double u = Math.Pow(Math.Min(1, (m - .14) / .82), 2.1) * 2100 * (b.lt > .3 ? .3 : 1) * dt;
            mx += b.lx / m * u;
            my -= b.ly / m * u;
            int x = (int)mx, y = (int)my;
            mx -= x;
            my -= y;
            if (x != 0 || y != 0) Invoer.Muis(x, y);
            actiefTot = nu + 1000;
        }
        if (Math.Abs(b.ry) > .16)
        {
            wy += Math.Sign(b.ry) * Math.Pow((Math.Abs(b.ry) - .16) / .84, 1.8) * 2600 * dt;
            int w = (int)wy;
            if (Math.Abs(w) >= 12)
            {
                wy -= w;
                Invoer.Wiel(w);
            }
        }
        if (Math.Abs(b.rx) > .3)
        {
            wx += Math.Sign(b.rx) * Math.Pow((Math.Abs(b.rx) - .3) / .7, 1.8) * 2000 * dt;
            int w = (int)wx;
            if (Math.Abs(w) >= 12)
            {
                wx -= w;
                Invoer.WielZij(w);
            }
        }
    }

    // Welk programma staat vooraan? Alleen programma's die je met de controller hebt geopend krijgen de muis op de
    // stick.
    public void Voorgrond(IntPtr h)
    {
        string p = h == IntPtr.Zero ? null : kern.ProcesNaam(h);
        lock (slot)
        {
            if (h == voor && h == IntPtr.Zero) return;
            bool was = muis;
            voor = h;
            if (p == null)
            {
                muis = false;
            }
            else
            {
                if (wachtMuis > Nu && !GEENMUIS.Contains(p))
                {
                    muisProces = p;
                    wachtMuis = 0;
                }
                muis = p == muisProces && Aan("muis");
            }
            if (was && !muis)
            {
                if ((ingedrukt & OK) != 0) Invoer.Links(false);
                if ((ingedrukt & X) != 0) Invoer.Rechts(false);
            }
        }
    }
}
