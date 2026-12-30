using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

static class Log
{
    static readonly object slot = new object();

    public static void Schrijf(string t)
    {
        try
        {
            lock (slot)
            {
                string p = Path.Combine(Kern.Gegevens, "logboek.txt");
                if (File.Exists(p) && new FileInfo(p).Length > 400000) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("dd-MM HH:mm:ss ") + t + "\r\n");
            }
        }
        catch { }
    }
}

static class Programma
{
    public static string OPDRACHT = "DixOS-opdracht";

    [STAThread]
    static void Main(string[] a)
    {
        Kern.Map = AppDomain.CurrentDomain.BaseDirectory;
        Kern.Gegevens = Path.Combine(Kern.Map, "gegevens");
        Directory.CreateDirectory(Kern.Gegevens);
        if (a.Length > 1 && a[0] == "--sunshine")
        {
            Environment.ExitCode = Mac.Beheer(a[1]);
            return;
        }
        if (a.Length > 1 && a[0] == "--bewaak")
        {
            Ronding.Bewaak(int.Parse(a[1]));
            return;
        }
        string naam = "DixOS_enkel";
        if (Kern.Los)
        {
            naam += "_los";
            OPDRACHT += "-los";
        }
        bool nieuw;
        using (var slot = new Mutex(true, naam, out nieuw))
        {
            if (!nieuw && a.Contains("--herstart"))
            {
                try
                {
                    nieuw = slot.WaitOne(12000);
                }
                catch (AbandonedMutexException)
                {
                    nieuw = true;
                }
                a = new string[0];
            }
            bool inlog = a.Contains("--inloggen");
            if (!nieuw && inlog) return; // door Windows gestart bij het inloggen, maar het startscherm is er al
            if (!nieuw)
            {
                N.AllowSetForegroundWindow(-1);
                Stuur(a.Length > 0 ? string.Join("\u0001", a) : "--thuis");
                return;
            } // nog eens openen = naar huis
            if (a.Contains("--stop")) return;
            // Voor het installatieprogramma, terwijl het startscherm niet draait: starten met Windows regelen, en bij
            // het verwijderen alles in Windows terugzetten
            if (a.Length > 1 && a[0] == "--autostart")
            {
                Opstart.Zet(a[1] == "aan");
                return;
            }
            if (a.Contains("--opruimen"))
            {
                Opstart.Opruimen();
                return;
            }
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Log.Schrijf("Fout: " + e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Schrijf("Zware fout: " + e.ExceptionObject);
#if PROEF
            if (a.Length > 1 && a[0] == "--wizardfoto")
            {
                using (var w = Wizard.Maak())
                {
                    w.Show();
                    Application.DoEvents();
                    if (a.Length > 2 && a[2] == "wissel")
                    {
                        w.Controls[0].Controls.OfType<Button>().First(b => b.Text == (Taal.En ? "Nederlands" : "English")).PerformClick();
                        Application.DoEvents();
                    }
                    using (var p = new Bitmap(w.Width, w.Height))
                    {
                        w.DrawToBitmap(p, new Rectangle(0, 0, w.Width, w.Height));
                        p.Save(a[1]);
                    }
                    if (a.Length > 2 && a[2] == "klik")
                        foreach (var k2 in w.Controls[0].Controls.OfType<Button>().Where(b => b.Text == Taal.T("Zo installeren", "Install like this")))
                            k2.PerformClick();
                }
                return;
            }
#endif
            // Na een nieuwe installatie wacht DIXOS tot je de vragenlijst invult; tot die tijd blijft het van Windows
            // af
            if (!Kern.Los && File.Exists(Wizard.Vlag) && !Wizard.Wacht()) return;
            if (a.Contains("--wizard"))
                using (var w = Wizard.Maak()) w.ShowDialog();
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var k = new Kern { Inlog = inlog };
            k.Begin();
            Application.Run();
        }
    }

    static void Stuur(string t)
    {
        var h = N.FindWindow(null, OPDRACHT);
        if (h == IntPtr.Zero) return;
        var b = Marshal.StringToHGlobalUni(t);
        var c = new N.COPYDATA { soort = new IntPtr(77), lengte = (t.Length + 1) * 2, data = b };
        IntPtr r;
        N.SendMessageTimeout(h, 0x4A, IntPtr.Zero, ref c, 2, 5000, out r);
        Marshal.FreeHGlobal(b);
    }
}

// Het hart: twee schermen, alle bronnen en de berichten ertussen
class Kern
{
#if PROEF
    // Losse proefversie naast de echte: met gegevens\los.txt draait hij onder een eigen naam en buiten beeld, en blijft
    // hij van Windows af. Regel 1: schermen (zie Nep), regel 2: extra opties
    public static bool Los { get { return File.Exists(Path.Combine(Gegevens, "los.txt")); } }
#else
    public static bool Los { get { return false; } }
#endif
    public static string Map, Gegevens;
    public static SynchronizationContext Ui;

    public static readonly JavaScriptSerializer Js = new JavaScriptSerializer
    {
        MaxJsonLength = int.MaxValue,
        RecursionLimit = 200
    };

    public Venster Home, Philips;
    public Achtergrond Beeld;
    public Muziek Muz;
    public Systeem Sys;
    public Schermen Sch;
    public Hue Lamp;
    public Programmas Progs;
    public Controllers Ctl;
    public Weer Wr;
    public Bluetooth Bt;
    public WindowsKleur Kleur;
    public readonly Ronding Rond = new Ronding();
    public Mac Appel;
    public Hdr Hd;
    public Extra Ex;
    public Dictionary<string, object> Inst;
    CoreWebView2Environment env;
    string instPad;
    System.Windows.Forms.Timer tel;
    Opdrachten opdr;
    readonly Dictionary<string, string> laatste = new Dictionary<string, string>();
    N.WinEventProc haak;
    System.Windows.Forms.Timer bewaarTel;

