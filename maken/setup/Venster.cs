using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class Programma
{
    static string Na(List<string> a, string naam)
    {
        int i = a.FindIndex(x => x.Equals(naam, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < a.Count ? a[i + 1] : null;
    }

    static bool Heeft(List<string> a, string naam)
    {
        return a.Any(x => x.Equals(naam, StringComparison.OrdinalIgnoreCase));
    }

    [STAThread]
    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            Installeer.Log("Zware fout: " + e.ExceptionObject);
            if (!args.Any(x => x.StartsWith("/")))
                MessageBox.Show(
                    Taal.T("Er ging iets mis bij het openen. Start je pc opnieuw op en probeer het nog eens.\n\nVerslag: ", "Something went wrong while opening. Restart your PC and try again.\n\nReport: ")
                        + Installeer.LogPad,
                    "DIXOS");
            Environment.Exit(3);
        };
        var a = args.ToList();
        string ik = Assembly.GetExecutingAssembly().Location;
        bool stil = Heeft(a, "/stil"),
            weg = Heeft(a, "/verwijderen")
                || string.Equals(Path.GetFileName(ik), Installeer.WEG, StringComparison.OrdinalIgnoreCase);
        string map = Na(a, "/map");
        Installeer.TijdelijkWeg(ik);
        // een programma kan zichzelf niet weggooien, dus het verwijderen gebeurt vanaf een kopie in de tijdelijke map
        if (weg && File.Exists(Path.Combine(Path.GetDirectoryName(ik), Installeer.EXE)))
        {
            string t = Path.Combine(Path.GetTempPath(), "DIXOS-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(t);
            t = Path.Combine(t, Installeer.WEG);
            File.Copy(ik, t);
            using (var p =
                Process.Start(new ProcessStartInfo(
                    t,
                    "/verwijderen /map \""
                        + Path.GetDirectoryName(ik)
                        + "\""
                        + (stil ? " /stil" : "")
                        + (Heeft(a, "/alles") ? " /alles" : ""))
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(t)
                })) { }
            return 0; // niet wachten: zolang dit exemplaar draait, kan het niet worden weggehaald
        }
#if PROEF
        string platen = Na(a, "/platen");
        if (platen != null)
        {
            Directory.CreateDirectory(platen);
            foreach (var m in new[]
            {
                "1920,1080,1",
                "1366,768,1",
                "2560,1440,1.25",
                "3840,2160,1.5",
                "3840,2160,3",
                "1920,1200,1.5",
                "1080,1920,1",
                "3440,1440,1.25",
                "2256,1504,1.5"
            })
            {
                var d = m.Split(',');
                int w = int.Parse(d[0]), h = int.Parse(d[1]);
                double z = double.Parse(d[2], System.Globalization.CultureInfo.InvariantCulture);
                var t = Stopwatch.StartNew();
                var q = Plaat.Inlog(w, h, z, true);
                Plaat.Bewaar(q, Path.Combine(platen, "inlog-" + m.Replace(',', '-') + ".png"));
                Installeer.Log("Plaat " + m + ": " + t.ElapsedMilliseconds + " ms");
                if (h == 1080)
                    Plaat.Bewaar(
                        Plaat.Achtergrond(w, h, 1.5),
                        Path.Combine(platen, "achtergrond-" + m.Replace(',', '-') + ".png"));
            }
            return 0;
        }
#endif
#if PROEF
        if (Heeft(a, "/winget"))
        {
            new Installeer().WingetProef();
            return 0;
        }
#endif
        bool eerste;
        using (new Mutex(true, "DIXOS-Setup", out eerste))
        {
            if (!eerste) return 2;
            var k = new Keuzes();
            string er = Installeer.Bestaand();
            if (weg)
            {
                k.Map = map ?? er;
                k.Bewaren = !Heeft(a, "/alles");
            }
            else k.Kies(map != null ? Installeer.Eigen(map) : er ?? Installeer.StandaardMap);
            // Eerder gekozen taal, anders die van Windows
            Taal.En = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "nl";
            if (k.Map != null) Taal.Lees(Path.Combine(k.Map, "gegevens"));
            if (Na(a, "/taal") != null) Taal.En = Na(a, "/taal") == "en";
            string met = Na(a, "/met") ?? "", zonder = Na(a, "/zonder") ?? "";
            k.Zet(met, true);
            k.Zet(zonder, false);
            if (stil)
            {
                var w = new Installeer();
                try
                {
                    if (weg)
                    {
                        if (k.Map == null) throw new Melding(Taal.T("Er staat geen DIXOS op deze pc.", "There is no DIXOS on this PC."));
                        w.Verwijder(k.Map, k.Bewaren);
                    }
                    else w.Zet(k);
                    foreach (var o in w.Opmerkingen) Installeer.Log("Opmerking: " + o);
                    if (!weg && Heeft(a, "/start")) Installeer.Start(k.Map);
                    return 0;
                }
                catch (Exception e)
                {
                    Installeer.Log("Mislukt: " + (e is Melding ? e.Message : e.ToString()));
                    return 1;
                }
            }
            var v = new Venster(k, weg, map == null && er != null);
#if PROEF
            string foto = Na(a, "/plaatje");
            if (foto != null)
            {
                v.Fotos(foto);
                return 0;
            }
#endif
            new Application().Run(v.W);
            return v.Gelukt ? 0 : 1;
        }
    }
}

