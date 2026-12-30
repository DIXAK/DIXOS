using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

// Philips Hue: praat rechtstreeks met de bridge in huis, niets gaat via internet.
// De sleutel wordt versleuteld bewaard (alleen leesbaar voor dit Windows-account) in gegevens\hue.dat.
class Hue
{
    class SleutelWeg : Exception
    {
    }

    class Opdracht
    {
        public string wat, kamer, scene;
        public double waarde;
        public Venster v;
    }

    readonly Kern kern;
    readonly string pad;
    string ip, id, naam = "Philips Hue", sleutel, duim, uitleg, status = "zoeken", certNaam, certDuim, vorig = "";
    int over;
    volatile bool zoek, koppel, kijkt;
    bool forceer;
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    readonly List<Opdracht> rij = new List<Opdracht>();
    Dictionary<string, object> groepen, lampen;
    Dictionary<string, List<object>> scenes = new Dictionary<string, List<object>>();
    long scenesTijd = -9999999, groepTijd;
    readonly Dictionary<string, int[]> laatsteKleur = new Dictionary<string, int[]>();
    static readonly CultureInfo I = CultureInfo.InvariantCulture;
    static readonly byte[] ZOUT = Encoding.UTF8.GetBytes("DixakHome");

    public Hue(Kern k)
    {
        kern = k;
        pad = Path.Combine(Kern.Gegevens, "hue.dat");
    }

    public void Start()
    {
        LeesSleutel();
        new Thread(Lus) { IsBackground = true, Name = "Hue" }.Start();
    }

    public void Wek() { wek.Set(); }

    public void Zoek()
    {
        zoek = true;
        wek.Set();
    }

    static long Nu { get { return (long)N.GetTickCount64(); } }

    public void Vraag(string wat, string kamer, string scene, double waarde, Venster v)
    {
        if (wat == "zoek")
        {
            Zoek();
            return;
        }
        if (wat == "koppel")
        {
            koppel = true;
            wek.Set();
            return;
        }
        if (wat == "kijk")
        {
            kijkt = waarde > 0;
            if (kijkt)
            {
                scenesTijd = Math.Min(scenesTijd, Nu - 540000);
                wek.Set();
            }
            return;
        }
        lock (rij)
        {
            if (wat == "helder" || wat == "aan")
                rij.RemoveAll(o => o.kamer == kamer && (o.wat == "helder" || o.wat == "aan"));
            rij.Add(new Opdracht { wat = wat, kamer = kamer, scene = scene, waarde = waarde, v = v });
        }
        wek.Set();
    }

    void Lus()
    {
        int mis = 0, vroeg = 0;
        long volgende = 0;
        while (true)
        {
            try
            {
                if (zoek || ip == null)
                {
                    zoek = false;
                    if (status != "ok") Zet("zoeken", null);
                    if (!Vind())
                    {
                        Zet("weg", null);
                        wek.WaitOne(sleutel == null ? 180000 : kern.Inlog && vroeg++ < 8 ? 6000 : 30000);
                        zoek = true;
                        continue;
                    }
                    mis = 0;
                    volgende = 0;
                }
                if (sleutel == null)
                {
                    if (status != "koppelen") Zet("koppelen", uitleg);
                    wek.WaitOne(koppel ? 0 : 3600000);
                    if (koppel)
                    {
                        koppel = false;
                        Koppel();
                        volgende = 0;
                    }
                    continue;
                }
                Opdracht o = null;
                lock (rij)
                    if (rij.Count > 0) o = rij[0];
                if (o != null)
                {
                    long w = o.wat == "sfeer" ? 0 : 240 - (Nu - groepTijd);
                    if (w > 0) Thread.Sleep((int)w);
                    lock (rij)
                    {
                        if (rij.Count == 0) continue;
                        o = rij[0];
                        rij.RemoveAt(0);
                    }
                    Doe(o);
                    groepTijd = Nu;
                    volgende = Nu + 1000;
                    forceer = true;
                    continue; // sleep eerst, zodat bij schuiven alleen de laatste stand gaat
                }
                if (Nu >= volgende)
                {
                    if (kern.IetsZichtbaar)
                    {
                        Peil();
                        mis = 0;
                    }
                    volgende = Nu + (kijkt ? 1600 : 6000);
                }
                wek.WaitOne((int)Math.Max(30, Math.Min(6000, volgende - Nu)));
            }
            catch (SleutelWeg)
            {
                sleutel = null;
                uitleg = "De bridge kent deze pc niet meer.";
                Bewaar();
            }
            catch (Exception e)
            {
                if (++mis == 1) Log.Schrijf("Hue: " + e.Message);
                if (mis >= 3)
                {
                    ip = null;
                    if (status != "weg") Zet("weg", "Even geen contact met je bridge.");
                }
                lock (rij) rij.Clear();
                wek.WaitOne(mis > 5 ? 30000 : 2500);
            }
        }
    }

