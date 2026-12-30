using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

// De DIXOS-wizard: eerst rustig Windows instellen, dan per onderdeel kiezen wat je wel en niet wilt.
// Alles is later opnieuw te kiezen (DixOS.exe --wizard, of via het menu op het tweede scherm).
static class Wizard
{
    public static string Vlag { get { return Path.Combine(Kern.Gegevens, "wizard.txt"); } }
    static string Inst { get { return Path.Combine(Kern.Gegevens, "instellingen.json"); } }
    static string Vooraf { get { return Path.Combine(Kern.Gegevens, "wizard-vooraf.json"); } }

    static readonly Color DONKER = Color.FromArgb(13, 15, 23),
        KAART = Color.FromArgb(26, 30, 43),
        TURKOOIS = Color.FromArgb(79, 227, 224),
        PAARS = Color.FromArgb(154, 107, 255),
        GRIJS = Color.FromArgb(165, 172, 190);

    // ---- Na het opstarten: een klein kaartje, verder blijft DIXOS overal van af ----
    // true = wizard afgerond, DIXOS mag gewoon starten
    public static bool Wacht()
    {
        bool klaar = false;
        Taal.Lees(Kern.Gegevens);
        var f = Venster(460, 230);
        var s = Screen.PrimaryScreen.WorkingArea;
        f.StartPosition = FormStartPosition.Manual;
        Tekst(f, Taal.T("DIXOS wacht even", "DIXOS is waiting"), 24, 18, 420, 16, Color.White, true);
        Tekst(
            f,
            Taal.T(
                "Stel eerst rustig Windows 11 in. Ik verander nu niets.\nKlaar? "
                    + "Start dan de wizard en kies wat je wilt.",
                "Set up Windows 11 first. I am not changing anything yet.\nDone? "
                    + "Then start the wizard and pick what you want."),
            24,
            58,
            420,
            10,
            GRIJS,
            false);
        var start = Knop(f, Taal.T("Start de wizard", "Start the wizard"), 24, 150, 200, true);
        var later = Knop(f, Taal.T("Later", "Later"), 236, 150, 110, false);
        later.Click += (a, b) => f.Close();
        start.Click += (a, b) =>
        {
            f.Hide();
            using (var w = Maak()) klaar = w.ShowDialog() == DialogResult.OK;
            if (klaar) f.Close(); else f.Show();
        };
        // De Mac-balk hoort bij de vraag of je hem wilt; tot die tijd zit hij niet in de weg
        var stil = new Timer { Interval = 2000 };
        stil.Tick += (a, b) => Sluit("seelen-ui");
        stil.Start();
        f.Scale(new SizeF(Schaal, Schaal));
        f.Location = new Point(s.Right - f.Width - 24, s.Bottom - f.Height - 24);
        Application.Run(f);
        stil.Dispose();
        return klaar;
    }

    // ---- De vragenlijst ----
    class Vraag
    {
        public string id, titel, uitleg;
        public bool aan;
        public CheckBox vak;
    }

    public static Form Maak()
    {
        Taal.Lees(Kern.Gegevens);
        var f = Venster(760, Math.Min(900, (int)(Screen.PrimaryScreen.WorkingArea.Height / Schaal) - 60));
        Vul(f, new Dictionary<string, bool>());
        return f;
    }

