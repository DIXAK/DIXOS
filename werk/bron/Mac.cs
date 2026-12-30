using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Een Mac op deze pc zien en besturen, en deze pc op je Mac. Het beeld zelf doen twee gratis programma's: Moonlight
// (kijken) en Sunshine (delen).
// DIXOS zoekt de Mac in je eigen netwerk, koppelt hem, opent hem schermvullend en brengt je weer terug. Niets gaat via
// internet.
class Mac
{
    class Ding
    {
        public string naam, model = "", ip, id;
        public bool deelt, bezig;
        public int poort = 47989;
        public long gezien;
    }

    readonly Kern kern;
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    readonly object slot = new object();
    List<Ding> macs = new List<Ding>();
    volatile bool kijkt;
    bool gezocht;
    string vorig = "";
    int EIGEN = 47989;
    string kijker;
    static long Nu { get { return (long)N.GetTickCount64(); } }
    public Mac(Kern k) { kern = k; }

    public void Start()
    {
#if PROEF
        if (Kern.Los) NepLees();
#endif
        new Thread(Lus) { IsBackground = true, Name = "Mac" }.Start();
        if (AanInst("pcdelen"))
            Kern.Later(kern.Inlog ? 90000 : 4000, () => ThreadPool.QueueUserWorkItem(_ =>
            {
                if (AanInst("pcdelen")) Delen(true);
            }));
    }

    bool AanInst(string n)
    {
        var w = kern.Alg(n);
        return w is bool && (bool)w;
    }

    public void Vraag(string wat, string id, bool waarde)
    {
        if (wat == "kijk")
        {
            kijkt = waarde;
            if (waarde)
                HoudWakker();
            else
            {
                Stop(false);
                vragen = new object[0];
            }
            wek.Set();
            return;
        }
        if (wat == "terug")
        {
            Terug();
            return;
        }
        if (wat == "verder")
        {
            Verder();
            return;
        }
        if (wat == "stop")
        {
            Stop(true);
            return;
        }
        new Thread(() =>
        {
            try
            {
                if (wat == "open")
                    Open(id);
                else if (wat == "koppel")
                    Koppel(id);
                else if (wat == "delen")
                    Delen(waarde);
                else if (wat == "code") Code(id); else if (wat == "opnieuw") Opnieuw();
            }
            catch (Exception e)
            {
                Log.Schrijf("Mac (" + wat + "): " + e.Message);
                stand = "klaar";
                koppel = null;
                fout = "Dat lukte niet. Probeer het nog eens.";
            }
            Stuur();
        }) { IsBackground = true, Name = "Mac " + wat }.Start();
    }

    void Lus()
    {
        wek.WaitOne(kern.Inlog ? 9000 : 1200);
        try
        {
            if (kijker == null) kijker = Kijker();
            Stuur();
        }
        catch (Exception e)
        {
            Log.Schrijf("Moonlight zoeken: " + e.Message);
        }
        if (!kijkt) wek.WaitOne(kern.Inlog ? 36000 : 1300);
        int mis = 0;
        while (true)
        {
            try
            {
                if (kijker == null) kijker = Kijker();
                if (kijkt || kern.IetsZichtbaar)
                {
                    Zoek();
                    if (kijkt || eigenKlaar) Eigen();
                    Stuur();
                }
                mis = 0;
            }
            catch (Exception e)
            {
                if (++mis == 1) Log.Schrijf("Mac zoeken: " + e.Message);
            }
            wek.WaitOne(kijkt ? 1100 : 60000);
        }
    }

    // ---- Wat het scherm laat zien ----
    string stand = "klaar", fout = "", openId = "";
    object koppel;

    void Stuur()
    {
        lock (slot)
        {
            var paren = Gekoppeld();
            string j =
                Kern.Js.Serialize(new
                {
                    t = "mac",
                    kijker = kijker != null,
                    deler = Deler() != null,
                    logo = File.Exists(Path.Combine(Kern.Map, @"web\iconen\Apple.svg")),
                    gezocht,
                    stand,
                    open = openId,
                    fout,
                    koppel,
                    macs = macs.Select(m => new
                    {
                        m.id,
                        m.naam,
                        m.model,
                        m.deelt,
                        m.bezig,
                        gekoppeld = m.id != null && paren.Contains(m.id)
                    }).ToArray(),
                    pc = new
                    {
                        aan = pcAan,
                        klaar = eigenKlaar,
                        naam = pcNaam,
                        bezig = pcBezig,
                        kan = geheim != null,
                        ingesteld,
                        vragen,
                        fout = pcFout,
                        gelukt = pcGelukt
                    }
                });
            if (j == vorig) return;
            vorig = j;
            kern.StuurTekst("mac", j);
        }
    }