    void Zet(string s, string u)
    {
        status = s;
        Stuur(new { t = "hue", status = s, naam, uitleg = u, over, kamers = new object[0] });
    }

    void Stuur(object o)
    {
        string j = Kern.Js.Serialize(o);
        if (j == vorig && !forceer) return;
        vorig = j;
        forceer = false;
        kern.StuurTekst("hue", j);
    }

    // ---- Verbinding ----
    string Http(string methode, string p, string lijf, int ms = 5000)
    {
        var r = (HttpWebRequest)WebRequest.Create("https://" + ip + "/" + p);
        r.Method = methode;
        r.Timeout = ms;
        r.ReadWriteTimeout = ms;
        r.Proxy = null;
        r.ServicePoint.Expect100Continue = false;
        r.ServicePoint.ConnectionLimit = 4;
        r.ServerCertificateValidationCallback = Vertrouwd;
        if (lijf != null)
        {
            var b = Encoding.UTF8.GetBytes(lijf);
            r.ContentType = "application/json";
            r.ContentLength = b.Length;
            using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
        }
        using (var a = r.GetResponse())
        using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
    }

    // De bridge heeft een eigen certificaat met zijn serienummer als naam; na het koppelen moet het precies datzelfde
    // certificaat blijven
    bool Vertrouwd(object o, X509Certificate c, X509Chain k, SslPolicyErrors f)
    {
        var x = new X509Certificate2(c);
        certNaam = x.GetNameInfo(X509NameType.SimpleName, false).ToLowerInvariant();
        certDuim = x.Thumbprint;
        if (duim != null && sleutel != null) return certDuim == duim;
        return id == null || certNaam == id;
    }

    string Api(string methode, string p, string lijf = null)
    {
        string a = Http(methode, "api/" + sleutel + "/" + p, lijf);
        if (a.StartsWith("["))
            foreach (var x in Kern.Js.Deserialize<ArrayList>(a))
            {
                var d = x as Dictionary<string, object>;
                object e;
                if (d != null && d.TryGetValue("error", out e))
                {
                    var f = (Dictionary<string, object>)e;
                    if (Convert.ToInt32(f["type"]) == 1) throw new SleutelWeg();
                    Log.Schrijf("Hue: " + f["description"]);
                }
            }
        return a;
    }

    bool Vind()
    {
        var l = new List<string>();
        if (ip != null) l.Add(ip);
        if (bewaardIp != null) l.Add(bewaardIp);
        if (Probeer(l)) return true;
        return Probeer(Mdns());
    }

    string bewaardIp;

    bool Probeer(IEnumerable<string> l)
    {
        foreach (var a in l.Distinct().ToArray())
        {
            string oud = ip;
            try
            {
                ip = a;
                bool gekoppeld = sleutel != null;
                if (!gekoppeld) id = null;
                var j = Kern.Js.Deserialize<Dictionary<string, object>>(Http("GET", "api/0/config", null, 3500));
                string b = j["bridgeid"].ToString().ToLowerInvariant();
                if (certNaam != b || (gekoppeld && id != b))
                {
                    ip = null;
                    continue;
                }
                id = b;
                naam = j.ContainsKey("name") ? j["name"].ToString() : naam;
                if (bewaardIp != a)
                {
                    bewaardIp = a;
                    if (gekoppeld) Bewaar();
                }
                return true;
            }
            catch (Exception e)
            {
                ip = null;
                if (a == oud || a == bewaardIp) Log.Schrijf("Bridge niet bereikbaar: " + e.Message);
            }
        }
        return false;
    }