    // Alles in het venster, in de gekozen taal; "gekozen" zijn de vinkjes van voor het wisselen
    static void Vul(Form f, Dictionary<string, bool> gekozen)
    {
        var inst = Lees();
        var alg = Vak(inst, "algemeen");
        Func<string, bool, bool> a = (n, d) =>
        {
            object o;
            return alg.TryGetValue(n, out o) && o is bool ? (bool)o : d;
        };
        var na = alg.ContainsKey("naStart")
            ? ((IEnumerable)alg["naStart"]).Cast<object>().Select(x => x.ToString()).ToList()
            : new List<string>();
        var blokken = Blokken(inst);
        var snel = blokken.FirstOrDefault(b => (b["id"] as string) == "snel");
        bool eerste = !File.Exists(Vooraf), mac = HeeftBalk;
        var groepen = new[]
        {
            Tuple.Create(Taal.T("Schermen", "Screens"), new[]
            {
                V(
                    "groot",
                    Taal.T("Big Picture op je grote scherm", "Big Picture on your main monitor"),
                    Taal.T("Het console-achtige startscherm. Uit: je begint op je bureaublad.", "The console-style home screen. Off: you start on your desktop."),
                    !a("startBureau", false)),
                V(
                    "paneel",
                    Taal.T("Dashboard op je tweede scherm", "Dashboard on your second monitor"),
                    Taal.T("Weer, apps, muziek, geluid en schijven.", "Weather, apps, music, sound and drives."),
                    a("paneel", true)),
                V(
                    "snel",
                    Taal.T("Snelknoppen op het dashboard", "Quick buttons on the dashboard"),
                    Taal.T("Geluid, Delen, WhatsApp, Revolut en Mullvad.", "Sound, Share, WhatsApp, Revolut and Mullvad."),
                    snel == null || !(snel.ContainsKey("uit") && snel["uit"] is bool && (bool)snel["uit"]))
            }),
            Tuple.Create(Taal.T("Mac-gevoel", "Mac feel"), new[]
            {
                V(
                    "rond",
                    Taal.T("Rood, geel en groen op je vensters", "Red, yellow and green on your windows"),
                    Taal.T("Ronde vensters met een Mac-titelbalk, ook in de Verkenner.", "Rounded windows with a Mac title bar, in Explorer too."),
                    a("rond", true)),
                V("balk", Taal.T("Mac-balk en dock (Seelen)", "Mac menu bar and dock (Seelen)"), Taal.T("De balk bovenin en het dock onderin.", "The bar at the top and the dock at the bottom."), true),
                V(
                    "taakbalk",
                    Taal.T("Windows-taakbalk helemaal verbergen", "Hide the Windows taskbar completely"),
                    Taal.T("De Windows-toets blijft gewoon werken.", "The Windows key keeps working."),
                    a("taakbalkWeg", mac)),
                V(
                    "snap",
                    Taal.T("Windows-vensterindeling uit", "Turn off Windows snap layouts"),
                    Taal.T("Het vakjesmenu dat bij de bovenrand opduikt.", "The grid menu that pops up at the top edge."),
                    eerste || Reg(ADV, "EnableSnapBar", 1) == 0),
                V(
                    "files",
                    Taal.T("Mappen openen in Files (Finder)", "Open folders in Files (Finder)"),
                    Taal.T("Anders openen ze in de Verkenner van Windows.", "Otherwise they open in Windows Explorer."),
                    a("files", true)),
                V(
                    "kleur",
                    Taal.T("Windows kleurt mee met je achtergrond", "Windows colours follow your wallpaper"),
                    Taal.T("Knoppen, selecties en dock.", "Buttons, selections and dock."),
                    a("winkleur", false)),
                V(
                    "foto",
                    Taal.T("DIXOS-profielfoto kiezen", "Pick the DIXOS profile picture"),
                    Taal.T("Opent de accountpagina en de foto: kies hem daar bij Bestanden bladeren.", "Opens your account page and the picture: choose it there with Browse files."),
                    eerste)
            }),
            Tuple.Create(Taal.T("Opstarten en gedrag", "Startup and behaviour"), new[]
            {
                V("auto", Taal.T("DIXOS start bij het inloggen", "DIXOS starts when you sign in"), Taal.T("Het enige dat vanzelf meestart.", "The only thing that starts by itself."), Opstart.Aan),
                V(
                    "wallpaper",
                    Taal.T("Wallpaper Engine erna starten", "Start Wallpaper Engine afterwards"),
                    Taal.T("Start pas als je startscherm er al staat.", "Starts once your home screen is already there."),
                    na.Contains("WallpaperEngine")),
                V(
                    "quicklook",
                    Taal.T("QuickLook erna starten", "Start QuickLook afterwards"),
                    Taal.T("Spatiebalk om een bestand te bekijken, zoals op een Mac.", "Space bar to preview a file, like on a Mac."),
                    na.Contains("QuickLook")),
                V(
                    "samen",
                    Taal.T("Helderheid van beide schermen samen", "One brightness for both screens"),
                    Taal.T("Uit: elk scherm heeft zijn eigen schuif.", "Off: each screen has its own slider."),
                    a("samen", false)),
                V(
                    "geluid",
                    Taal.T("Geluid vast op je huidige apparaat", "Keep sound on your current device"),
                    Taal.T("Een controller die aangaat neemt het niet over.", "A controller turning on will not take over."),
                    Geluid.Vast != null || File.Exists(GeluidPad) && File.ReadAllText(GeluidPad).Trim() != ""),
                V(
                    "nazeur",
                    Taal.T("Geen 'rond het instellen af'-schermen van Windows", "No 'finish setting up' screens from Windows"),
                    Taal.T("Windows vraagt er dan niet steeds opnieuw om.", "Windows will stop asking again and again."),
                    eerste || Reg(ENGAGE, "ScoobeSystemSettingEnabled", 1) == 0)
            })
        };

        // Wat er op deze pc niet is, wordt niet gevraagd
        var weg = new List<string>();
        if (!mac) weg.Add("balk");
        if (Programmas.Files == null) weg.Add("files");
        if (!StartRegel("WallpaperEngine")) weg.Add("wallpaper");
        if (!StartRegel("QuickLook")) weg.Add("quicklook");
        if (Screen.AllScreens.Length < 2)
        {
            weg.Add("paneel");
            weg.Add("snel");
            weg.Add("samen");
        }
        var vel = new Panel { Size = new Size(760, (int)Math.Round(f.ClientSize.Height / (f.Controls.Count > 0 ? Schaal : 1))), BackColor = DONKER };
        Tekst(vel, "DIX", 28, 16, 90, 24, Color.White, true);
        Tekst(vel, "OS", 94, 16, 80, 24, TURKOOIS, true);
        Tekst(vel, Taal.T("Vink aan wat je wilt. Alles kun je later weer veranderen.", "Tick what you want. You can change everything later."), 30, 68, 700, 10, GRIJS, false);
        var lijst = new Panel
        {
            Location = new Point(16, 100),
            Size = new Size(728, vel.Height - 176),
            AutoScroll = true,
            BackColor = DONKER
        };
        vel.Controls.Add(lijst);
        int y = 0;
        foreach (var g in groepen)
        {
            Tekst(lijst, g.Item1, 12, y + 8, 600, 12, PAARS, true);
            y += 40;
            foreach (var v in g.Item2.Where(x => !weg.Contains(x.id)))
            {
                var k = new Panel { Location = new Point(12, y), Size = new Size(682, 56), BackColor = KAART };
                v.vak = new CheckBox
                {
                    Checked = gekozen.ContainsKey(v.id) ? gekozen[v.id] : v.aan,
                    Text = v.titel,
                    Location = new Point(14, 6),
                    AutoSize = true,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI Semibold", 10.5f)
                };
                k.Controls.Add(v.vak);
                Tekst(k, v.uitleg, 33, 31, 640, 8.75f, GRIJS, false);
                lijst.Controls.Add(k);
                y += 62;
            }
        }
        var zet = Knop(vel, Taal.T("Zo installeren", "Install like this"), 28, vel.Height - 62, 200, true);
        var stop = Knop(vel, Taal.T("Annuleren", "Cancel"), 240, vel.Height - 62, 120, false);
        var terug = Knop(vel, Taal.T("Windows terugzetten", "Restore Windows"), vel.Width - 228, vel.Height - 62, 200, false);
        terug.Enabled = !eerste;
        stop.Click += (s, e) =>
        {
            f.DialogResult = DialogResult.Cancel;
            f.Close();
        };
        terug.Click += (s, e) =>
        {
            Terug();
            MessageBox.Show(f, Taal.T("De Windows-instellingen die de wizard veranderde staan weer zoals eerst.", "The Windows settings changed by the wizard are back to how they were."), "DIXOS");
        };
        zet.Click += (s, e) =>
        {
            zet.Enabled = false;
            try
            {
                Pas(groepen.SelectMany(g => g.Item2).ToDictionary(
                    v => v.id,
                    v => v.vak != null ? v.vak.Checked : v.aan));
                f.DialogResult = DialogResult.OK;
                f.Close();
            }
            catch (Exception x)
            {
                Log.Schrijf("Wizard: " + x);
                MessageBox.Show(f, Taal.T("Dit lukte niet: ", "That did not work: ") + x.Message, "DIXOS");
                zet.Enabled = true;
            }
        };
        Action<bool> wissel = en =>
        {
            if (Taal.En == en) return;
            Taal.En = en;
            Taal.Bewaar(Kern.Gegevens);
            var nu = groepen.SelectMany(g => g.Item2)
                .Where(v => v.vak != null)
                .ToDictionary(v => v.id, v => v.vak.Checked);
            f.BeginInvoke(new Action(() => Vul(f, nu)));
        };
        var nederlands = Knop(vel, "Nederlands", 500, 22, 120, !Taal.En);
        var engels = Knop(vel, "English", 628, 22, 104, Taal.En);
        nederlands.Click += (s, e) => wissel(false);
        engels.Click += (s, e) => wissel(true);
        bool eersteKeer = f.Controls.Count == 0;
        vel.Scale(new SizeF(Schaal, Schaal));
        if (eersteKeer) f.ClientSize = vel.Size;
        var oud = f.Controls.Cast<Control>().ToList();
        f.Controls.Add(vel);
        vel.BringToFront();
        foreach (var o in oud) o.Dispose();
    }