    public async void Begin()
    {
        ik = this;
        Ui = SynchronizationContext.Current;
        instPad = Path.Combine(Gegevens, "instellingen.json");
        LeesInst();
        Directory.CreateDirectory(Path.Combine(Gegevens, "beeld"));
        Log.Schrijf("Gestart");
        opdr = new Opdrachten(this);
        Beeld = new Achtergrond(this);
        Muz = new Muziek(this);
        Sys = new Systeem(this);
        Sch = new Schermen(this);
        Lamp = new Hue(this);
        Progs = new Programmas(this);
        Wr = new Weer(this);
        Ctl = new Controllers(this);
        Bt = new Bluetooth(this);
        Kleur = new WindowsKleur(this);
        Appel = new Mac(this);
        Hd = new Hdr(this);
        Ex = new Extra(this);
        foreach (var x in Alg("naStart") as ArrayList ?? new ArrayList()) Opstart.Na.Add(x.ToString());
        if (Inlog)
        {
            inlogTot = N.GetTickCount64() + 150000;
            Beeld.Straks = Opstart.WallpaperKomt;
            Later(45000, Opstart.Straks);
        }
        string extra = "";
#if PROEF
        if (Los)
        {
            Altijd = true;
            var r = File.ReadAllLines(Path.Combine(Gegevens, "los.txt"));
            NepLees(r.Length > 0 ? r[0] : "");
            extra = r.Length > 1 && r[1] != "" ? " " + r[1] : "";
        }
#endif
        for (int poging = 0; ; poging++) // vlak na het aanzetten van de pc is Windows soms nog niet zover
        {
            string fout;
            try
            {
                var o = new CoreWebView2EnvironmentOptions(
                    "--disable-features=msSmartScreenProtection,CalculateNativeWinOcclusion "
                        + "--autoplay-policy=no-user-gesture-required"
                        + extra,
                    "nl");
                env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Gegevens, "webview"), o);
                await MaakVensters();
                break;
            }
            catch (Exception e)
            {
                fout = e.Message;
                bool weg = e is WebView2RuntimeNotFoundException;
                if (poging == 9 || weg && poging == 2)
                {
                    Log.Schrijf("Starten mislukt: " + e);
                    MessageBox.Show(
                        weg
                            ? "Op deze pc ontbreekt een onderdeel dat DIXOS nodig heeft: "
                                + "Microsoft Edge WebView2.\n\nStart het installatieprogramma "
                                + "van DIXOS nog een keer. Dat zet het er gratis bij."
                            : "DIXOS kon niet starten.\n\n" + e.Message,
                        "DIXOS",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    Application.Exit();
                    return;
                }
            }
            Log.Schrijf("Starten lukt nog niet: " + fout);
            if (Home != null)
            {
                try { Home.Dispose(); } catch { }
                Home = null;
            }
            await Task.Delay(poging < 4 ? 1200 : 6000);
        }
        Beeld.Start();
        Muz.Start();
        Sys.Start();
        Lamp.Start();
        Progs.Start();
        Wr.Start();
        Bt.Start();
        Appel.Start();
        Pictogrammen(Bureau);
        if (!Los)
        {
            Sch.Start();
            Ctl.Start();
            Opstart.Snelkoppeling();
            ZetVak();
            ZetRond();
            haak = (h, s, w, ob, k, th, ti) => VoorgrondAnders(w);
            N.SetWinEventHook(3, 3, IntPtr.Zero, haak, 0, 0, 0);
            opdr.LuisterNaarVensters();
        }
        if (!Los && Ja("startBureau")) NaarBureau(true, IntPtr.Zero);
        tel = new System.Windows.Forms.Timer { Interval = 450 };
        tel.Tick += (s, e) => Kijk();
        tel.Start();
        SystemEvents.DisplaySettingsChanged += (s, e) => Later(1500, Herindelen);
        SystemEvents.PowerModeChanged += (s, e) =>
        {
            if (e.Mode == PowerModes.Resume)
                Later(4000, () =>
                {
                    Herindelen();
                    Wr.Nu();
                    Sch.Lees();
                    Lamp.Zoek();
                    Bt.Wek();
                });
        };
    }

    // Pictogram naast de klok van Windows (uit te zetten bij Aanpassen)
    Systeemvak vak;

    void ZetVak()
    {
        var w = Alg("vak");
        bool aan = !(w is bool) || (bool)w;
        if (aan && vak == null)
            vak = new Systeemvak(this);
        else if (!aan && vak != null)
        {
            vak.Weg();
            vak = null;
        }
    }

    // Ronde vensters met een glazen titelbalk (uit te zetten bij Aanpassen)
    bool bewaakt;

    void ZetRond()
    {
        var w = Alg("rond");
        bool aan = !(w is bool) || (bool)w;
        if (aan && !bewaakt)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(
                    Application.ExecutablePath,
                    "--bewaak " + Process.GetCurrentProcess().Id) { UseShellExecute = false })) { }
                bewaakt = true;
            }
            catch (Exception e)
            {
                Log.Schrijf("Bewaker: " + e.Message);
                return;
            }
        }
        Rond.Zet(aan);
        TintRond();
    }

    static Kern ik;

    void TintRond()
    {
        if (!Rond.Loopt || Home == null) return;
        var l = Alg("kleur") as ArrayList;
        Rond.Tint(l != null && l.Count == 3 ? l.Cast<object>().Select(Convert.ToSingle).ToArray() : Home.Palet);
    }

    public static void Herstart()
    {
        Log.Schrijf("Opnieuw starten");
        if (ik != null) ik.Rond.Zet(false);
        Process.Start(Application.ExecutablePath, "--herstart");
        Application.Exit();
    }

    public static void Later(int ms, Action f)
    {
        System.Threading.Timer t = null;
        t = new System.Threading.Timer(_ =>
        {
            if (t != null) t.Dispose();
            Ui.Post(x =>
            {
                try
                {
                    f();
                }
                catch (Exception e)
                {
                    Log.Schrijf("Later: " + e.Message);
                }
            }, null);
        }, null, ms, -1);
    }

    async Task MaakVensters()
    {
        var p = Plekken();
        Home = new Venster(this, "home", p[0]);
        await Home.Maak(env);
        Beeld.Voeg(Home);
        if (p.Length > 1)
            try
            {
                await MaakPhilips(p[1]);
            }
            catch (Exception e)
            {
                Log.Schrijf("Tweede scherm lukt nog niet: " + e.Message);
            } // BewaakPlek probeert het vanzelf opnieuw
    }

    async Task MaakPhilips(Rectangle r)
    {
        var v = new Venster(this, "philips", r);
        try
        {
            await v.Maak(env);
        }
        catch
        {
            try { v.Dispose(); } catch { }
            throw;
        }
        Philips = v;
        Beeld.Voeg(v);
    }

    // Het hoofdscherm krijgt het startscherm, een tweede scherm (liefst een staand) het bedieningspaneel
    Rectangle[] nep;

    Rectangle[] Plekken()
    {
        if (nep != null) return nep;
        var s = Screen.AllScreens
            .Where(x => !x.Primary)
            .OrderByDescending(x => x.Bounds.Height > x.Bounds.Width)
            .FirstOrDefault();
        var w = Alg("paneel");
        return s == null || w is bool && !(bool)w
            ? new[] { Screen.PrimaryScreen.Bounds }
            : new[] { Screen.PrimaryScreen.Bounds, s.Bounds };
    }

    // Zelfherstel: staat een venster niet waar het hoort (scherm aan, uit of verplaatst zonder melding), dan opnieuw
    // indelen
    int scheef;

    void BewaakPlek()
    {
        var p = Plekken();
        bool tweede = Philips != null && Philips.Aanwezig,
            goed = Home.Vlak == p[0]
                && Home.OpPlek
                && tweede == p.Length > 1
                && (!tweede || Philips.Vlak == p[1] && Philips.OpPlek);
        if (goed) scheef = 0; else if (++scheef == 7 || scheef % 60 == 0) Herindelen();
    }

    bool indelen, nogEens;

    async void Herindelen()
    {
        if (indelen)
        {
            nogEens = true;
            return;
        }
        indelen = true;
        try
        {
            do
            {
                nogEens = false;
                var p = Plekken();
                Home.Zet(p[0]);
                if (p.Length > 1)
                {
                    if (Philips == null)
                        await MaakPhilips(p[1]);
                    else
                    {
                        Philips.Zet(p[1]);
                        if (!Philips.Visible) Philips.Toon();
                    }
                }
                else if (Philips != null) Philips.Verberg();
                Beeld.Vers();
                Sch.Opnieuw();
                Hd.Vraag("lees", "", 0, true);
                Log.Schrijf("Schermen ingedeeld: "
                    + string.Join(" en ", p.Select(r => r.Width + "x" + r.Height + " op " + r.X + "," + r.Y)));
            } while (nogEens);
        }
        catch (Exception e)
        {
            Log.Schrijf("Herindelen: " + e.Message);
        }
        finally
        {
            indelen = false;
        }
    }