    static List<string> Mdns()
    {
        var uit = new List<string>();
        var q = new List<byte> { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var d in new[] { "_hue", "_tcp", "local" })
        {
            q.Add((byte)d.Length);
            q.AddRange(Encoding.ASCII.GetBytes(d));
        }
        q.AddRange(new byte[] { 0, 0, 12, 0x80, 1 });
        var b = q.ToArray();
        var naar = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);
        var l = new List<UdpClient>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                foreach (var a in n.GetIPProperties().UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                        try { l.Add(new UdpClient(new IPEndPoint(a.Address, 0))); } catch { }
        for (int k = 0; k < 3 && uit.Count == 0; k++)
        {
            foreach (var u in l)
                try { u.Send(b, b.Length, naar); } catch { }
            long tot = Nu + 900;
            while (Nu < tot)
            {
                foreach (var u in l)
                    try
                    {
                        while (u.Available > 0)
                        {
                            var van = new IPEndPoint(IPAddress.Any, 0);
                            var a = u.Receive(ref van);
                            if (Encoding.ASCII.GetString(a).Contains("_hue") && !uit.Contains(van.Address.ToString()))
                                uit.Add(van.Address.ToString());
                        }
                    }
                    catch { }
                Thread.Sleep(25);
            }
        }
        foreach (var u in l) u.Close();
        return uit;
    }

    // ---- Koppelen: alleen als jij daarom vraagt en zelf op de knop van de bridge drukt ----
    void Koppel()
    {
        long tot = Nu + 60000;
        uitleg = null;
        while (Nu < tot)
        {
            over = (int)((tot - Nu + 999) / 1000);
            Zet("wachten", null);
            var a = Kern.Js.Deserialize<ArrayList>(Http("POST", "api", "{\"devicetype\":\"dixak_home#pc\"}"));
            var d = (Dictionary<string, object>)a[0];
            object o;
            if (d.TryGetValue("success", out o))
            {
                sleutel = ((Dictionary<string, object>)o)["username"].ToString();
                duim = certDuim;
                Bewaar();
                scenesTijd = -9999999;
                Log.Schrijf("Hue gekoppeld");
                return;
            }
            if (d.TryGetValue("error", out o) && Convert.ToInt32(((Dictionary<string, object>)o)["type"]) != 101)
            {
                uitleg = ((Dictionary<string, object>)o)["description"].ToString();
                break;
            }
            wek.WaitOne(1000);
        }
        if (uitleg == null) uitleg = "Er is niet op de knop gedrukt. Probeer het nog eens.";
        Zet("koppelen", uitleg);
    }