// Het venster: keuzes, voortgang en klaar. Hoe het eruitziet staat in venster.xaml
class Venster
{
    public readonly Window W;
    public bool Gelukt;
    readonly Keuzes k;
    readonly bool weg, vast;
    bool bij, druk;
    FrameworkElement nu;
    Installeer werk;
    readonly string mis;
    T Z<T>(string naam) where T : class { return (T)W.FindName(naam); }
    static Border Logo(double hoog) { return new Border { Child = Plaat.Logo(hoog) }; }

    public Venster(Keuzes k, bool weg, bool vast)
    {
        this.k = k;
        this.weg = weg;
        this.vast = vast;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("venster.xaml"))
            W = (Window)XamlReader.Load(s);
        int w, h;
        double z;
        Pc.Scherm(out w, out h, out z);
        try
        {
            W.Icon = BitmapFrame.Create(
                Assembly.GetExecutingAssembly().GetManifestResourceStream("dixos.ico"),
                BitmapCreateOptions.None,
                BitmapCacheOption.OnLoad);
        }
        catch { }
        Z<Image>("achtergrond").Source = Plaat.Achtergrond((int)(700 * z), (int)(616 * z), 1.3);
        foreach (var n in new[] { "logo1", "logo2", "logo3" }) Z<Border>(n).Child = Plaat.Logo(n == "logo1" ? 46 : 58);
        double past = Math.Min(
            1,
            Math.Min(SystemParameters.WorkArea.Height / 664, SystemParameters.WorkArea.Width / 748));
        if (past < 1) Z<Grid>("alles").LayoutTransform = new ScaleTransform(past, past); // kleine schermen
        Z<Border>("sleep").MouseLeftButtonDown += (s, e) =>
        {
            try { W.DragMove(); } catch { }
        };
        W.Closing += (s, e) =>
        {
            if (druk) e.Cancel = true;
        };
        foreach (var n in new[] { "kruis", "sluit", "tochniet" }) Z<Button>(n).Click += (s, e) => W.Close();
        mis = weg
            ? k.Map == null || !File.Exists(Path.Combine(k.Map, Installeer.EXE))
                ? Taal.T("Er staat geen DIXOS op deze pc.", "There is no DIXOS on this PC.")
                : null
            : AndereGebruiker()
            ? Taal.T("Dit installatieprogramma draait nu als een andere gebruiker. "
                + "Start het gewoon met dubbelklikken, niet als beheerder.", "This installer is running as a different user. Just double-click it, do not run it as administrator.")
            : Pc.Ontbreekt();
        VerzamelTeksten(W);
        Z<Button>("nl").Click += (s, e) => Kies(false);
        Z<Button>("en").Click += (s, e) => Kies(true);
        Koppel("autostart", k.Autostart, x => k.Autostart = x);
        Koppel("bureaublad", k.Bureaublad, x => k.Bureaublad = x);
        Koppel("inlog", k.Inlog, x => k.Inlog = x);
        Koppel("papier", k.Achtergrond, x => k.Achtergrond = x);
        Koppel("balkje", k.Balkje, x => k.Balkje = x);
        Koppel("bewaren", k.Bewaren, x => k.Bewaren = x);
        maat = w + " × " + h;
        Teksten();
        Z<Button>("gaan").Click += (s, e) => Doe();
        Z<Button>("weg").Click += (s, e) => Doe();
        Z<Button>("verder").Click += (s, e) =>
        {
            if (!Gelukt)
            {
                if (mis != null) W.Close(); else Doe();
            }
            else
            {
                if (!weg) Installeer.Start(k.Map);
                W.Close();
            }
        };
        Z<Button>("andermap").Click += (s, e) =>
        {
            string m = null;
            try
            {
                m = Kiezer.Map(new WindowInteropHelper(W).Handle);
            }
            catch (Exception x)
            {
                Installeer.Log("Map kiezen: " + x.Message);
            }
            if (m != null)
            {
                k.Map = Installeer.Eigen(m);
                Kijk();
            }
        };
        Kijk();
        if (mis != null) Klaar(null, mis); else Toon(weg ? "weghalen" : "start");
    }

    // ---- Nederlands of Engels ----
    string maat;
    readonly List<Action> vertaal = new List<Action>();
    static readonly Dictionary<string, string> EN = new Dictionary<string, string>
    {
        { "Meestarten met Windows", "Start with Windows" },
        { "Je startscherm staat klaar zodra je bent ingelogd.", "Your home screen is ready as soon as you sign in." },
        { "Snelkoppeling op je bureaublad", "Desktop shortcut" },
        { "Handig om het snel te openen.", "Handy for opening it quickly." },
        { "Inlogscherm in dezelfde stijl", "Lock screen in the same style" },
        { "Bureaubladachtergrond in dezelfde stijl", "Wallpaper in the same style" },
        { "Vervangt de achtergrond die je nu hebt.", "Replaces your current wallpaper." },
        { "Balkje met apps onderin, zoals op een Mac", "App dock at the bottom, like on a Mac" },
        { "Haalt het gratis programma Seelen UI van internet. Dat is van een andere maker.", "Downloads the free program Seelen UI. It is made by someone else." },
        { "Komt in", "Goes in" },
        { "Andere map", "Other folder" },
        { "DIXOS verwijderen?", "Remove DIXOS?" },
        { "Je startscherm verdwijnt en Windows wordt weer zoals het was. Je apps, games en bestanden blijven gewoon staan.", "Your home screen goes away and Windows returns to how it was. Your apps, games and files stay." },
        { "Mijn indeling bewaren", "Keep my layout" },
        { "Handig als je DIXOS later weer installeert.", "Handy if you install DIXOS again later." },
        { "Annuleer", "Cancel" },
        { "Verwijder", "Remove" },
        { "Sluit", "Close" }
    };

    // Onthoudt bij elke vaste tekst uit venster.xaml het Nederlands, zodat heen en weer wisselen kan
    void VerzamelTeksten(DependencyObject o)
    {
        var t = o as TextBlock;
        if (t != null) Onthoud(t.Text, x => t.Text = x);
        var c = o as ContentControl;
        if (c != null) Onthoud(c.Content as string, x => c.Content = x);
        var f = o as FrameworkElement;
        if (f != null)
        {
            Onthoud(f.Tag as string, x => f.Tag = x);
            Onthoud(f.ToolTip as string, x => f.ToolTip = x);
        }
        foreach (var kind in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) VerzamelTeksten(kind);
    }

    void Onthoud(string nl, Action<string> zet)
    {
        if (nl != null && EN.ContainsKey(nl)) vertaal.Add(() => zet(Taal.T(nl, EN[nl])));
    }

    void Kies(bool en)
    {
        Taal.En = en;
        Teksten();
        Map();
    }

    void Teksten()
    {
        foreach (var a in vertaal) a();
        Z<ToggleButton>("inlog").Tag = Taal.T("Getekend op de maat van jouw scherm: ", "Drawn to the size of your screen: ") + maat + ".";
        if (Pc.WallpaperEngine) Vast("papier", Taal.T("Wallpaper Engine regelt je achtergrond al.", "Wallpaper Engine already handles your wallpaper."));
        if (Pc.Seelen) Vast("balkje", Taal.T("Staat al op deze pc.", "Already on this PC."));
        Z<Button>("nl").Opacity = Taal.En ? .45 : 1;
        Z<Button>("en").Opacity = Taal.En ? 1 : .45;
    }

    void Kijk()
    {
        bij = !weg && File.Exists(Path.Combine(k.Map, Installeer.EXE));
        Map();
    }

    void Koppel(string naam, bool aan, Action<bool> zet)
    {
        var t = Z<ToggleButton>(naam);
        t.IsChecked = aan;
        t.Checked += (s, e) => zet(true);
        t.Unchecked += (s, e) => zet(false);
    }

    void Vast(string naam, string waarom)
    {
        var t = Z<ToggleButton>(naam);
        t.IsChecked = false;
        t.IsEnabled = false;
        t.Tag = waarom;
    }

    void Map()
    {
        Z<TextBlock>("map").Text = k.Map;
        Z<TextBlock>("map").ToolTip = k.Map;
        Z<Button>("andermap").Visibility = vast ? Visibility.Collapsed : Visibility.Visible;
        Z<Button>("gaan").Content = bij ? Taal.T("Werk bij", "Update") : Taal.T("Installeer", "Install");
        Z<TextBlock>("intro").Text = bij
            ? Taal.T("Er staat al een DIXOS op deze pc.\nJe indeling en instellingen blijven precies zoals ze zijn.",
                "DIXOS is already on this PC.\nYour layout and settings stay exactly as they are.")
            : Taal.T("Je apps, games en instellingen op één mooi startscherm.\nWerkt met muis, toetsenbord en controller.",
                "Your apps, games and settings on one beautiful home screen.\nWorks with mouse, keyboard and controller.");
    }

    void Toon(string naam)
    {
        var n = Z<FrameworkElement>(naam);
        if (n == nu) return;
        var oud = nu;
        nu = n;
        if (oud != null)
        {
            oud.IsHitTestVisible = false;
            var weg = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
            weg.Completed += (s, e) =>
            {
                if (oud != nu) oud.Visibility = Visibility.Collapsed;
            };
            oud.BeginAnimation(UIElement.OpacityProperty, weg);
        }
        n.Visibility = Visibility.Visible;
        n.IsHitTestVisible = true;
        var t = new TranslateTransform();
        n.RenderTransform = t;
        var zacht = new CubicEase { EasingMode = EasingMode.EaseOut };
        n.BeginAnimation(
            UIElement.OpacityProperty,
            new DoubleAnimation(
                0,
                1,
                TimeSpan.FromMilliseconds(380)) { BeginTime = TimeSpan.FromMilliseconds(oud == null ? 0 : 120) });
        t.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(
                oud == null ? 0 : 36,
                0,
                TimeSpan.FromMilliseconds(460))
            {
                EasingFunction = zacht,
                BeginTime = TimeSpan.FromMilliseconds(oud == null ? 0 : 120)
            });
        if (oud == null)
            t.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(520)) { EasingFunction = zacht });
        Z<Button>("kruis").Visibility = naam == "bezig" ? Visibility.Collapsed : Visibility.Visible;
        // wisselen van taal kan zolang er nog niets gebeurt
        Z<StackPanel>("talen").Visibility = naam == "start" || naam == "weghalen" ? Visibility.Visible : Visibility.Collapsed;
    }

    void Stand(string t, double p)
    {
        Z<TextBlock>("wat").Text = t + (p < 100 ? "…" : "");
        Z<Border>("balk").BeginAnimation(
            FrameworkElement.WidthProperty,
            new DoubleAnimation(
                Math.Max(8, 520 * p / 100),
                TimeSpan.FromMilliseconds(500)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    void Doe()
    {
        if (druk) return;
        druk = true;
        Gelukt = false;
        Stand(Taal.T("Beginnen", "Starting"), 1);
        Toon("bezig");
        werk = new Installeer();
        werk.Voortgang = (t, p) => W.Dispatcher.BeginInvoke(new Action(() => Stand(t, p)));
        var draad = new Thread(() => // het tekenen van het inlogscherm wil een eigen STA-draad
        {
            Exception fout = null;
            try
            {
                if (weg) werk.Verwijder(k.Map, k.Bewaren); else werk.Zet(k);
            }
            catch (Exception e)
            {
                fout = e;
                Installeer.Log("Mislukt: " + (e is Melding ? e.Message : e.ToString()));
            }
            Dispatcher.CurrentDispatcher.InvokeShutdown();
            W.Dispatcher.BeginInvoke(new Action(() =>
            {
                druk = false;
                Gelukt = fout == null;
                Klaar(werk, fout == null ? null : fout is Melding ? fout.Message : Taal.T("Er ging iets mis: ", "Something went wrong: ") + fout.Message);
            }));
        });
        draad.SetApartmentState(ApartmentState.STA);
        draad.IsBackground = true;
        draad.Start();
    }

    void Klaar(Installeer w, string fout)
    {
        bool goed = fout == null;
        Z<System.Windows.Shapes.Path>("vinkje").Visibility = goed ? Visibility.Visible : Visibility.Collapsed;
        Z<System.Windows.Shapes.Path>("uitroep").Visibility = goed ? Visibility.Collapsed : Visibility.Visible;
        Z<System.Windows.Shapes.Ellipse>("rondje").Fill = goed
            ? (Brush)W.Resources["verloop"]
            : new SolidColorBrush(Color.FromRgb(255, 138, 92));
        Z<TextBlock>("klaartitel").Text = !goed
            ? Taal.T("Dat lukte niet", "That did not work")
            : weg
            ? Taal.T("DIXOS is verwijderd", "DIXOS has been removed")
            : bij
            ? Taal.T("DIXOS is bijgewerkt", "DIXOS has been updated")
            : Taal.T("DIXOS staat klaar", "DIXOS is ready");
        Z<TextBlock>("klaartekst").Text = !goed
            ? fout
            : weg
            ? Taal.T("Windows staat weer zoals het was.", "Windows is back to how it was.")
            : bij
            ? Taal.T("Je indeling staat er nog precies zo.", "Your layout is exactly as it was.")
            : Taal.T("Je apps en games staan er al in. Met het plusje zet je er zelf iets bij.", "Your apps and games are already there. Use the plus to add more.");
        var o = w == null ? new List<string>() : w.Opmerkingen;
        if (!goed && w != null) o = new List<string> { Taal.T("Verslag voor wie het wil uitzoeken: ", "Report for whoever wants to dig in: ") + Installeer.LogPad };
        Z<Border>("opmerkvak").Visibility = o.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Z<TextBlock>("opmerking").Text = string.Join("\n\n", o);
        var v = Z<Button>("verder");
        v.Content = !goed ? Taal.T("Probeer opnieuw", "Try again") : Taal.T("Open DIXOS", "Open DIXOS");
        v.Visibility = goed && weg || !goed && w == null ? Visibility.Collapsed : Visibility.Visible;
        Z<Button>("sluit").Margin = new Thickness(0, 0, v.Visibility == Visibility.Visible ? 12 : 0, 0);
        Toon("klaar");
        v.Focus();
    }

    // Draait dit onder een ander account dan het bureaublad? Dan zou alles bij de verkeerde gebruiker belanden
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint r, bool e, uint p);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint r, out IntPtr t);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static bool AndereGebruiker()
    {
        IntPtr p = IntPtr.Zero, t = IntPtr.Zero;
        try
        {
            uint n;
            GetWindowThreadProcessId(GetShellWindow(), out n);
            p = OpenProcess(0x1000, false, n);
            if (p == IntPtr.Zero || !OpenProcessToken(p, 8 | 2, out t)) return false;
            using (var a = new WindowsIdentity(t))
            using (var b = WindowsIdentity.GetCurrent()) return a.User != b.User;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (t != IntPtr.Zero) CloseHandle(t);
            if (p != IntPtr.Zero) CloseHandle(p);
        }
    }

#if PROEF
    // Alle bladzijden als plaatje, buiten beeld getekend
    void Wacht(int ms)
    {
        var f = new DispatcherFrame();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (s, e) =>
        {
            t.Stop();
            f.Continue = false;
        };
        t.Start();
        Dispatcher.PushFrame(f);
    }

    void Foto(string pad)
    {
        Wacht(900);
        var g = Z<Grid>("alles");
        var r = new RenderTargetBitmap(
            (int)(g.ActualWidth * 1.5),
            (int)(g.ActualHeight * 1.5),
            144,
            144,
            PixelFormats.Pbgra32);
        var d = new DrawingVisual();
        using (var c = d.RenderOpen())
        {
            c.DrawRectangle(
                new SolidColorBrush(Color.FromRgb(120, 130, 150)),
                null,
                new Rect(0, 0, g.ActualWidth, g.ActualHeight));
        }
        r.Render(d);
        r.Render(g);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(pad)) e.Save(f);
    }

    public void Fotos(string map)
    {
        Directory.CreateDirectory(map);
        W.WindowStartupLocation = WindowStartupLocation.Manual;
        W.Left = -20000;
        W.Top = 0;
        W.ShowInTaskbar = false;
        W.ShowActivated = false;
        W.Show();
        if (weg || mis != null)
        {
            Foto(Path.Combine(map, weg ? "9-weghalen-eerst.png" : "9-mis-eerst.png"));
            if (mis == null)
            {
                Stand("Bestanden weghalen", 50);
                Toon("bezig");
                Foto(Path.Combine(map, "10-bezig.png"));
                Klaar(new Installeer(), null);
                Foto(Path.Combine(map, "11-weg.png"));
            }
            W.Close();
            return;
        }
        Foto(Path.Combine(map, "1-start.png"));
        Kies(!Taal.En);
        Foto(Path.Combine(map, "1b-start-gewisseld.png"));
        Kies(!Taal.En);
        Foto(Path.Combine(map, "1c-start-terug.png"));
        foreach (var n in new[] { "papier", "balkje" })
        {
            var t = Z<ToggleButton>(n);
            t.IsEnabled = true;
            t.Tag = n == "papier"
                ? "Vervangt de achtergrond die je nu hebt."
                : "Haalt het gratis programma Seelen UI van internet. Dat is van een andere maker.";
        }
        Foto(Path.Combine(map, "2-start-lege-pc.png"));
        bij = true;
        Map();
        Foto(Path.Combine(map, "3-bijwerken.png"));
        bij = false;
        Map();
        Stand("Bestanden neerzetten", 38);
        Toon("bezig");
        Foto(Path.Combine(map, "4-bezig.png"));
        var w = new Installeer();
        Klaar(w, null);
        Foto(Path.Combine(map, "5-klaar.png"));
        w.Opmerkingen.Add("Het Mac-balkje ophalen lukte niet vanzelf. Ik heb de pagina "
            + "in de Microsoft Store geopend; daar kun je het gratis installeren.");
        Klaar(w, null);
        Foto(Path.Combine(map, "6-klaar-opmerking.png"));
        Klaar(w, "In die map mag ik niets neerzetten. Kies een andere map.");
        Foto(Path.Combine(map, "7-mis.png"));
        Toon("weghalen");
        Foto(Path.Combine(map, "8-weghalen.png"));
        W.Close();
    }
#endif
}