#if PROEF
    // Eén of twee schermen nabootsen: --nep "x,y,b,h[,schaal in %[,hoogte taakbalk]];…", zonder iets erachter weer
    // gewoon
    public double[] NepSchaal = new double[2];
    public int[] NepBalk = new int[2];

    void NepLees(string s)
    {
        nep = null;
        NepSchaal = new double[2];
        NepBalk = new int[2];
        if (string.IsNullOrEmpty(s)) return;
        var l = s.Split(';').Select(q => q.Split(',').Select(int.Parse).ToArray()).ToArray();
        nep = l.Select(g => new Rectangle(g[0], g[1], g[2], g[3])).ToArray();
        for (int i = 0; i < l.Length; i++)
        {
            NepSchaal[i] = l[i].Length > 4 ? l[i][4] / 100.0 : 1;
            NepBalk[i] = l[i].Length > 5 ? l[i][5] : 0;
        }
    }

    public void Nep(string s)
    {
        NepLees(s);
        Herindelen();
    }
#endif

    // ---- Instellingen ----
    void LeesInst()
    {
        try
        {
            if (File.Exists(instPad)) Inst = Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(instPad));
        }
        catch (Exception e)
        {
            Log.Schrijf("Instellingen onleesbaar, oude bewaard: " + e.Message);
            try { File.Copy(instPad, instPad + ".kapot", true); } catch { }
        }
    }

    void BewaarInst()
    {
        if (bewaarTel == null)
        {
            bewaarTel = new System.Windows.Forms.Timer { Interval = 400 };
            bewaarTel.Tick += (s, e) =>
            {
                bewaarTel.Stop();
                try
                {
                    string t = instPad + ".nieuw";
                    File.WriteAllText(t, Js.Serialize(Inst));
                    if (File.Exists(instPad)) File.Replace(t, instPad, instPad + ".vorige"); else File.Move(t, instPad);
                }
                catch (Exception x)
                {
                    Log.Schrijf("Bewaren: " + x.Message);
                }
            };
        }
        bewaarTel.Stop();
        bewaarTel.Start();
    }

    public object Alg(string naam)
    {
        try
        {
            var a = Inst != null && Inst.ContainsKey("algemeen")
                ? Inst["algemeen"] as Dictionary<string, object>
                : null;
            return a != null && a.ContainsKey(naam) ? a[naam] : null;
        }
        catch
        {
            return null;
        }
    }

    // ---- Berichten ----
    public IEnumerable<Venster> Vensters
    {
        get
        {
            if (Home != null)
                yield return Home;
            if (Philips != null)
                yield return Philips;
        }
    }

    public void Stuur(string t, object wat) { StuurTekst(t, Js.Serialize(wat)); }

    public void StuurTekst(string t, string j)
    {
        lock (laatste) laatste[t] = j;
        foreach (var v in Vensters.ToArray()) v.Post(j);
    }

    public void Meld(string tekst)
    {
        string j = Js.Serialize(new { t = "melding", tekst });
        foreach (var v in Vensters.ToArray())
            if (v.Zichtbaar) v.Post(j);
    }

    public bool IetsZichtbaar { get { return Vensters.Any(v => v.Zichtbaar); } }

    static string S(Dictionary<string, object> m, string k)
    {
        object o;
        return m.TryGetValue(k, out o) && o != null ? o.ToString() : "";
    }

    static double D(Dictionary<string, object> m, string k)
    {
        object o;
        return m.TryGetValue(k, out o) && o != null
            ? Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture)
            : 0;
    }

    static bool Heeft(Dictionary<string, object> m, string k)
    {
        object o;
        return m.TryGetValue(k, out o) && o != null;
    }

    static bool B(Dictionary<string, object> m, string k)
    {
        object o;
        return m.TryGetValue(k, out o) && o is bool && (bool)o;
    }

    public void Bericht(Venster v, string json)
    {
        var m = Js.Deserialize<Dictionary<string, object>>(json);
        switch (S(m, "t"))
        {
            case "klaar":
                v.StuurGeheugen();
                v.Randen();
                v.Post(Js.Serialize(new
                {
                    t = "begin",
                    inst = Inst,
                    mappen = Progs.Mappen(),
                    autostart = Opstart.Aan,
                    pijl = Muispijl.Aan,
                    files = Programmas.Files != null,
                    browser = Programmas.Browser,
                    randen = v.Rand,
                    achter = v.Achter,
                    win11 = N.Win11
                }));
                lock (laatste)
                    foreach (var j in laatste.Values) v.Post(j);
                if (v == Home && Bureau) v.Post(STAND_BUREAU);
                Beeld.Vers();
                v.Klaar = true;
                Hd.Vraag("lees", "", 0, true);
                if (v == Home && Inlog && !begonnen) Begonnen();
                break;
            case "bewaar":
                Inst = m["inst"] as Dictionary<string, object>;
                BewaarInst();
                foreach (var a in Vensters) a.Herschaal();
                {
                    string j = Js.Serialize(new { t = "instellingen", inst = Inst });
                    foreach (var a in Vensters)
                        if (a != v) a.Post(j);
                }
                if (tel != null && !Los)
                {
                    ZetVak();
                    ZetRond();
                }
                break;
            case "open":
                inlogTot = 0;
                Progs.Open(S(m, "soort"), S(m, "doel"), Ctl.NetGebruikt);
                break;
            case "stand":
                Wissel();
                break;
            case "muziek":
                Muz.Doe(S(m, "id"), S(m, "wat"), D(m, "waarde"));
                break;
            case "helder":
                if (!Heeft(m, "waarde")) break;
                if (B(m, "klaar"))
                    Log.Schrijf("Helderheid "
                        + S(m, "scherm")
                        + " op "
                        + (int)Math.Round(D(m, "waarde"))
                        + " gezet vanaf "
                        + v.Soort);
                Sch.Zet(S(m, "scherm"), (int)Math.Round(D(m, "waarde")));
                {
                    var w = new Dictionary<string, int>();
                    w[S(m, "scherm")] = (int)Math.Round(D(m, "waarde"));
                    string j = Js.Serialize(new { t = "schermen", waarden = w });
                    foreach (var a in Vensters)
                        if (a != v) a.Post(j);
                }
                break;
            case "hue":
                if (S(m, "wat") == "helder" && !Heeft(m, "waarde")) break;
                Lamp.Vraag(
                    S(m, "wat"),
                    S(m, "kamer"),
                    S(m, "scene"),
                    S(m, "wat") == "aan" || S(m, "wat") == "kijk" ? (B(m, "waarde") ? 1 : 0) : D(m, "waarde"),
                    v);
                break;
            case "bluetooth":
                Bt.Vraag(S(m, "wat"), S(m, "id"), B(m, "waarde"));
                break;
            case "mac":
                inlogTot = 0;
                Appel.Vraag(S(m, "wat"), S(m, "id"), B(m, "waarde"));
                break;
            case "windows":
                inlogTot = 0;
                Process.Start(new ProcessStartInfo(S(m, "wat") == "geluid"
                    ? "ms-settings:sound"
                    : "ms-settings:bluetooth") { UseShellExecute = true });
                break;
            case "iconen":
                Progs.Iconen(((ArrayList)m["ids"]).Cast<object>().Select(x => x.ToString()).ToArray(), v);
                break;
            case "kies":
                Kies(v, S(m, "wat"), S(m, "vraag"));
                break;
            case "plaats":
                Wr.ZoekPlaats(S(m, "zoek"), v);
                break;
            case "weer":
                Wr.Nu();
                break;
            case "energie":
                Energie(S(m, "wat"));
                break;
            case "autostart":
                Opstart.Zet(B(m, "waarde"));
                break;
            case "pijl":
                {
                    bool aan = B(m, "waarde");
                    ThreadPool.QueueUserWorkItem(_ => Muispijl.Zet(aan));
                }
                break;
            case "hdr":
                inlogTot = 0;
                Hd.Vraag(S(m, "wat"), S(m, "scherm"), D(m, "waarde"), B(m, "klaar"));
                break;
            case "geluid":
                inlogTot = 0;
                Ex.GeluidVraag(S(m, "wat"), S(m, "id"), B(m, "waarde"));
                break;
            case "delen":
                inlogTot = 0;
                Ex.Deel.Vraag(S(m, "wat"));
                break;
            case "snel":
                inlogTot = 0;
                Ex.Snel(S(m, "wat"));
                break;
            case "opschonen":
                inlogTot = 0;
                Ex.Opschonen(S(m, "wat"), S(m, "id"));
                break;
            case "hz":
                Sch.Hz(S(m, "scherm"), S(m, "wat"));
                break;
            case "draai":
                if (!Los) Sch.Draai("philips", S(m, "wat"));
                break;
            case "app":
                if (S(m, "wat") == "herstart") Herstart(); else if (S(m, "wat") == "stop") Stop();
                break;
            case "log":
                Log.Schrijf("[" + v.Soort + "] " + S(m, "tekst"));
                break;
        }
    }

    void Energie(string w)
    {
        Log.Schrijf("Energie: " + w);
        if (w == "slaap")
            Later(600, () => N.SetSuspendState(false, false, false));
        else if (w == "opnieuw" || w == "uit")
            Process.Start(new ProcessStartInfo(
                "shutdown.exe",
                w == "uit" ? "/s /t 0" : "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
    }

    void Kies(Venster v, string wat, string vraag)
    {
        string pad = null;
        try
        {
            pad = Kiezer.Toon(v.Handle, wat == "map");
        }
        catch (Exception e)
        {
            Log.Schrijf("Kiezen: " + e.Message);
        }
        string naam = null, beeld = null;
        if (pad != null)
        {
            naam = wat == "map" ? new DirectoryInfo(pad).Name : Path.GetFileNameWithoutExtension(pad);
            if (naam.EndsWith(":\\")) naam = naam[0] + "-schijf";
            if (wat != "map") beeld = Progs.IcoonUrl(pad, false);
        }
        v.Post(Js.Serialize(new { t = "gekozen", vraag, pad, naam, beeld }));
    }

    // ---- Welke vensters staan ervoor? ----
    public bool Altijd;
    int afgedektHome, afgedektPhilips;
    public IntPtr LaatsteApp;

    static readonly HashSet<string> BUREAU = new HashSet<string>
    {
        "WorkerW",
        "Progman",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd"
    };

    public bool IsEigen(IntPtr h)
    {
        return h != IntPtr.Zero && ((Home != null && h == Home.Greep) || (Philips != null && h == Philips.Greep));
    }

    public bool IsBureau(IntPtr h) { return h == IntPtr.Zero || IsEigen(h) || BUREAU.Contains(N.Klasse(h)); }

    bool Ja(string n)
    {
        var w = Alg(n);
        return w is bool && (bool)w;
    }

    void Kijk()
    {
        try
        {
            if (!Los && Ja("taakbalkWeg")) Taakbalk.Verberg();
            if (inlogTot != 0) Let();
            Stand();
            Zicht(Home, ref afgedektHome);
            if (Philips != null && Philips.Aanwezig) Zicht(Philips, ref afgedektPhilips);
            BewaakLaag();
            BewaakPlek();
            foreach (var v in Vensters) v.Randen();
            if (!Los)
            {
                Kleur.Tik();
                TintRond();
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Kijk: " + e.Message);
        }
    }

    // Slapende schermen: niets tekenen en niets ophalen
    public bool SchermUit;

    public void SchermStand(bool aan)
    {
        if (SchermUit == !aan) return;
        SchermUit = !aan;
        Log.Schrijf(aan ? "Schermen wakker" : "Schermen slapen");
        if (aan && tel != null)
        {
            Kijk();
            Later(2500, () =>
            {
                if (!SchermUit)
                {
                    Sch.Lees();
                    Bt.Wek();
                }
            });
        }
    }

    void Zicht(Venster v, ref int teller)
    {
        bool weg = !Altijd && (SchermUit || v == Home && Bureau || Afgedekt(v));
        if (!weg)
        {
            teller = 0;
            if (!v.Zichtbaar)
            {
                v.ZetZicht(true);
                Beeld.Vers();
                Muz.Wek();
                Sys.Wek();
                Lamp.Wek();
                Progs.VersGames();
                Bt.Wek();
            }
        }
        else if (++teller > 3 && v.Zichtbaar) v.ZetZicht(false);
    }

    bool Afgedekt(Venster v)
    {
        bool uit = false;
        var r = v.Vlak;
        N.EnumWindows((h, l) =>
        {
            if (h == v.Handle) return false;
            if (!N.IsWindowVisible(h) || N.IsIconic(h)) return true;
            N.RECT q;
            N.GetWindowRect(h, out q);
            if (q.L > r.Left + 10 || q.T > r.Top + 44 || q.R < r.Right - 10 || q.B < r.Bottom - 60) return true;
            if (N.Verhuld(h)) return true;
            long ex = N.ExStijl(h);
            if ((ex & 0x20) != 0 || (ex & 0x80) != 0 && (ex & 0x80000) != 0) return true;
            if (BUREAU.Contains(N.Klasse(h)) || IsEigen(h)) return true;
            string p = ProcesNaam(h);
            if (p == "seelen-ui" || p == "rainmeter" || p == "textinputhost") return true;
            uit = true;
            v.DoorWie = p + " " + N.Klasse(h);
            return false;
        }, IntPtr.Zero);
        return uit;
    }

    readonly Dictionary<uint, KeyValuePair<string, long>> namen = new Dictionary<uint, KeyValuePair<string, long>>();

    public string ProcesNaam(IntPtr h)
    {
        uint p = N.Pid(h);
        long nu = Environment.TickCount;
        lock (namen)
        {
            KeyValuePair<string, long> k;
            if (namen.TryGetValue(p, out k) && nu - k.Value < 60000) return k.Key;
            string n = "";
            try
            {
                using (var q = Process.GetProcessById((int)p)) n = q.ProcessName.ToLowerInvariant();
            }
            catch { }
            if (namen.Count > 300) namen.Clear();
            namen[p] = new KeyValuePair<string, long>(n, nu);
            return n;
        }
    }

    void BewaakLaag()
    {
        foreach (var v in Vensters)
            if (v.Visible && !(v == Home && Bureau)) v.HoudBovenBureau();
    }

    void VoorgrondAnders(IntPtr h)
    {
        try
        {
            if (!IsBureau(h) && ProcesNaam(h) != "seelen-ui")
            {
                LaatsteApp = h;
                Ctl.Voorgrond(h);
            }
            else Ctl.Voorgrond(IntPtr.Zero);
            Stand();
            BewaakLaag();
        }
        catch { }
    }

    // ---- Big Picture of bureaublad ----
    // Op het grote scherm is het altijd een van de twee: het startscherm, of je gewone bureaublad met je vensters.
    // Nooit half over elkaar.
    // Gaat er een venster open, dan maakt het startscherm plaats. Is het laatste venster dicht, dan komt het terug,
    // behalve als je zelf voor het bureaublad koos.
    public volatile bool Bureau;
    bool gekozen, vooraanGezien, winDVanGroot, winDGekozen;
    int beurt;
    ulong leegSinds, negeerTot, overalSinds;
    readonly HashSet<IntPtr> negeer = new HashSet<IntPtr>();
    HashSet<IntPtr> overal = new HashSet<IntPtr>(), overalVorig = new HashSet<IntPtr>(), winDOpen;
    IntPtr appVenster;
    uint appPid;
    string appNaam = "";
    const string STAND_BUREAU = "{\"t\":\"stand\",\"bureau\":true}", STAND_GROOT = "{\"t\":\"stand\",\"bureau\":false}";

    // Vensters van Windows zelf (startmenu, zoeken, meldingen, schermafdruk, Alt+Tab) en lagen van hulpprogramma's zijn
    // geen open venster
    static readonly HashSet<string> HULP = new HashSet<string>
    {
        "seelen-ui",
        "rainmeter",
        "textinputhost",
        "startmenuexperiencehost",
        "searchapp",
        "searchui",
        "shellexperiencehost",
        "screenclippinghost",
        "lockapp",
        "nvidia overlay",
        "nvidia share",
        "searchhost",
        "shellhost",
        "widgets",
        "widgetboard"
    },
        HULPSOORT = new HashSet<string>
        {
            "Windows.UI.Core.CoreWindow",
            "MultitaskingViewFrame",
            "XamlExplorerHostIslandWindow",
            "TaskSwitcherWnd",
            "ForegroundStaging",
            "ControlCenterWindow",
            "WindowsDashboard",
            "TopLevelWindowForOverflowXamlIsland"
        };

    // Gewone vensters die openstaan, van voor naar achter: op het scherm van dit venster, of (zonder venster) op alle
    // schermen
    List<IntPtr> Open(Venster v)
    {
        var l = new List<IntPtr>();
        if (v != null && !v.IsHandleCreated) return l;
        IntPtr m = v == null ? IntPtr.Zero : N.MonitorFromWindow(v.Handle, 2);
        N.EnumWindows((h, x) =>
        {
            if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.GetWindow(h, 4) != IntPtr.Zero || IsBureau(h)) return true;
            long ex = N.ExStijl(h);
            bool knop = (ex & 0x40000) != 0;
            if ((ex & 0xA0) != 0 || (ex & 0x8000000) != 0 && !knop || (N.Stijl(h) & 0x20000) == 0 && !knop && !IsVol(h))
                return true; // hulpvensters en doorklikbare lagen tellen niet
            N.RECT r;
            N.GetWindowRect(h, out r);
            var o = Rectangle.FromLTRB(r.L, r.T, Math.Max(r.L, r.R), Math.Max(r.T, r.B));
            if (v != null)
            {
                if (N.MonitorFromWindow(h, 2) != m) return true;
                o.Intersect(v.Vlak);
            }
            if (o.Width < 120 || o.Height < 80 || (ex & 8) != 0 && o.Width * o.Height < 600000 || N.Verhuld(h))
                // een klein venster dat altijd voor blijft, zoals een zwevende video, mag boven het startscherm zweven
                return true;
            if (!HULPSOORT.Contains(N.Klasse(h)) && !HULP.Contains(ProcesNaam(h))) l.Add(h);
            return true;
        }, IntPtr.Zero);
        return l;
    }

    public bool VensterOp(Venster v) { return Open(v).Any(h => v != Home || !negeer.Contains(h)); }

    // Windows+D, of de bureaublad-knop in het dock: Windows schuift het bureaublad dan over alle gewone vensters heen,
    // dus ook over ons eigen onzichtbare venster
    public bool BureauVooraan()
    {
        bool ja = false;
        if (opdr != null)
            N.EnumWindows((h, l) =>
            {
                if (h == opdr.Handle) return false;
                if (!N.IsWindowVisible(h)) return true;
                string k = N.Klasse(h);
                ja = k == "WorkerW" || k == "Progman";
                return !ja;
            }, IntPtr.Zero);
        return ja;
    }

    void Stand()
    {
        if (stopt || Home == null || Home.Ctl == null) return;
        if (Altijd)
        {
            NaarGroot();
            return;
        }
        ulong nu = N.GetTickCount64();
        var vg = N.GetForegroundWindow();
        string kl = N.Klasse(vg);
        // Windows+D en de bureaublad-knop in het dock werken heen en terug: onthoud wat er openstond, dan is te zien of
        // alles weer terug is
        bool vooraan = BureauVooraan() && (vooraanGezien || kl == "WorkerW" || kl == "Progman");
        if (vooraan && !vooraanGezien && inlogTot != 0 && !Zelf(nu))
        {
            vooraan = false;
            Rechtzetten(nu);
        }
        if (vooraan != vooraanGezien)
        {
            vooraanGezien = vooraan;
            if (!vooraan)
                Later(160, WinDTerug);
            else
            {
                winDOpen = new HashSet<IntPtr>(nu - overalSinds < 400 ? overalVorig : overal);
                winDVanGroot = !Bureau;
                winDGekozen = gekozen;
                NaarBureau(true, IntPtr.Zero);
            }
        }
        if (!vooraan)
        {
            var alles = new HashSet<IntPtr>(Open(null));
            if (!alles.SetEquals(overal))
            {
                if (nu - overalSinds > 400) overalVorig = overal;
                overal = alles;
                overalSinds = nu;
            }
        }
        var open = Open(Home);
        negeer.RemoveWhere(h => !open.Contains(h) || h == vg && nu > negeerTot);
        open.RemoveAll(negeer.Contains);
        if (open.Count > 0 && !Bureau && Vanzelf(nu))
        {
            foreach (var h in open.Where(geprobeerd.Add).ToList())
            {
                negeer.Add(h);
                negeerTot = nu + 1500;
                N.ShowWindowAsync(h, 7);
                Log.Schrijf("Ging vanzelf open, staat nu in het dock: " + ProcesNaam(h));
            }
            open.RemoveAll(negeer.Contains);
        }
        if (open.Count > 0 && !Bureau) NaarBureau(false, open[0]);
        if (open.Count > 0)
        {
            leegSinds = 0;
            if (appVenster != open[0])
            {
                appVenster = open[0];
                appPid = N.Pid(appVenster);
                appNaam = ProcesNaam(appVenster);
            }
        }
        else if (Bureau && !gekozen)
        {
            if (leegSinds == 0)
            {
                leegSinds = nu;
                Later(470, Stand);
            }
            else if (nu - leegSinds > (Snel() ? 440u : 1300u)) NaarGroot();
        }
    }

    // Vlak na het inloggen openen sommige programma's uit zichzelf een venster. Daar wijkt Big Picture niet voor: zo'n
    // venster gaat naar het dock.
    // Open je zelf iets, via een tegel, het dock of het startmenu, dan komt dat wel gewoon naar voren.
    public bool Inlog;
    bool begonnen;
    ulong inlogTot, daad;
    readonly HashSet<IntPtr> geprobeerd = new HashSet<IntPtr>();

    bool Vanzelf(ulong nu)
    {
        if (inlogTot != 0 && nu > inlogTot) inlogTot = 0;
        return inlogTot != 0 && nu - daad > 15000;
    }

    // Windows bouwt zijn bureaublad dan ook nog op en kan het vanzelf naar voren halen. Alleen met Windows+D of de knop
    // in het dock ga je er zelf heen.
    ulong toets, recht, focus;
    int focusKeer;
    static bool Neer(int k) { return ((int)N.GetAsyncKeyState(k) & 0x8001) != 0; }

    bool Win()
    {
        bool d = Neer(0x44), l = Neer(0x5B), r = Neer(0x5C);
        return d || l || r;
    }

    bool Zelf(ulong nu) { return Win() || nu - toets < 1200 || nu - daad < 1500; }

    void Rechtzetten(ulong nu)
    {
        if (nu - recht < 2500) return;
        recht = nu;
        Log.Schrijf("Het bureaublad kwam vanzelf naar voren; Big Picture blijft staan");
        var t = Tikje();
        Later(120, () =>
        {
            if (!Bureau) Home.NaarVoren();
            if (t != null) t.Dispose();
            BewaakLaag();
        });
    }

    void Let()
    {
        ulong nu = N.GetTickCount64();
        if (Win()) toets = nu;
        if (begonnen && !Bureau && nu - focus > 1500 && focusKeer < 12)
        {
            var vg = N.GetForegroundWindow();
            string kl = N.Klasse(vg);
            if (vg == IntPtr.Zero || kl == "Progman" || kl == "WorkerW" || kl == "Shell_TrayWnd")
            {
                focus = nu;
                focusKeer++;
                Home.NaarVoren();
            }
        } // zodat pijltjes en Enter meteen werken
        if (!Bureau) Pictogrammen(false);
        var i = new N.INVOER { cb = 8 };
        if (!N.GetLastInputInfo(ref i) || unchecked((uint)Environment.TickCount - i.tijd) > 700) return;
        N.POINT p;
        N.GetCursorPos(out p);
        var m = N.GetAncestor(N.WindowFromPoint(p), 2);
        if (HULPSOORT.Contains(N.Klasse(N.GetForegroundWindow()))
            || m != IntPtr.Zero && !IsBureau(m) && (HULPSOORT.Contains(N.Klasse(m)) || HULP.Contains(ProcesNaam(m))))
            daad = N.GetTickCount64();
    }

    // Het startscherm staat er: nu pas Wallpaper Engine, zodat die het inloggen niet ophoudt
    void Begonnen()
    {
        begonnen = true;
        Log.Schrijf("Big Picture staat er, " + Opstart.NaInloggen() + " na het inloggen");
        Later(9000, Opstart.Straks);
        if (!Bureau) Home.NaarVoren();
    }

    void WinDTerug()
    {
        if (vooraanGezien || winDOpen == null) return;
        winDOpen.RemoveWhere(h => !N.IsWindow(h));
        bool zelfde = winDOpen.SetEquals(Open(null));
        winDOpen = null;
        if (!zelfde) return;
        gekozen = winDGekozen;
        if (winDVanGroot) NaarGroot();
    }

    // Een programma dat zelf nog draait, laat soms eerst een klein venster zien en dan pas het echte. Dan even wachten,
    // anders flitst het startscherm ertussendoor.
    bool Snel()
    {
        if (N.IsWindow(appVenster) || appNaam == "explorer" || appNaam == "files") return true;
        try
        {
            using (Process.GetProcessById((int)appPid)) return false;
        }
        catch
        {
            return true;
        }
    }

    public void VensterAnders()
    {
        if (tel == null) return;
        Action f = () =>
        {
            try
            {
                Stand();
                BewaakLaag();
            }
            catch { }
        };
        f();
        Later(70, f);
    }

    void NaarBureau(bool zelf, IntPtr venster)
    {
        gekozen |= zelf;
        leegSinds = 0;
        if (Bureau) return;
        Bureau = true;
        int nr = ++beurt;
        Log.Schrijf("Naar bureaublad" + (venster == IntPtr.Zero ? "" : " voor " + ProcesNaam(venster)));
        Home.Zakken();
        Home.Post(STAND_BUREAU);
        Pictogrammen(true);
        var vg = N.GetForegroundWindow();
        if (venster != IntPtr.Zero ? IsEigen(vg) : vg == Home.Greep)
        {
            Invoer.Leeg();
            N.SetForegroundWindow(venster != IntPtr.Zero ? venster : N.GetShellWindow());
        } // wat je opent, hoort ook echt vooraan te staan
        Later(280, () =>
        {
            if (Bureau && nr == beurt) Home.ZetWeg(true);
        });
    }

    void NaarGroot()
    {
        gekozen = false;
        leegSinds = 0;
        winDOpen = null;
        if (!Bureau) return;
        Bureau = false;
        beurt++;
        Log.Schrijf("Naar Big Picture");
        Pictogrammen(false);
        Home.ZetWeg(false);
        Zicht(Home, ref afgedektHome);
        Home.Post(STAND_GROOT);
    }

    // Na Windows+D denkt Windows nog dat je naar het bureaublad kijkt, en dan doet de volgende keer niets. Een
    // onzichtbaar venstertje dat even actief wordt, zet dat recht; je andere vensters blijven weggeklapt.
    Form Tikje()
    {
        if (!BureauVooraan()) return null;
        var g = Home.Vlak;
        var f = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Location = g.Location,
            Opacity = 0
        };
        f.Size = new Size(1, 1);
        Invoer.Leeg();
        f.Show();
        N.SetForegroundWindow(f.Handle);
        return f;
    }

    public void Wissel()
    {
        if (Bureau)
        {
            Thuis();
            return;
        }
        TerugNaarApp();
        NaarBureau(true, IntPtr.Zero);
    }

    public string StandTekst()
    {
        return "stand: "
            + (Bureau ? "bureaublad" : "big picture")
            + (gekozen ? " (zelf gekozen)" : "")
            + ", bureaublad vooraan="
            + BureauVooraan()
            + ", vensters op het grote scherm: "
            + string.Join(", ", Open(Home).Select(h => ProcesNaam(h) + (negeer.Contains(h) ? " (telt niet)" : "")));
    }

    // Heb je pictogrammen op je bureaublad staan, dan horen die niet door het startscherm heen te schijnen. Heb je ze
    // zelf in Windows verborgen, dan blijft dat zo.
    static void Pictogrammen(bool tonen)
    {
        if (Los) return;
        IntPtr l = IntPtr.Zero;
        N.EnumWindows((h, x) =>
        {
            string k = N.Klasse(h);
            if (k != "WorkerW" && k != "Progman") return true;
            var d = N.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (d == IntPtr.Zero) return true;
            l = N.FindWindowEx(d, IntPtr.Zero, "SysListView32", null);
            return false;
        }, IntPtr.Zero);
        if (l == IntPtr.Zero || N.IsWindowVisible(l) == tonen) return;
        object v = Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "HideIcons",
            0);
        if (tonen && v is int && (int)v != 0) return;
        N.ShowWindowAsync(l, tonen ? 5 : 0);
    }

    // ---- Huis-knop: vensters op het grote scherm wegklappen, en weer terug ----
    readonly List<IntPtr> weggeklapt = new List<IntPtr>();
    IntPtr laatstActief;

    public void Thuis()
    {
        var open = Open(Home);
        negeer.Clear();
        negeer.UnionWith(open);
        negeerTot = N.GetTickCount64() + 1500; // een venster dat niet weg wil, mag je niet tegenhouden
        if (open.Count > 0)
        {
            weggeklapt.Clear();
            weggeklapt.AddRange(open);
            var vg = N.GetForegroundWindow();
            laatstActief = open.Contains(vg) ? vg : open[0];
            foreach (var h in open) N.ShowWindowAsync(h, 6);
        }
        NaarGroot();
        var tikje = Tikje();
        Later(open.Count > 0 || tikje != null ? 120 : 1, () =>
        {
            Home.NaarVoren();
            if (tikje != null) tikje.Dispose();
            Home.ZetZicht(true);
            BewaakLaag();
            if (open.Count > 0) Beeld.Vers();
            Home.Post("{\"t\":\"knop\",\"k\":\"thuis\",\"soort\":\"" + Ctl.Soort + "\"}");
        });
    }

    public bool TerugNaarApp()
    {
        var l = weggeklapt.Where(h => N.IsWindow(h) && N.IsIconic(h)).ToList();
        weggeklapt.Clear();
        negeer.Clear();
        if (l.Count == 0) return false;
        l.Reverse();
        foreach (var h in l) N.ShowWindow(h, 9);
        Invoer.Leeg();
        N.SetForegroundWindow(l.Contains(laatstActief) ? laatstActief : l[l.Count - 1]);
        Stand();
        return true;
    }

    public bool IsVol(IntPtr h)
    {
        N.RECT r;
        N.GetWindowRect(h, out r);
        var i = new N.MONITORINFO { cb = 40 };
        N.GetMonitorInfo(N.MonitorFromWindow(h, 2), ref i);
        return r.L <= i.vlak.L && r.T <= i.vlak.T && r.R >= i.vlak.R && r.B >= i.vlak.B;
    }

    bool stopt;

    public void Stop()
    {
        stopt = true;
        if (tel != null) tel.Stop();
        Log.Schrijf("Gestopt");
        Rond.Zet(false);
        Appel.Klaar();
        Pictogrammen(true);
        if (!Los) Taakbalk.Toon();
        foreach (var v in Vensters.ToArray()) v.Sluit();
        Application.Exit();
    }
}