    static float Schaal { get
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
    } }

    static Vraag V(string id, string titel, string uitleg, bool aan)
    {
        return new Vraag { id = id, titel = titel, uitleg = uitleg, aan = aan };
    }

    // ---- Toepassen ----
    const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
        ENGAGE = @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement";

    static string GeluidPad { get { return Path.Combine(Kern.Gegevens, "geluid.txt"); } }

    static int Reg(string sleutel, string naam, int anders)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(sleutel))
        {
            var o = k == null ? null : k.GetValue(naam);
            return o is int ? (int)o : anders;
        }
    }

    static void Schrijf(string sleutel, string naam, object w)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(sleutel))
            if (w == null) k.DeleteValue(naam, false); else k.SetValue(naam, w, RegistryValueKind.DWord);
    }

    static readonly string[][] WINDOWS =
    {
        new[] { ADV, "EnableSnapBar" },
        new[] { ADV, "EnableSnapAssistFlyout" },
        new[] { ENGAGE, "ScoobeSystemSettingEnabled" }
    };

    static void Bewaar()
    {
        if (File.Exists(Vooraf)) return;
        var l = WINDOWS.Select(p =>
        {
            using (var k = Registry.CurrentUser.OpenSubKey(p[0]))
                return new { sleutel = p[0], naam = p[1], waarde = k == null ? null : k.GetValue(p[1]) };
        }).ToArray();
        File.WriteAllText(Vooraf, new JavaScriptSerializer().Serialize(l));
    }

    static bool HeeftBalk
    {
        get
        {
            return Directory.Exists(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "com.seelen.seelen-ui"));
        }
    }

    static bool StartRegel(string n)
    {
        return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", n, null) != null;
    }

    // Bij het verwijderen van DIXOS
    public static void Terugzetten()
    {
        if (File.Exists(Vooraf)) Terug(); else Taakbalk.Toon();
    }

    static void Terug()
    {
        foreach (Dictionary<string, object> r in (IEnumerable)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Vooraf)))
            Schrijf((string)r["sleutel"], (string)r["naam"], r["waarde"]);
        var inst = Lees();
        Vak(inst, "algemeen")["taakbalkWeg"] = false;
        File.WriteAllText(Inst, Kern.Js.Serialize(inst));
        Taakbalk.Toon();
    }

    static void Pas(Dictionary<string, bool> k)
    {
        Bewaar();
        var inst = Lees();
        var alg = Vak(inst, "algemeen");
        alg["startBureau"] = !k["groot"];
        alg["paneel"] = k["paneel"];
        alg["rond"] = k["rond"];
        alg["taakbalkWeg"] = k["taakbalk"];
        alg["files"] = k["files"];
        alg["winkleur"] = k["kleur"];
        alg["samen"] = k["samen"];
        var na = new List<string>();
        if (k["wallpaper"]) na.Add("WallpaperEngine");
        if (k["quicklook"]) na.Add("QuickLook");
        alg["naStart"] = na;
        var snel = Blokken(inst).FirstOrDefault(b => (b["id"] as string) == "snel");
        if (snel != null)
        {
            if (k["snel"]) snel.Remove("uit"); else snel["uit"] = true;
        }
        File.WriteAllText(Inst, Kern.Js.Serialize(inst));
        if (Kern.Los) return; // de proefversie blijft van Windows af
        if (!k["taakbalk"]) Taakbalk.Toon();

        Schrijf(ADV, "EnableSnapBar", k["snap"] ? 0 : 1);
        Schrijf(ADV, "EnableSnapAssistFlyout", k["snap"] ? 0 : 1);
        Schrijf(ENGAGE, "ScoobeSystemSettingEnabled", k["nazeur"] ? 0 : 1);
        if (k["geluid"])
        {
            var nu = Geluid.Lijst().FirstOrDefault(u => u.aan);
            if (nu != null)
            {
                Geluid.Vast = nu.id;
                File.WriteAllText(GeluidPad, nu.id);
            }
        }
        else
        {
            Geluid.Vast = null;
            File.WriteAllText(GeluidPad, "");
        }
        if (Opstart.Aan != k["auto"]) Opstart.Zet(k["auto"]);

        // De Mac-balk start via een eigen taak van Seelen; die aan- of uitzetten vraagt toestemming van Windows
        if (HeeftBalk && TaakAan() != k["balk"])
            try
            {
                using (var p =
                    Process.Start(new ProcessStartInfo(
                        "schtasks.exe",
                        "/change /tn \"\\Seelen\\Seelen UI Service\" /" + (k["balk"] ? "enable" : "disable"))
                    {
                        Verb = "runas",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    }))
                    p.WaitForExit(20000);
            }
            catch (Exception e)
            {
                Log.Schrijf("Mac-balk: " + e.Message);
            }
        if (!k["balk"] || !HeeftBalk)
            Sluit("seelen-ui");
        else if (Process.GetProcessesByName("seelen-ui").Length == 0)
            try
            {
                Process.Start("explorer.exe", @"shell:AppsFolder\Seelen.SeelenUI_p6yyn03m1894e!App");
            }
            catch (Exception e)
            {
                Log.Schrijf("Mac-balk starten: " + e.Message);
            }
        if (k["foto"]) Profielfoto.Vraag();
        if (File.Exists(Vlag)) File.Delete(Vlag);
        Log.Schrijf("Wizard toegepast: " + string.Join(" ", k.Select(x => x.Key + "=" + (x.Value ? 1 : 0))));
    }

    static bool TaakAan()
    {
        try
        {
            dynamic d = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            d.Connect();
            return (bool)d.GetFolder("\\Seelen").GetTask("Seelen UI Service").Enabled;
        }
        catch
        {
            return true;
        }
    }

    static void Sluit(string naam)
    {
        foreach (var p in Process.GetProcessesByName(naam))
            try { p.Kill(); } catch { }
    }

    static Dictionary<string, object> Lees()
    {
        return File.Exists(Inst)
            ? Kern.Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Inst))
            : new Dictionary<string, object>();
    }

    static Dictionary<string, object> Vak(Dictionary<string, object> d, string n)
    {
        object o;
        var v = d.TryGetValue(n, out o) ? o as Dictionary<string, object> : null;
        if (v == null) d[n] = v = new Dictionary<string, object>();
        return v;
    }

    static IEnumerable<Dictionary<string, object>> Blokken(Dictionary<string, object> inst)
    {
        object o;
        var p = inst.TryGetValue("philips", out o) ? o as Dictionary<string, object> : null;
        return p != null && p.TryGetValue("blokken", out o) && o is IEnumerable
            ? ((IEnumerable)o).OfType<Dictionary<string, object>>().ToList()
            : new List<Dictionary<string, object>>();
    }

    // ---- Opmaak ----
    static Form Venster(int b, int h)
    {
        var f = new Form
        {
            Text = "DIXOS",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(b, h),
            BackColor = DONKER,
            StartPosition = FormStartPosition.CenterScreen,
            AutoScaleMode = AutoScaleMode.None
        };
        try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        return f;
    }

    static void Tekst(Control waar, string t, int x, int y, int b, float maat, Color kleur, bool vet)
    {
        waar.Controls.Add(new Label
        {
            Text = t,
            Location = new Point(x, y),
            MaximumSize = new Size(b, 0),
            AutoSize = true,
            ForeColor = kleur,
            Font = new Font(vet ? "Segoe UI Semibold" : "Segoe UI", maat)
        });
    }

    static Button Knop(Control waar, string t, int x, int y, int b, bool hoofd)
    {
        var k = new Button
        {
            Text = t,
            Location = new Point(x, y),
            Size = new Size(b, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = hoofd ? TURKOOIS : KAART,
            ForeColor = hoofd ? DONKER : Color.White,
            Font = new Font("Segoe UI Semibold", 10)
        };
        k.FlatAppearance.BorderSize = 0;
        waar.Controls.Add(k);
        return k;
    }
}

// De Windows-taakbalk helemaal uit beeld; komt terug als DIXOS stopt
static class Taakbalk
{
    static void Zet(bool tonen)
    {
        N.EnumWindows((h, l) =>
        {
            string k = N.Klasse(h);
            if ((k == "Shell_TrayWnd" || k == "Shell_SecondaryTrayWnd") && N.IsWindowVisible(h) != tonen)
                N.ShowWindowAsync(h, tonen ? 8 : 0);
            return true;
        }, IntPtr.Zero);
    }

    public static void Verberg() { Zet(false); }
    public static void Toon() { Zet(true); }
}

// De foto van je account kan alleen via Windows zelf: open de accountpagina en wijs het plaatje aan
static class Profielfoto
{
    public static void Vraag()
    {
        string plaat = Path.Combine(Kern.Map, "profiel.png");
        try
        {
            Process.Start("explorer.exe", "/select,\"" + plaat + "\"");
            Process.Start("ms-settings:yourinfo");
        }
        catch (Exception e)
        {
            Log.Schrijf("Profielfoto: " + e.Message);
        }
    }
}