    void LeesSleutel()
    {
        try
        {
            if (!File.Exists(pad)) return;
            var j =
                Kern.Js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(
                    File.ReadAllBytes(pad),
                    ZOUT,
                    DataProtectionScope.CurrentUser)));
            bewaardIp = (string)j["ip"];
            id = (string)j["id"];
            sleutel = (string)j["sleutel"];
            duim = (string)j["duim"];
        }
        catch (Exception e)
        {
            Log.Schrijf("Hue-sleutel onleesbaar: " + e.Message);
            sleutel = null;
        }
    }

    void Bewaar()
    {
        try
        {
            if (sleutel == null)
            {
                if (File.Exists(pad)) File.Delete(pad);
                duim = null;
                return;
            }
            File.WriteAllBytes(
                pad,
                ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(Kern.Js.Serialize(new { ip = bewaardIp, id, sleutel, duim })),
                    ZOUT,
                    DataProtectionScope.CurrentUser));
        }
        catch (Exception e)
        {
            Log.Schrijf("Hue-sleutel bewaren: " + e.Message);
        }
    }

    // ---- Stand opvragen ----
    static Dictionary<string, object> Vak(object o, string k)
    {
        var d = o as Dictionary<string, object>;
        object v;
        return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null;
    }

    static object W(Dictionary<string, object> d, string k)
    {
        object v;
        return d != null && d.TryGetValue(k, out v) ? v : null;
    }

    static double G(object o, double anders = 0) { return o == null ? anders : Convert.ToDouble(o, I); }

    void Peil()
    {
        groepen = Kern.Js.Deserialize<Dictionary<string, object>>(Api("GET", "groups"));
        lampen = Kern.Js.Deserialize<Dictionary<string, object>>(Api("GET", "lights"));
        if (Nu - scenesTijd > 600000)
        {
            scenesTijd = Nu;
            Scenes();
        }
        var uit = new List<KeyValuePair<string, object>>();
        foreach (var g in groepen)
        {
            var d = (Dictionary<string, object>)g.Value;
            string type = (string)W(d, "type");
            if (type != "Room" && type != "Zone") continue;
            var ids = ((ArrayList)W(d, "lights") ?? new ArrayList()).Cast<object>().Select(x => x.ToString()).ToArray();
            if (ids.Length == 0) continue;
            int aan = 0, tel = 0;
            double bri = 0, r = 0, gr = 0, b = 0;
            foreach (var l in ids)
            {
                var s = Vak(W(lampen, l), "state");
                if (s == null) continue;
                if (W(s, "reachable") is bool && !(bool)W(s, "reachable")) continue;
                tel++;
                if (!(W(s, "on") is bool && (bool)W(s, "on"))) continue;
                aan++;
                bri += W(s, "bri") == null ? 254 : G(W(s, "bri"));
                var k = Kleur(s);
                r += k[0];
                gr += k[1];
                b += k[2];
            }
            int[] kl;
            if (aan > 0)
                laatsteKleur[g.Key] = kl = new[] { (int)(r / aan), (int)(gr / aan), (int)(b / aan) };
            else if (!laatsteKleur.TryGetValue(g.Key, out kl)) kl = new[] { 255, 200, 120 };
            List<object> sc;
            scenes.TryGetValue(g.Key, out sc);
            string n = (string)W(d, "name");
            uit.Add(new KeyValuePair<string, object>(
                (type == "Zone" ? "2" : "1") + n,
                new
                {
                    id = g.Key,
                    naam = n,
                    soort = type == "Zone" ? "zone" : (string)W(d, "class") ?? "",
                    aan = aan > 0,
                    deels = aan > 0 && aan < tel,
                    helderheid = aan > 0 ? Math.Max(1, (int)Math.Round(bri / aan / 2.54)) : 0,
                    kleur = kl,
                    scenes = sc ?? new List<object>()
                }));
        }
        if (status != "ok") status = "ok";
        bool leeg;
        lock (rij) leeg = rij.Count == 0;
        if (leeg)
            Stuur(new
            {
                t = "hue",
                status = "ok",
                naam,
                kamers = uit.OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase).Select(x => x.Value).ToArray()
            });
    }

    void Scenes()
    {
        var j = Kern.Js.Deserialize<Dictionary<string, object>>(Api("GET", "scenes"));
        var u = new Dictionary<string, List<object>>();
        var namen = new HashSet<string>();
        foreach (var s in j.OrderByDescending(x =>
            (W(x.Value as Dictionary<string, object>, "lastupdated") ?? "").ToString()))
        {
            var d = (Dictionary<string, object>)s.Value;
            string g = (string)W(d, "group"), n = (string)W(d, "name");
            if (g == null
                || n == null
                || (W(d, "recycle") is bool && (bool)W(d, "recycle"))
                || !namen.Add(g + "|" + n.ToLowerInvariant()))
                continue;
            List<object> l;
            if (!u.TryGetValue(g, out l)) u[g] = l = new List<object>();
            if (l.Count < 12) l.Add(new { id = s.Key, naam = n });
        }
        scenes = u;
    }

    static double Gam(double v)
    {
        v = Math.Max(0, Math.Min(1, v));
        return 255 * (v <= .0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - .055);
    }

    static double[] Kleur(Dictionary<string, object> s)
    {
        double r, g, b;
        string m = W(s, "colormode") as string;
        var xy = W(s, "xy") as ArrayList;
        if (m == "ct" || xy == null)
        {
            double k = 1e6 / Math.Max(150, Math.Min(500, G(W(s, "ct"), 366))) / 100;
            r = k <= 66 ? 255 : 329.7 * Math.Pow(k - 60, -.1332);
            g = k <= 66 ? 99.47 * Math.Log(k) - 161.1 : 288.1 * Math.Pow(k - 60, -.0755);
            b = k >= 66 ? 255 : k <= 19 ? 0 : 138.5 * Math.Log(k - 10) - 305;
        }
        else
        {
            double x = G(xy[0]), y = Math.Max(.001, G(xy[1])), X = x / y, Z = (1 - x - y) / y;
            r = 3.2406 * X - 1.5372 - .4986 * Z;
            g = -.9689 * X + 1.8758 + .0415 * Z;
            b = .0557 * X - .2040 + 1.0570 * Z;
            double mx = Math.Max(.0001, Math.Max(r, Math.Max(g, b)));
            r = Gam(r / mx);
            g = Gam(g / mx);
            b = Gam(b / mx);
        }
        Func<double, double> w = v => Math.Max(0, Math.Min(255, v)) * .88 + 255 * .12;
        return new[] { w(r), w(g), w(b) };
    }

    // ---- Opdrachten ----
    void Doe(Opdracht o)
    {
        if (o.kamer == null || !System.Text.RegularExpressions.Regex.IsMatch(o.kamer, "^[0-9]+$")) return;
        string g = "groups/" + o.kamer + "/action";
        if (o.wat == "aan")
            Api("PUT", g, o.waarde > 0 ? "{\"on\":true}" : "{\"on\":false}");
        else if (o.wat == "helder")
            Api(
                "PUT",
                g,
                o.waarde < 1
                    ? "{\"on\":false}"
                    : "{\"on\":true,\"bri\":"
                        + Math.Max(1, Math.Min(254, (int)Math.Round(o.waarde * 2.54)))
                        + ",\"transitiontime\":3}");
        else if (o.wat == "scene")
            Api("PUT", g, Kern.Js.Serialize(new { scene = o.scene }));
        else if (o.wat == "sfeer") Sfeer(o);
    }

    // De lampen in de kleuren van je achtergrond zetten, om en om de hoofdkleur en de accentkleur
    void Sfeer(Opdracht o)
    {
        var p = o.v != null && o.v.Palet != null ? o.v.Palet : kern.Home.Palet;
        if (p == null || groepen == null) return;
        var ids = ((ArrayList)W((Dictionary<string, object>)W(groepen, o.kamer), "lights"))
            .Cast<object>()
            .Select(x => x.ToString())
            .ToArray();
        int n = 0;
        foreach (var l in ids)
        {
            var s = Vak(W(lampen, l), "state");
            if (s == null) continue;
            bool aan = W(s, "on") is bool && (bool)W(s, "on");
            string e = "\"on\":true,\"transitiontime\":12" + (aan || W(s, "bri") == null ? "" : ",\"bri\":160");
            int q = n % 2 == 0 ? 0 : 3;
            if (W(s, "xy") != null)
            {
                var c = Vol(p[q], p[q + 1], p[q + 2]);
                e += ",\"xy\":[" + c[0].ToString("0.0000", I) + "," + c[1].ToString("0.0000", I) + "]";
                n++;
            }
            else if (W(s, "ct") != null)
            {
                e += ",\"ct\":" + (p[q] > p[q + 2] ? 420 : 230);
                n++;
            }
            Api("PUT", "lights/" + l + "/state", "{" + e + "}");
            Thread.Sleep(70);
        }
    }

    static double[] Vol(double r, double g, double b)
    {
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
        double s = mx > 0 ? (mx - mn) / mx : 0, w = s < .05 ? s : Math.Max(s, .82);
        Func<double, double> f = v =>
        {
            double t = mx - mn < 1 ? 1 : (v - mn) / (mx - mn);
            double u = 1 - w + w * t;
            return u <= .04045 ? u / 12.92 : Math.Pow((u + .055) / 1.055, 2.4);
        };
        double R = f(r),
            G2 = f(g),
            B = f(b),
            X = .4124 * R + .3576 * G2 + .1805 * B,
            Y = .2126 * R + .7152 * G2 + .0722 * B,
            Z = .0193 * R + .1192 * G2 + .9505 * B,
            t2 = X + Y + Z;
        return new[] { X / t2, Y / t2 };
    }
}