// Opdrachten aan het draaiende programma (bijvoorbeeld --stop)
class Opdrachten : NativeWindow
{
    readonly Kern k;
    [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, uint vlag);

    public Opdrachten(Kern kern)
    {
        k = kern;
        CreateHandle(new CreateParams { Caption = Programma.OPDRACHT });
        var g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        RegisterPowerSettingNotification(Handle, ref g, 0);
    }

    // Windows meldt het als er een gewoon venster opengaat, sluit of naar voren komt
    static readonly int SCHIL = N.RegisterWindowMessage("SHELLHOOK");

    public void LuisterNaarVensters()
    {
        if (!N.RegisterShellHookWindow(Handle))
            Log.Schrijf("Meldingen over vensters lukken niet; er wordt twee keer per seconde gekeken");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == SCHIL)
        {
            int w = (int)m.WParam.ToInt64() & 0x7FFF;
            if (w == 1 || w == 2 || w == 4) k.VensterAnders();
            return;
        }
        if (m.Msg == 0x4A)
        {
            var c = (N.COPYDATA)Marshal.PtrToStructure(m.LParam, typeof(N.COPYDATA));
            if (c.soort == new IntPtr(77))
            {
                var t = Marshal.PtrToStringUni(c.data).Split('\u0001');
                Kern.Ui.Post(_ => Doe(t), null);
                m.Result = new IntPtr(1);
                return;
            }
        }
        // Windows meldt: schermen uit of aan
        if (m.Msg == 0x218 && m.WParam == new IntPtr(0x8013)) k.SchermStand(Marshal.ReadInt32(m.LParam, 20) != 0);
        base.WndProc(ref m);
    }

    async void Doe(string[] a)
    {
        try
        {
            switch (a[0])
            {
                case "--stop":
                    k.Stop();
                    break;
                case "--herlaad":
                    foreach (var v in k.Vensters) v.Web.Reload();
                    break;
                case "--thuis":
                    k.Thuis();
                    break;
                case "--wizard":
                    {
                        bool ok;
                        using (var w = Wizard.Maak()) ok = w.ShowDialog() == DialogResult.OK;
                        if (ok) Kern.Herstart();
                        break;
                    }
                case "--wissel":
                    k.Wissel();
                    break;
                case "--autostart":
                    Opstart.Zet(a[1] == "aan");
                    break;
                case "--status":
                    File.WriteAllText(
                        a[1],
                        k.StandTekst() + "\r\n" + string.Join("\r\n", k.Vensters.Select(v => v.Status())));
                    break;
#if PROEF
                case "--pad":
                    k.Ctl.Proef(a[1], a.Skip(2).ToArray());
                    break;
                case "--altijd":
                    k.Altijd = a[1] == "aan";
                    break;
                case "--bt":
                    k.Bt.Proef();
                    break;
                case "--mac":
                    if (a.Length > 2) k.Appel.Muis(int.Parse(a[1]), int.Parse(a[2])); else k.Appel.Proef();
                    break;
                case "--nep":
                    k.Nep(a.Length > 1 ? a[1] : null);
                    break;
                case "--pijlblad":
                    Muispijl.Blad(a[1]);
                    break;
                case "--kleur":
                    File.WriteAllText(a[1], WindowsKleur.Stand());
                    break;
                case "--foto":
                    await (a[1] == "home" ? k.Home : k.Philips).Foto(a[2]);
                    break;
                case "--reeks":
                    {
                        var v = a[1] == "home" ? k.Home : k.Philips;
                        foreach (ArrayList s in Kern.Js.Deserialize<ArrayList>(File.ReadAllText(a[2])))
                        {
                            if (s[0].ToString() == "wacht")
                            {
                                await Task.Delay(Convert.ToInt32(s[1]));
                                continue;
                            }
                            if (s[0].ToString() == "foto")
                            {
                                await v.Foto(s[1].ToString());
                                continue;
                            }
                            if (s[0].ToString() == "js")
                            {
                                File.AppendAllText(a[3], await v.Web.ExecuteScriptAsync(s[1].ToString()) + "\r\n");
                                continue;
                            }
                            await v.Web.CallDevToolsProtocolMethodAsync(s[0].ToString(), Kern.Js.Serialize(s[1]));
                        }
                        File.AppendAllText(a[3], "klaar\r\n");
                        break;
                    }
                case "--knop":
                    k.Home.Post("{\"t\":\"knop\",\"k\":\"" + a[1] + "\",\"soort\":\"ps\"}");
                    break;
                case "--js":
                    {
                        var v = a[1] == "home" ? k.Home : k.Philips;
                        File.WriteAllText(a[3], await v.Web.ExecuteScriptAsync(File.ReadAllText(a[2])));
                        break;
                    }
#endif
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Opdracht: " + e.Message);
        }
        await Task.FromResult(0);
    }
}

// Het gewone Windows-venster om een map of bestand te kiezen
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

    public static string Toon(IntPtr h, bool map)
    {
        var d = (IDialoog)new DialoogC();
        try
        {
            uint o;
            d.GetOptions(out o);
            d.SetOptions(o | (map ? 0x20u : 0x1000u) | 0x40);
            d.SetTitle(map ? "Kies een map" : "Kies een bestand");
            if (d.Show(h) != 0) return null;
            IItem i;
            d.GetResult(out i);
            string p;
            i.GetDisplayName(0x80058000, out p);
            return p;
        }
        finally
        {
            Marshal.ReleaseComObject(d);
        }
    }
}
