using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Echte helderheid van de monitoren (dezelfde instelling als met de knopjes op het scherm zelf)
class Schermen
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FYSIEK
    {
        public IntPtr h;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string naam;
    }

    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] FYSIEK[] a);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint nu, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STAND
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string naam;
        public ushort v1, v2, maat, extra;
        public uint velden;
        public int x, y;
        public uint draai, vast;
        public short kleur, dubbel, yres, tt, volg;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string vorm;
        public ushort punten;
        public uint bpp, b, h, vlag, hz, i1, i2, i3, i4, r1, r2, pb, ph;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string d, int n, ref STAND s);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ChangeDisplaySettingsEx(string d, ref STAND s, IntPtr h, uint vlag, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")]
    static extern int TerugNaarBewaard(string d, IntPtr s, IntPtr h, uint vlag, IntPtr l);

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint vlag, out uint paden, out uint standen);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(
        uint vlag,
        ref uint paden,
        [Out] byte[] p,
        ref uint standen,
        [Out] byte[] s,
        IntPtr t);

    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] d);

    // ---- Namen: het merk, zoals het scherm het zelf doorgeeft ----
    class Info
    {
        public string naam = "Scherm", type = "";
        public bool ingebouwd;
    }

    static readonly Dictionary<string, string> MERK = new Dictionary<string, string>
    {
    { "DEL", "Dell" },
    { "PHL", "Philips" },
    { "SAM", "Samsung" },
    { "SEC", "Samsung" },
    { "GSM", "LG" },
    { "AUS", "ASUS" },
    { "ACI", "ASUS" },
    { "ACR", "Acer" },
    { "BNQ", "BenQ" },
    { "AOC", "AOC" },
    { "HPN", "HP" },
    { "HWP", "HP" },
    { "LEN", "Lenovo" },
    { "MSI", "MSI" },
    { "GBT", "Gigabyte" },
    { "IVM", "iiyama" },
    { "VSC", "ViewSonic" },
    { "SNY", "Sony" },
    { "APP", "Apple" },
    { "MEI", "Panasonic" },
    { "TCL", "TCL" },
    { "HWV", "Huawei" },
    { "XMI", "Xiaomi" },
    { "MED", "Medion" },
    { "NEC", "NEC" },
    { "ENC", "EIZO" }
    };

    static byte[] Vraag(byte[] pad, int plek, int soort, int maat)
    {
        var d = new byte[maat];
        BitConverter.GetBytes(soort).CopyTo(d, 0);
        BitConverter.GetBytes(maat).CopyTo(d, 4);
        Array.Copy(pad, plek, d, 8, 12);
        return DisplayConfigGetDeviceInfo(d) == 0 ? d : null;
    }

    static Dictionary<string, Info> Namen()
    {
        var uit = new Dictionary<string, Info>();
        uint n, m;
        if (GetDisplayConfigBufferSizes(2, out n, out m) != 0) return uit;
        var p = new byte[n * 72];
        var q = new byte[m * 64];
        if (QueryDisplayConfig(2, ref n, p, ref m, q, IntPtr.Zero) != 0) return uit;
        for (int i = 0; i < n; i++)
        {
            var b = Vraag(p, i * 72, 1, 84);
            var d = Vraag(p, i * 72 + 20, 2, 420);
            if (b == null || d == null) continue;
            uint soort = BitConverter.ToUInt32(d, 24);
            var x = new Info
            {
                type = Hdr.Tekst(d, 36, 64),
                ingebouwd = soort == 0x80000000 || soort == 6 || soort == 11 || soort == 13
            };
            string pnp =
                Regex.Match(
                    Hdr.Tekst(d, 164, 128),
                    "DISPLAY#([A-Z]{3})",
                    RegexOptions.IgnoreCase).Groups[1].Value.ToUpperInvariant(),
                merk;
            if (!MERK.TryGetValue(pnp, out merk)) merk = x.type;
            if (pnp == "DEL" && Regex.IsMatch(x.type, @"\bAW\d|alienware", RegexOptions.IgnoreCase)) merk = "Alienware";
            x.naam = x.ingebouwd ? "Laptopscherm" : merk == "" ? "Scherm" : merk;
            uit[Hdr.Tekst(b, 20, 32)] = x;
        }
        return uit;
    }

    // ---- Het scherm van een laptop: dat regelt Windows zelf ----
    static ManagementObject Laptop(string klasse)
    {
        using (var z = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM " + klasse + " WHERE Active=TRUE"))
            foreach (ManagementObject o in z.Get()) return o;
        return null;
    }

    static int LaptopStand()
    {
        try
        {
            using (var o = Laptop("WmiMonitorBrightness"))
                return o == null ? -1 : Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch
        {
            return -1;
        }
    }

    static bool LaptopZet(int v)
    {
        try
        {
            using (var o = Laptop("WmiMonitorBrightnessMethods"))
            {
                if (o == null) return false;
                o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)v });
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    class Mon
    {
        public IntPtr h;
        public uint min, max = 100;
        public int waarde = -1, hz, hzMax;
        public string naam, dev;
        public bool laptop, hdr;
    }

    readonly Kern kern;
    readonly Dictionary<string, Mon> mons = new Dictionary<string, Mon>();
    readonly Dictionary<string, int> wil = new Dictionary<string, int>();
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    volatile bool nieuw = true, lees;
    readonly HashSet<string> geklaagd = new HashSet<string>();
    string vorig = "";
    public Schermen(Kern k) { kern = k; }
    public void Start() { new Thread(Lus) { IsBackground = true, Name = "Schermen" }.Start(); }

    public void Opnieuw()
    {
        nieuw = true;
        wek.Set();
    }

    public void Lees()
    {
        lees = true;
        wek.Set();
    }

    public void Zet(string scherm, int v)
    {
        lock (wil) wil[scherm] = Math.Max(0, Math.Min(100, v));
        wek.Set();
    }

    void Lus()
    {
        bool gezet = false;
        int poging = 0;
        while (true)
        {
            try
            {
                string hw, dw;
                lock (wil)
                {
                    hw = hzWil;
                    hzWil = null;
                    dw = draaiWil;
                    draaiWil = null;
                }
                if (hw != null) DoeHz(hw.Split(':')[0], hw.Split(':')[1]);
                if (dw != null) DoeDraai(dw.Split(':')[0], dw.Split(':')[1]);
                if (nieuw)
                {
                    nieuw = false;
                    lees = false;
                    Open();
                    Stand();
                }
                else if (lees)
                {
                    lees = false;
                    Stand();
                }
                while (true)
                {
                    string s;
                    int v;
                    lock (wil)
                    {
                        if (wil.Count == 0) break;
                        var k = wil.First();
                        s = k.Key;
                        v = k.Value;
                        wil.Remove(s);
                    }
                    if (!Doe(s, v))
                    {
                        Open();
                        Thread.Sleep(80);
                        if (!Doe(s, v) && geklaagd.Add(s))
                        {
                            Log.Schrijf("Helderheid van " + s + " aanpassen lukt niet");
                            kern.Meld("Dit scherm laat zijn helderheid nu niet aanpassen");
                        }
                    }
                    else geklaagd.Remove(s);
                    gezet = true;
                    Thread.Sleep(35);
                }
            }
            catch (Exception e)
            {
                Log.Schrijf("Schermen: " + e.Message);
            }
            // Na het schuiven één keer de eindstand doorgeven. Antwoordt een scherm nog niet (net aangezet, stand-by),
            // dan later opnieuw proberen. Anders af en toe kijken of je het op het scherm zelf hebt veranderd.
            bool onbekend = mons.Count == 0 || mons.Values.Any(m => m.waarde < 0);
            int wacht = gezet ? 1500 : onbekend && poging < 20 ? 3000 + poging * 1500 : 600000;
            if (!wek.WaitOne(wacht))
            {
                if (gezet)
                {
                    gezet = false;
                    Meld("gezet");
                }
                else if (onbekend && poging < 20)
                {
                    poging++;
                    if (mons.Count == 0) nieuw = true; else lees = true;
                }
                else
                {
                    poging = 0;
                    lees = kern.IetsZichtbaar;
                }
            }
            else if (nieuw || lees || hzWil != null || draaiWil != null) poging = 0;
        }
    }

    bool Doe(string s, int v)
    {
        Mon m;
        if (!mons.TryGetValue(s, out m)) return false;
        if (m.hdr) return true;
        if (m.laptop)
        {
            if (!LaptopZet(v)) return false;
            m.waarde = v;
            return true;
        }
        if (!SetMonitorBrightness(m.h, m.min + (uint)Math.Round((m.max - m.min) * v / 100.0))) return false;
        m.waarde = v;
        return true;
    }

    void Open()
    {
        foreach (var m in mons.Values)
            if (m.h != IntPtr.Zero) DestroyPhysicalMonitor(m.h);
        mons.Clear();
        var namen = new Dictionary<string, Info>();
        try
        {
            namen = Namen();
        }
        catch (Exception e)
        {
            Log.Schrijf("Namen van schermen: " + e.Message);
        }
        foreach (var v in kern.Vensters.ToArray())
        {
            if (!v.Aanwezig) continue;
            var vk = v.Vlak;
            var sc = System.Windows.Forms.Screen.AllScreens.FirstOrDefault(x => x.Bounds == vk);
            Info i0;
            if (sc == null || !namen.TryGetValue(sc.DeviceName, out i0)) i0 = new Info();
            var mon = new Mon { naam = i0.naam, laptop = i0.ingebouwd, dev = sc == null ? null : sc.DeviceName };
            foreach (var a in mons.Values)
                if (a.naam == mon.naam && i0.type != "" && mon.naam != i0.type) mon.naam += " " + i0.type;
            if (sc != null) LeesHz(mon);
            if (mon.laptop)
            {
                mons[v.Soort] = mon;
                continue;
            } // twee schermen van hetzelfde merk: het type erbij
            var h = N.MonitorFromPoint(new N.POINT { X = vk.X + vk.Width / 2, Y = vk.Y + vk.Height / 2 }, 2);
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(h, out n) || n == 0) continue;
            var f = new FYSIEK[n];
            if (!GetPhysicalMonitorsFromHMONITOR(h, n, f)) continue;
            for (int i = 1; i < f.Length; i++) DestroyPhysicalMonitor(f[i].h);
            mon.h = f[0].h;
            mons[v.Soort] = mon;
        }
    }

    // ---- Verversing: hoe vaak per seconde het beeld ververst. Hoger = vloeiender. ----
    string hzWil, hzProef;
    int hzNr;
    ulong hzTot;
    string hzVorig = "";

    static STAND Leeg()
    {
        var s = new STAND();
        s.maat = (ushort)Marshal.SizeOf(typeof(STAND));
        return s;
    }

    void LeesHz(Mon m)
    {
        var s = Leeg();
        if (!EnumDisplaySettings(m.dev, -1, ref s)) return;
        m.hz = m.hzMax = (int)s.hz;
        for (int i = 0; i < 4000; i++)
        {
            var q = Leeg();
            if (!EnumDisplaySettings(m.dev, i, ref q)) break;
            if (q.b == s.b && q.h == s.h && q.bpp == s.bpp && (q.vlag & 2) == 0 && q.hz > m.hzMax) m.hzMax = (int)q.hz;
        }
        string nu = m.naam + " " + s.b + "x" + s.h + " op " + m.hz + " Hz (kan " + m.hzMax + ")";
        if (!hzVorig.Contains(nu))
        {
            hzVorig += nu;
            if (hzVorig.Length > 2000) hzVorig = nu;
            Log.Schrijf("Scherm: " + nu);
        }
    }

    public void Hz(string scherm, string wat)
    {
        lock (wil) hzWil = scherm + ":" + wat;
        wek.Set();
    }

    // Eerst op proef: zonder bevestiging gaat het na een kwart minuut vanzelf terug
    void DoeHz(string scherm, string wat)
    {
        Mon m;
        if (!mons.TryGetValue(scherm, out m) || m.dev == null) return;
        int r = 0;
        if (wat == "hoger")
        {
            var s = Leeg();
            if (!EnumDisplaySettings(m.dev, -1, ref s)) return;
            s.hz = (uint)m.hzMax;
            s.velden = 0x400000;
            r = ChangeDisplaySettingsEx(m.dev, ref s, IntPtr.Zero, 0, IntPtr.Zero);
            if (r == 0)
            {
                hzProef = scherm;
                int nr = ++hzNr;
                hzTot = N.GetTickCount64() + 15000;
                Kern.Later(15000, () =>
                {
                    if (nr == hzNr && hzProef == scherm) Hz(scherm, "terug");
                });
            }
            else kern.Meld("Dat lukt niet op dit scherm");
        }
        else if (hzProef != scherm)
            return;
        else if (wat == "houd")
        {
            hzProef = null;
            var s = Leeg();
            if (EnumDisplaySettings(m.dev, -1, ref s))
            {
                s.velden = 0x400000;
                r = ChangeDisplaySettingsEx(m.dev, ref s, IntPtr.Zero, 1, IntPtr.Zero);
            }
        }
        else
        {
            hzProef = null;
            r = TerugNaarBewaard(m.dev, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }
        Log.Schrijf("Verversing " + m.naam + ": " + wat + " (" + r + ")");
        nieuw = true;
    }

    // ---- Kantelen: het tweede scherm liggend of weer staand, ook eerst op proef ----
    string draaiWil, draaiProef;
    int draaiNr;

    public void Draai(string scherm, string wat)
    {
        lock (wil) draaiWil = scherm + ":" + wat;
        wek.Set();
    }

    void DoeDraai(string scherm, string wat)
    {
        Mon m;
        if (!mons.TryGetValue(scherm, out m) || m.dev == null) return;
        int r = 0;
        if (wat == "draai")
        {
            var s = Leeg();
            if (!EnumDisplaySettings(m.dev, -1, ref s)) return;
            string bewaard = System.IO.Path.Combine(Kern.Gegevens, "draai.txt");
            uint staand = 1;
            if (s.b > s.h)
            {
                try { staand = uint.Parse(System.IO.File.ReadAllText(bewaard)); } catch { }
                s.draai = staand;
            }
            else
            {
                try { System.IO.File.WriteAllText(bewaard, s.draai.ToString()); } catch { }
                s.draai = 0;
            }
            uint b = s.b;
            s.b = s.h;
            s.h = b;
            s.velden = 0x80 | 0x80000 | 0x100000;
            r = ChangeDisplaySettingsEx(m.dev, ref s, IntPtr.Zero, 0, IntPtr.Zero);
            if (r != 0)
                kern.Meld("Kantelen lukt niet op dit scherm");
            else
            {
                draaiProef = scherm;
                int nr = ++draaiNr;
                Kern.Later(15000, () =>
                {
                    if (nr == draaiNr && draaiProef == scherm) Draai(scherm, "terug");
                });
                Kern.Later(2500, () =>
                {
                    if (draaiProef == scherm) kern.Stuur("draai", new { t = "draai", over = 12 });
                });
            }
        }
        else if (draaiProef != scherm)
            return;
        else if (wat == "houd")
        {
            draaiProef = null;
            var s = Leeg();
            if (EnumDisplaySettings(m.dev, -1, ref s))
            {
                s.velden = 0x80 | 0x80000 | 0x100000;
                r = ChangeDisplaySettingsEx(m.dev, ref s, IntPtr.Zero, 1, IntPtr.Zero);
            }
        }
        else
        {
            draaiProef = null;
            r = TerugNaarBewaard(m.dev, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }
        Log.Schrijf("Kantelen " + m.naam + ": " + wat + " (" + r + ")");
        nieuw = true;
    }

    // Een scherm op stand-by geeft soms onzin terug: pas geloven als twee metingen achter elkaar gelijk zijn
    static int Meet(Mon m)
    {
        if (m.laptop) return LaptopStand();
        int eerder = -1;
        for (int k = 0; k < 5; k++)
        {
            uint a, b, c;
            if (GetMonitorBrightness(m.h, out a, out b, out c) && c > a && b >= a && b <= c)
            {
                int w = (int)Math.Round(100.0 * (b - a) / (c - a));
                if (w == eerder)
                {
                    m.min = a;
                    m.max = c;
                    return w;
                }
                eerder = w;
            }
            Thread.Sleep(80);
        }
        return -1;
    }

    void Stand()
    {
        var hdr = Hdr.Actief();
        foreach (var m in mons.Values)
        {
            m.hdr = m.dev != null && hdr.Contains(m.dev);
            int w = Meet(m);
            if (w >= 0) m.waarde = w;
        }
        Meld("gelezen");
    }

    void Meld(string hoe)
    {
        var w = mons.Where(m => m.Value.waarde >= 0).ToDictionary(m => m.Key, m => m.Value.waarde);
        var n = mons.ToDictionary(m => m.Key, m => m.Value.naam);
        kern.Stuur(
            "schermen",
            new
            {
                t = "schermen",
                heel = true,
                waarden = w,
                namen = n,
                hdr = mons.Where(m => m.Value.hdr).Select(m => m.Key).ToArray(),
                hz = mons.Where(m => m.Value.hz > 1).ToDictionary(
                    m => m.Key,
                    m =>
                        (object)new
                        {
                            nu = m.Value.hz,
                            max = m.Value.hzMax,
                            over = hzProef == m.Key ? Math.Max(1, (int)((long)(hzTot - N.GetTickCount64()) / 1000)) : 0
                        })
            });
        string nu = string.Join(
            ", ",
            mons.Select(m => m.Value.naam + " " + (m.Value.waarde < 0 ? "onbekend" : m.Value.waarde + "%")));
        if (nu != vorig)
        {
            vorig = nu;
            Log.Schrijf("Helderheid " + hoe + ": " + nu);
        }
    }
}