    // ---- Zoeken: een Mac vertelt zelf aan het netwerk hoe hij heet en welk model hij is (AirPlay). Draait Sunshine
    // erop, dan antwoordt die op een vaste poort ----
    const string AIR = "._airplay._tcp.local", SUN = "._nvstream._tcp.local";

    class Vondst
    {
        public readonly HashSet<string> wie = new HashSet<string>();

        public readonly Dictionary<string, string> doel = new Dictionary<string, string>(),
            adres = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            kenmerk = new Dictionary<string, string>(),
            van = new Dictionary<string, string>();
    }

    void Zoek()
    {
        var v = new Vondst();
        Roep(v, 1000, AIR.Substring(1), 12, SUN.Substring(1), 12);
        var mist = v.wie.Where(w => !v.doel.ContainsKey(w) || w.EndsWith(AIR) && !v.kenmerk.ContainsKey(w)).ToList();
        if (mist.Count > 0) Roep(v, 500, mist.SelectMany(w => new object[] { w, 33, w, 16 }).ToArray());
        mist = v.doel.Values.Distinct().Where(h => !v.adres.ContainsKey(h)).ToList();
        if (mist.Count > 0) Roep(v, 500, mist.SelectMany(h => new object[] { h, 1 }).ToArray());
        var ik =
            new HashSet<string>(NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address.ToString()));
        var l = new List<Ding>();
        lock (slot) l.AddRange(macs);
        foreach (var w in v.wie.OrderBy(w => w.EndsWith(SUN)))
        {
            string host, model, ip;
            if (!v.doel.TryGetValue(w, out host)) host = "";
            v.kenmerk.TryGetValue(w, out model);
            bool air = w.EndsWith(AIR);
            if (air
                ? !Regex.IsMatch(model ?? "", "^i?Mac", RegexOptions.IgnoreCase)
                : !Regex.IsMatch(host, "mac", RegexOptions.IgnoreCase))
                continue; // alleen Macs, geen tv's of luidsprekers
            if (!v.adres.TryGetValue(host, out ip) && !v.van.TryGetValue(w, out ip) || ik.Contains(ip)) continue;
            var naam = w.Substring(0, w.Length - (air ? AIR : SUN).Length);
            var m = l.FirstOrDefault(x => x.ip == ip) ?? l.FirstOrDefault(x => x.naam == naam);
            if (m == null) l.Add(m = new Ding { naam = naam });
            if (air)
            {
                m.naam = naam;
                m.model = model;
            }
            m.ip = ip;
            m.gezien = Nu;
        }
#if PROEF
        if (nep != null)
        {
            l.Clear();
            foreach (var n in nep)
            {
                n.gezien = Nu;
                l.Add(n);
            }
        }
#endif
        l.RemoveAll(m => Nu - m.gezien > (kijkt ? 9000 : 150000));
        foreach (var m in l) Kijk(m);
        lock (slot) macs = l.OrderBy(m => m.naam).ToList();
        gezocht = true;
    }

    static void Kijk(Ding m)
    {
        try
        {
            string x = Haal("http://" + m.ip + ":" + m.poort + "/serverinfo", 1300);
            m.id = Stuk(x, "uniqueid");
            m.bezig = Stuk(x, "state").EndsWith("BUSY");
            m.deelt = m.id != "";
        }
        catch
        {
            m.deelt = m.bezig = false;
        }
    }

    static string Stuk(string x, string n)
    {
        var m = Regex.Match(x, "<" + n + ">([^<]*)</" + n + ">");
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : "";
    }

    static string Haal(string url, int ms)
    {
        var r = (HttpWebRequest)WebRequest.Create(url);
        r.Timeout = r.ReadWriteTimeout = ms;
        r.Proxy = null;
        r.KeepAlive = false;
        using (var a = r.GetResponse())
        using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
    }

    static void Roep(Vondst v, int ms, params object[] vraag)
    {
        var q = new List<byte> { 0, 0, 0, 0, 0, (byte)(vraag.Length / 2), 0, 0, 0, 0, 0, 0 };
        for (int i = 0; i < vraag.Length; i += 2)
        {
            string n = (string)vraag[i];
            string eind = n.EndsWith(AIR) ? AIR : n.EndsWith(SUN) ? SUN : null;
            var delen = eind == null
                ? n.Split('.')
                : new[] { n.Substring(0, n.Length - eind.Length) }.Concat(eind.Substring(1).Split('.'));
            foreach (var d in delen)
            {
                var b = Encoding.UTF8.GetBytes(d);
                q.Add((byte)b.Length);
                q.AddRange(b);
            }
            int soort = (int)vraag[i + 1];
            q.AddRange(new byte[] { 0, 0, (byte)soort, 0x80, 1 });
        }
        var p = q.ToArray();
        var naar = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);
        var l = new List<UdpClient>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                foreach (var a in n.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                        try { l.Add(new UdpClient(new IPEndPoint(a.Address, 0))); } catch { }
        try
        {
            for (int k = 0; k < 2; k++)
            {
                foreach (var u in l)
                    try { u.Send(p, p.Length, naar); } catch { }
                long tot = Nu + ms / 2;
                while (Nu < tot)
                {
                    foreach (var u in l)
                        try
                        {
                            while (u.Available > 0)
                            {
                                var van = new IPEndPoint(IPAddress.Any, 0);
                                var b = u.Receive(ref van);
                                try { Lees(v, b, van.Address.ToString()); } catch { }
                            }
                        }
                        catch { }
                    Thread.Sleep(20);
                }
            }
        }
        finally
        {
            foreach (var u in l) u.Close();
        }
    }

    static string Naam(byte[] b, ref int p)
    {
        var s = new StringBuilder();
        int q = p, eind = -1;
        for (int n = 0; n < 60; n++)
        {
            int l = b[q++];
            if (l == 0) break;
            if ((l & 0xC0) == 0xC0)
            {
                if (eind < 0) eind = q + 1;
                q = (l & 0x3F) << 8 | b[q];
                continue;
            }
            if (s.Length > 0) s.Append('.');
            s.Append(Encoding.UTF8.GetString(b, q, l));
            q += l;
        }
        p = eind < 0 ? q : eind;
        return s.ToString();
    }

    static void Lees(Vondst v, byte[] b, string van)
    {
        Func<int, int> w = i => b[i] << 8 | b[i + 1];
        int p = 12;
        for (int i = w(4); i > 0; i--)
        {
            Naam(b, ref p);
            p += 4;
        }
        for (int i = w(6) + w(8) + w(10); i > 0 && p < b.Length; i--)
        {
            string n = Naam(b, ref p);
            int soort = w(p), lang = w(p + 8), d = p + 10;
            p = d + lang;
            if (soort == 12)
            {
                int q = d;
                string wie = Naam(b, ref q);
                if (wie.EndsWith(AIR) || wie.EndsWith(SUN))
                {
                    v.wie.Add(wie);
                    v.van[wie] = van;
                }
            }
            else if (soort == 33)
            {
                int q = d + 6;
                v.doel[n] = Naam(b, ref q);
            }
            else if (soort == 1 && lang == 4)
                v.adres[n] = b[d] + "." + b[d + 1] + "." + b[d + 2] + "." + b[d + 3];
            else if (soort == 16)
            {
                v.kenmerk[n] = "";
                for (int q = d; q < p; q += b[q] + 1)
                {
                    string k = Encoding.UTF8.GetString(b, q + 1, b[q]);
                    if (k.StartsWith("model=")) v.kenmerk[n] = k.Substring(6);
                }
            }
        }
    }

    Ding Vind(string id)
    {
        lock (slot) return macs.FirstOrDefault(m => m.deelt && m.id == id);
    }

    // ---- Moonlight ----
    string Kijker()
    {
        foreach (var m in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
            try
            {
                foreach (var f in Directory.GetFiles(
                    Environment.GetFolderPath(m),
                    "Moonlight.lnk",
                    SearchOption.AllDirectories))
                {
                    dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    string p = s.CreateShortcut(f).TargetPath;
                    if (File.Exists(p)) return p;
                }
            }
            catch (Exception e)
            {
                Log.Schrijf("Moonlight zoeken: " + e.Message);
            }
        string g = Path.Combine(
            Environment.GetEnvironmentVariable("ProgramW6432") ?? "",
            @"Moonlight Game Streaming\Moonlight.exe");
        return File.Exists(g) ? g : null;
    }

    // Welke Macs zijn al gekoppeld? Dat houdt Moonlight zelf bij: pas na het koppelen staat er een echt certificaat
    // bij, daarvoor een leeg
    const string PAREN = @"Software\Moonlight Game Streaming Project\Moonlight\hosts";

    static HashSet<string> Gekoppeld()
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(PAREN))
                if (k != null)
                    foreach (var n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                            if (Convert.ToString(s.GetValue("srvcert")).Length > 300) l.Add(Convert.ToString(s.GetValue("uuid")));
        }
        catch { }
        return l;
    }

    // Kent Moonlight dit adres nog van een andere computer, of van voordat Sunshine daar opnieuw werd geïnstalleerd?
    // Dan blijft hij op de oude wachten. Haal het verkeerde adres daar weg; de computer zelf blijft in zijn lijst
    static string Adres(Ding m)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(PAREN))
                if (k != null)
                    foreach (var n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n, true))
                            if (!Convert.ToString(s.GetValue("uuid")).Equals(m.id, StringComparison.OrdinalIgnoreCase))
                                foreach (var a in new[] { "local", "manual" })
                                    if (Convert.ToString(s.GetValue(a + "address")) == m.ip)
                                    {
                                        s.SetValue(a + "address", "");
                                        s.SetValue(a + "port", 0);
                                    }
        }
        catch (Exception e)
        {
            Log.Schrijf("Oud adres: " + e.Message);
        }
        return m.ip + (m.poort == 47989 ? "" : ":" + m.poort);
    }

    // Het eigen venster van Moonlight blijft verborgen: DIXOS laat zelf zien hoe ver het is. Alleen het beeld van de
    // Mac komt tevoorschijn
    Process Begin(string opdracht)
    {
        // Eén keer instellen, tenzij je er zelf iets over koos: geen waarschuwingen die het openen ruim 3 tellen
        // ophouden, en niet op Discord melden dat je je Mac bekijkt
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Path.GetDirectoryName(PAREN)))
                foreach (var n in new[] { "confwarnings", "richpresence" })
                    if (k.GetValue(n) == null) k.SetValue(n, "false");
        }
        catch { }
        return Process.Start(new ProcessStartInfo(
            kijker,
            opdracht)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(kijker)
        });
    }

    static void Sluit(Process p)
    {
        try
        {
            if (p == null || p.HasExited) return;
            foreach (var h in Vensters(p.Id)) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
            if (!p.WaitForExit(3500)) p.Kill();
        }
        catch { }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    static List<IntPtr> Vensters(int pid)
    {
        var l = new List<IntPtr>();
        N.EnumWindows((h, x) =>
        {
            if (N.Pid(h) == pid && N.GetWindow(h, 4) == IntPtr.Zero)
            {
                string k = N.Klasse(h);
                if (k == "SDL_app" || k.StartsWith("Qt")) l.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return l;
    }

    // Gaat er iets mis, dan schrijft Moonlight dat meteen als "Qt Critical" in zijn logbestand. Zijn eigen melding zie
    // je niet, want dat venster is verborgen
    static string Klacht(DateTime sinds)
    {
        try
        {
            var f = new DirectoryInfo(Path.GetTempPath())
                .GetFiles("Moonlight-*.log")
                .Where(x => x.LastWriteTime >= sinds.AddSeconds(-2))
                .OrderByDescending(x => x.LastWriteTime)
                .FirstOrDefault();
            if (f == null) return null;
            string t;
            using (var s = new FileStream(
                f.FullName,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s)) t = r.ReadToEnd();
            foreach (var r in t.Split('\n'))
                if (r.Contains("Qt Critical:")) return r.Trim();
        }
        catch { }
        return null;
    }

    // ---- Koppelen: Moonlight krijgt een code, en die typ jij op de Mac ----
    volatile bool stop;
    Process bezig;
    int geluid;
    long openSinds;

    // Je geluid vast wakker maken zodra het paneel opengaat: dat scheelt bij het openen soms wel 10 tellen
    void HoudWakker()
    {
        if (Interlocked.Exchange(ref geluid, 1) == 1) return;
        long tot = Nu + 600000;
        new Thread(() =>
        {
            try
            {
                Geluid.Wakker(() => Nu < tot
                    && (stand == "open" ? Nu - openSinds < 4000 : kijkt || stand == "verbinden"));
            }
            finally
            {
                geluid = 0;
            }
        }) { IsBackground = true, Name = "Geluid wakker" }.Start();
    }

    void Koppel(string id)
    {
        var m = Vind(id);
        if (m == null || kijker == null) return;
        Stop(true);
        stop = false;
        fout = "";
        var b = new byte[4];
        using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
        string code = (BitConverter.ToUInt32(b, 0) % 10000).ToString("0000");
        var sinds = DateTime.Now;
        var ik = koppel = new { id = m.id, code };
        Process p = null;
        bool ja = false;
        string k = null;
        Log.Schrijf("Mac koppelen: code staat klaar");
        // Een koppelverzoek verloopt na 5 minuten. De eerste keer kan het langer duren, dus daarna gaat hetzelfde
        // verzoek opnieuw, met dezelfde code
        for (int keer = 0; keer < 4 && !stop && !ja && k == null; keer++)
        {
            if (p != null) Sluit(p);
            p = bezig = Begin("pair " + Adres(m) + " --pin " + code);
            if (keer == 0) Stuur();
            long tot = Nu + 285000, na = Nu + 2500;
            while (!stop && Nu < tot && !(ja = Gekoppeld().Contains(m.id)))
            {
                if (p.HasExited)
                {
                    ja = Gekoppeld().Contains(m.id);
                    if (!ja) k = Klacht(sinds) ?? "gestopt";
                    break;
                }
                if (Nu > na && (k = Klacht(sinds)) != null) break;
                Thread.Sleep(350);
            }
        }
        if (ja) Thread.Sleep(900);
        Sluit(p);
        if (koppel != ik) return;
        koppel = null;
        bezig = null;
        if (!ja && !stop)
        {
            Log.Schrijf("Koppelen lukte niet: " + (k ?? "geen antwoord"));
            fout = k != null && k.Contains("PIN")
                ? "De code klopte niet. Probeer het nog eens."
                : "Koppelen lukte niet. Probeer het nog eens.";
        }
        else if (ja) Log.Schrijf("Mac gekoppeld");
    }

    void Stop(bool ook)
    {
        if (koppel == null && !(ook && stand == "verbinden")) return;
        stop = true;
        koppel = null;
        var p = bezig;
        bezig = null;
        if (stand == "verbinden") stand = "klaar";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Sluit(p);
            Stuur();
        });
        Stuur();
    }

    // ---- Openen: de Mac schermvullend op het grote scherm ----
    IntPtr beeld;
    Terugknop terug;

    // Hoogte en breedte van het beeldscherm van de Mac, zodat het precies past. Nieuwe MacBooks hebben een iets hoger
    // scherm dan oude
    static double Vorm(string m)
    {
        if (Regex.IsMatch(
            m,
            "^(MacBookPro18|Mac14,(2|5|6|7|9|10|15)$|Mac15,(3|6|7|8|9|10|11|12|13)$|Mac16,(1|5|6|7|8|12|1"
                + "3)$|Mac(1[7-9]|[2-9]\\d),)"))
            return 3024.0 / 1964;
        return m.StartsWith("MacBook") ? 1.6 : m == "" ? 1.6 : 16.0 / 9;
    }

    static Size Maat(Size s, double v)
    {
        int h = Math.Min(s.Height, 2160), w = (int)Math.Round(h * v / 2) * 2;
        if (w > s.Width)
        {
            w = s.Width & ~1;
            h = (int)Math.Round(w / v / 2) * 2;
        }
        return new Size(w, h & ~1);
    }

    void Open(string id)
    {
        if (stand == "open")
        {
            Verder();
            return;
        }
        var m = Vind(id);
        if (m == null || kijker == null || stand != "klaar") return;
        Stop(true);
        stop = false;
        fout = "";
        stand = "verbinden";
        openId = m.id;
        Stuur();
        var g = kern.Home.Vlak;
        var s = Maat(g.Size, Vorm(m.model));
        var sinds = DateTime.Now;
        N.AllowSetForegroundWindow(-1);
        string hoe = "--display-mode borderless --resolution " + s.Width + "x" + s.Height + " --fps 60 --bitrate 50000";
#if PROEF
        if (Kern.Los)
        {
            if (nepHoe != null) hoe = nepHoe;
            if (nepScherm != null)
            {
                g = new Rectangle(nepScherm[0], nepScherm[1], nepScherm[2], nepScherm[3]);
                s = new Size(nepScherm[4], nepScherm[5]);
            }
        }
#endif
        var p =
            bezig = Begin("stream "
                + Adres(m)
                + " \"Desktop\" "
                + hoe
                + " --absolute-mouse --capture-system-keys always --no-hdr --keep-awake");
        HoudWakker();
        Log.Schrijf("Mac openen op " + s.Width + "x" + s.Height);
        long begin = Nu, weg = 0, peil = 0;
        string k = null;
        beeld = IntPtr.Zero;
        try
        {
            while (!p.HasExited)
            {
                var alle = Vensters(p.Id);
                // zijn eigen venster komt alleen tevoorschijn om te vertellen dat er iets mis is
                bool klaagt = Nu - begin > 500 && alle.Any(x => N.Klasse(x) != "SDL_app" && N.IsWindowVisible(x));
                if (beeld == IntPtr.Zero)
                {
                    var h = alle.FirstOrDefault(x =>
                    {
                        N.RECT r;
                        return N.Klasse(x) == "SDL_app"
                            && N.IsWindowVisible(x)
                            && N.GetWindowRect(x, out r)
                            && r.W > 300;
                    });
                    if (h != IntPtr.Zero)
                    {
                        beeld = h;
                        bezig = null;
                        openSinds = Nu;
                        stand = "open";
                        Log.Schrijf("Mac staat open na " + (Nu - begin) + " ms");
                        Stuur();
                        Kern.Ui.Post(_ =>
                        {
                            try
                            {
                                N.SetForegroundWindow(h);
                                terug = new Terugknop(this, h, g, s);
                                terug.Begin();
                            }
                            catch (Exception e)
                            {
                                Log.Schrijf("Terugknop: " + e.Message);
                            }
                        }, null);
                    }
                    else
                    {
                        if (Nu - peil > 450)
                        {
                            peil = Nu;
                            k = Klacht(sinds);
                        }
                        if (stop || klaagt || k != null || Nu - begin > 45000)
                        {
                            Sluit(p);
                            break;
                        }
                    }
                }
                else if (!N.IsWindow(beeld) || !N.IsWindowVisible(beeld) && !N.IsIconic(beeld))
                {
                    if (weg == 0) weg = Nu;
                    k = Klacht(sinds);
                    if (klaagt || k != null || Nu - weg > 2500)
                    {
                        if (k == null) k = "weg";
                        Sluit(p);
                        break;
                    }
                }
                else weg = 0;
                Thread.Sleep(beeld == IntPtr.Zero ? 90 : 220);
            }
        }
        finally
        {
            bool was = beeld != IntPtr.Zero;
            beeld = IntPtr.Zero;
            bezig = null;
            stand = "klaar";
            openId = "";
            Kern.Ui.Post(_ =>
            {
                if (terug != null)
                {
                    terug.Close();
                    terug = null;
                }
            }, null);
            if (!was && !stop)
            {
                if (k == null) k = Klacht(sinds);
                Log.Schrijf("Mac openen lukte niet: " + (k ?? "geen beeld"));
                fout = "Je Mac geeft geen beeld. Is hij open en ontgrendeld, en staat Sunshine aan?";
            }
            else if (was)
            {
                Log.Schrijf("Mac gesloten" + (k == null ? "" : ": " + k));
                if (k != null) kern.Meld("De verbinding met je Mac viel weg");
            }
            wek.Set();
        }
    }

    public void Terug()
    {
        var h = beeld;
        if (h == IntPtr.Zero) return;
        uint pid = N.Pid(h);
        PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Thread.Sleep(5000);
            try
            {
                if (beeld == h)
                    using (var p = Process.GetProcessById((int)pid))
                        if (p.ProcessName == "Moonlight") p.Kill();
            }
            catch { }
        });
    }

    void Verder()
    {
        var h = beeld;
        if (h != IntPtr.Zero)
            Kern.Ui.Post(_ =>
            {
                if (N.IsIconic(h)) N.ShowWindow(h, 9);
                Invoer.Leeg();
                N.SetForegroundWindow(h);
            }, null);
    }

    // ---- Deze pc op je Mac: Sunshine aan of uit, en koppelen met de code die de Mac laat zien ----
    bool pcAan, eigenKlaar, pcBezig, ingesteld;
    string pcNaam = "", pcFout = "", pcGelukt = "", wie, geheim;
    object[] vragen = new object[0];
    readonly HashSet<string> gehad = new HashSet<string>();
    const string DIENST = "SunshineService";

    static string Deler()
    {
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + DIENST))
            {
                if (k == null) return null;
                string p = Convert.ToString(k.GetValue("ImagePath")).Trim('"'),
                    e = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(p)), "sunshine.exe");
                return File.Exists(e) ? e : null;
            }
        }
        catch
        {
            return null;
        }
    }

    bool Loopt()
    {
#if PROEF
        if (Kern.Los) return nepDienst;
#endif
        using (var d = new ServiceController(DIENST))
            try
            {
                return d.Status == ServiceControllerStatus.Running || d.Status == ServiceControllerStatus.StartPending;
            }
            catch
            {
                return false;
            }
    }

    void Delen(bool aan)
    {
        if (Deler() == null) return;
        pcBezig = true;
        pcFout = "";
        Stuur();
        try
        {
#if PROEF
            if (Kern.Los)
                nepDienst = aan;
            else
#endif
            using (var d = new ServiceController(DIENST))
            {
                if (aan && !Loopt())
                {
                    d.Start();
                    d.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                }
                else if (!aan && Loopt())
                {
                    d.Stop();
                    d.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
            }
            if (!aan)
            {
                eigenKlaar = false;
                vragen = new object[0];
            }
            Log.Schrijf("Pc delen " + (aan ? "aan" : "uit"));
            for (int i = 0; aan && i < 40 && !eigenKlaar; i++)
            {
                Eigen();
                if (!eigenKlaar) Thread.Sleep(350);
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Pc delen: " + e.Message);
            pcFout = aan ? "Sunshine wil niet starten." : "Sunshine wil niet stoppen.";
        }
        finally
        {
            pcBezig = false;
            pcAan = Loopt();
        }
        Stuur();
    }

    readonly object eigenSlot = new object();

    void Eigen()
    {
        lock (eigenSlot) Eigen2();
    }

    void Eigen2()
    {
        pcAan = Loopt();
        if (!pcAan)
        {
            eigenKlaar = false;
            vragen = new object[0];
            return;
        }
        try
        {
            pcNaam = Stuk(Haal("http://127.0.0.1:" + EIGEN + "/serverinfo", 900), "hostname");
        }
        catch
        {
            eigenKlaar = false;
            return;
        }
        eigenKlaar = true;
        if (!AanInst("pcdelen")) return;
        try
        {
            if (geheim == null)
            {
                ingesteld = !Web("GET", "/", null).StartsWith("30");
                if (!ingesteld) Instellen();
            }
            if (geheim != null && kijkt && !pcBezig)
            {
                string a = Web("GET", "/api/pin", null);
                if (!a.StartsWith("200"))
                {
                    if (a.StartsWith("401")) geheim = null;
                    return;
                }
                vragen = ((ArrayList)Kern.Js.Deserialize<Dictionary<string, object>>(a.Substring(4))["pairings"])
                    .Cast<Dictionary<string, object>>()
                    .Reverse()
                    .Where(q => !gehad.Contains(Convert.ToString(q["id"])))
                    .Select(q => (object)new { id = q["id"], naam = Heet(Convert.ToString(q["address"])) })
                    .ToArray();
            }
        }
        catch (Exception e)
        {
            if (pcFout == "") Log.Schrijf("Sunshine: " + e.Message);
        }
    }

    string Heet(string ip)
    {
        lock (slot)
        {
            var m = macs.FirstOrDefault(x => x.ip == ip);
            return m == null ? "Je apparaat" : m.naam;
        }
    }

    // Sunshine wil een naam en wachtwoord voor zijn instellingen. DIXOS verzint die zelf en bewaart ze nergens: zonder
    // koppelverzoek heeft niemand ze nodig
    void Instellen()
    {
        string g = Geheim();
        string a = Web(
            "POST",
            "/api/password",
            new
            {
                currentUsername = "",
                currentPassword = "",
                newUsername = "dixak",
                newPassword = g,
                confirmNewPassword = g
            });
        if (!a.StartsWith("200")) throw new Exception("instellen: " + a);
        wie = "dixak";
        geheim = g;
        ingesteld = true;
        Log.Schrijf("Sunshine is ingesteld");
    }

    static string Geheim()
    {
        var b = new byte[24];
        using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
        return Convert.ToBase64String(b).Replace('+', 'a').Replace('/', 'b');
    }

    void Code(string code)
    {
        pcGelukt = pcFout = "";
        dynamic v = vragen.FirstOrDefault();
        if (v == null || !Regex.IsMatch(code ?? "", "^\\d{4}$")) return;
        pcBezig = true;
        Stuur();
        try
        {
            string naam = v.naam;
            string a = Web("POST", "/api/pin", new { pairing_id = (string)v.id, pin = code, name = naam }, 25000);
            if (a.StartsWith("200") && a.Contains("true"))
            {
                pcGelukt = naam;
                Log.Schrijf("Pc gekoppeld met een ander apparaat");
            }
            else pcFout = "De code klopte niet. Klik op je MacBook nog eens op deze pc.";
            foreach (dynamic q in vragen) gehad.Add((string)q.id);
            vragen = new object[0];
        }
        finally
        {
            pcBezig = false;
        }
    }

    // Alleen naar deze pc zelf (localhost), en alleen daar hoeft het certificaat niet bekend te zijn
    string Web(string methode, string pad, object lijf, int ms = 4000)
    {
        var r = (HttpWebRequest)WebRequest.Create("https://127.0.0.1:" + (EIGEN + 1) + pad);
        r.Method = methode;
        r.Timeout = r.ReadWriteTimeout = ms;
        r.Proxy = null;
        r.AllowAutoRedirect = false;
        r.KeepAlive = false;
        r.ServicePoint.Expect100Continue = false;
        r.ServerCertificateValidationCallback = (o, c, k, f) => true;
        if (geheim != null)
            r.Headers["Authorization"] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(wie + ":" + geheim));
        if (lijf != null)
        {
            var b = Encoding.UTF8.GetBytes(Kern.Js.Serialize(lijf));
            r.ContentType = "application/json";
            r.ContentLength = b.Length;
            using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
        }
        HttpWebResponse a;
        try
        {
            a = (HttpWebResponse)r.GetResponse();
        }
        catch (WebException e)
        {
            a = e.Response as HttpWebResponse;
            if (a == null) throw;
        }
        using (a)
        using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8))
            return (int)a.StatusCode + " " + s.ReadToEnd();
    }

    // Later nog een apparaat koppelen: dan krijgt Sunshine nieuwe gegevens. Windows vraagt daar eerst toestemming voor
    void Opnieuw()
    {
        string g = Geheim(),
            pak =
                Convert.ToBase64String(ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(g),
                    null,
                    DataProtectionScope.CurrentUser));
        pcBezig = true;
        pcFout = pcGelukt = "";
        Stuur();
        try
        {
            using (var p =
                Process.Start(new ProcessStartInfo(
                    Application.ExecutablePath,
                    "--sunshine " + pak) { UseShellExecute = true, Verb = "runas" }))
            {
                p.WaitForExit(60000);
                if (p.ExitCode != 0) throw new Exception("code " + p.ExitCode);
            }
            wie = "dixak";
            geheim = g;
            ingesteld = true;
            eigenKlaar = false;
            Log.Schrijf("Sunshine opnieuw ingesteld");
            for (int i = 0; i < 40 && !eigenKlaar; i++)
            {
                Thread.Sleep(350);
                Eigen();
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Opnieuw instellen: " + e.Message);
            pcFout = "Dat ging niet door. Windows vraagt om toestemming: kies dan Ja.";
        }
        finally
        {
            pcBezig = false;
        }
    }

    public static int Beheer(string pak)
    {
        try
        {
            string g =
                Encoding.UTF8.GetString(ProtectedData.Unprotect(
                    Convert.FromBase64String(pak),
                    null,
                    DataProtectionScope.CurrentUser)),
                exe = Deler();
            if (exe == null || g.Length < 20) return 2;
            using (var d = new ServiceController(DIENST))
            {
                if (d.Status != ServiceControllerStatus.Stopped)
                {
                    d.Stop();
                    d.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
                using (var p =
                    Process.Start(new ProcessStartInfo(
                        exe,
                        "--creds dixak " + g)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = Path.GetDirectoryName(exe)
                    }))
                    if (!p.WaitForExit(15000)) p.Kill();
                // Dit account mag deze ene dienst voortaan zelf aan- en uitzetten, zodat de schakelaar werkt zonder
                // steeds toestemming te vragen
                string sid = WindowsIdentity.GetCurrent().User.Value, sd = Sc("sdshow " + DIENST).Trim();
                if (sd.StartsWith("D:") && !sd.Contains(sid))
                {
                    int i = sd.IndexOf("S:(");
                    string ace = "(A;;RPWPLOCRRC;;;" + sid + ")";
                    Sc("sdset " + DIENST + " " + (i > 0 ? sd.Substring(0, i) + ace + sd.Substring(i) : sd + ace));
                }
                d.Start();
                d.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                return 0;
            }
        }
        catch
        {
            return 1;
        }
    }

    static string Sc(string a)
    {
        using (var p =
            Process.Start(new ProcessStartInfo(
                "sc.exe",
                a) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
        {
            string t = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return t.Replace("\r", "").Replace("\n", "");
        }
    }

    // DIXOS stopt: laat geen onzichtbaar venster achter dat nog aan het koppelen of verbinden is. Staat je Mac al open,
    // dan blijft die gewoon staan
    public void Klaar()
    {
        var p = bezig;
        try
        {
            if (p != null && !p.HasExited) p.Kill();
        }
        catch { }
        if (terug != null) terug.Close();
    }

#if PROEF
    // Proefversie: Macs nadoen met gegevens\mac-proef.json, zodat er niets aan de echte Sunshine of je echte MacBook
    // verandert
    List<Ding> nep;
    string nepHoe;
    bool nepDienst;
    int[] nepScherm;
    public static Point? NepMuis;
    public static bool NepKnop;

    void NepLees()
    {
        string f = Path.Combine(Kern.Gegevens, "mac-proef.json");
        if (!File.Exists(f))
        {
            return;
        }
        var j = Kern.Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
        object o;
        if (j.TryGetValue("eigen", out o)) EIGEN = (int)o;
        if (j.TryGetValue("hoe", out o)) nepHoe = (string)o;
        if (j.TryGetValue("dienst", out o)) nepDienst = (bool)o;
        if (j.TryGetValue("kijker", out o)) kijker = (string)o;
        if (j.TryGetValue("scherm", out o)) nepScherm = ((ArrayList)o).Cast<int>().ToArray();
        NepKnop = j.TryGetValue("knop", out o);
        NepMuis = null;
        if (j.TryGetValue("muis", out o))
        {
            var m = ((ArrayList)o).Cast<int>().ToArray();
            NepMuis = new Point(m[0], m[1]);
        }
        if (j.TryGetValue("macs", out o))
            nep = ((ArrayList)o)
                .Cast<Dictionary<string, object>>()
                .Select(q =>
                    new Ding
                    {
                        naam = (string)q["naam"],
                        model = (string)q["model"],
                        ip = (string)q["ip"],
                        poort = (int)q["poort"]
                    })
                .ToList();
    }

    public void Muis(int x, int y) { NepMuis = new Point(x, y); }

    public void Proef()
    {
        NepLees();
        var v = new Vondst();
        Roep(v, 1000, AIR.Substring(1), 12, SUN.Substring(1), 12);
        Log.Schrijf("Mac proef: "
            + v.wie.Count
            + " gevonden, "
            + v.doel.Count
            + " met plek, "
            + v.adres.Count
            + " met adres, "
            + v.kenmerk.Count
            + " met kenmerk; namen kloppen: "
            + v.wie.Any(w => w == "Proef MacBook" + SUN || w.StartsWith("Proef")));
        wek.Set();
    }
#endif
}
