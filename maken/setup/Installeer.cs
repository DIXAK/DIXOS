using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System.UserProfile;

class Keuzes
{
    public string Map;
    public bool Autostart = true, Bureaublad = true, Inlog = true, Achtergrond, Balkje, Bewaren = true;

    // Bij bijwerken blijft alles zoals het nu is
    public void Kies(string map)
    {
        Map = map;
        if (!File.Exists(Path.Combine(map, Installeer.EXE))) return;
        Autostart = Installeer.AutostartAan;
        Bureaublad = Installeer.OpBureaublad(map);
        Inlog = false;
    }

    public void Zet(string namen, bool aan)
    {
        foreach (var n in namen.ToLowerInvariant().Split(','))
            switch (n.Trim())
            {
                case "autostart":
                    Autostart = aan;
                    break;
                case "bureaublad":
                    Bureaublad = aan;
                    break;
                case "inlogscherm":
                    Inlog = aan;
                    break;
                case "achtergrond":
                    Achtergrond = aan;
                    break;
                case "balkje":
                    Balkje = aan;
                    break;
            }
    }
}

// Zet DIXOS neer, werkt het bij of haalt het weg. Alles gebeurt voor deze ene gebruiker, dus zonder beheerder.
class Installeer
{
#if PROEF
    // Een proefversie gebruikt eigen namen, zodat een echte DIXOS op dezelfde pc met rust wordt gelaten
    public const string NAAM = "DIXOS proef";
    const bool PROEF = true;
#else
    public const string NAAM = "DIXOS";
    const bool PROEF = false;
#endif
    public const string EXE = "DixOS.exe", WEG = "Verwijderen.exe";

    const string LIJST = "pakket.txt",
        SLEUTEL = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + NAAM,
        RUN = @"Software\Microsoft\Windows\CurrentVersion\Run",
        OUD = "DIXOS Home";

    public Action<string, double> Voortgang = (t, p) => { };
    public readonly List<string> Opmerkingen = new List<string>();
    string stap = "";

    void Stap(string t, double p)
    {
        stap = t;
        Log(t);
        Voortgang(t, p);
    }

    public static readonly string LogPad = Path.Combine(Path.GetTempPath(), "DIXOS-Setup.log");
    static readonly object slot = new object();

    public static void Log(string t)
    {
        try
        {
            lock (slot) File.AppendAllText(LogPad, DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss ") + t + "\r\n");
        }
        catch { }
    }

    public static string Versie
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v.Major + "." + v.Minor + (v.Build > 0 ? "." + v.Build : "");
        }
    }

    // ---- Waar staat het, of waar komt het? ----
    static string Programmas { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }
    static string Bureau { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }

    public static string StandaardMap
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                NAAM);
        }
    }

    static string Uit(string regel)
    {
        if (string.IsNullOrEmpty(regel)) return null;
        regel = regel.Trim();
        if (regel.StartsWith("\""))
        {
            int e = regel.IndexOf('"', 1);
            return e > 0 ? regel.Substring(1, e - 1) : null;
        }
        int x = regel.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return x > 0 ? regel.Substring(0, x + 4) : null;
    }

    static string MapVan(string exe)
    {
        try
        {
            return exe != null
                && string.Equals(Path.GetFileName(exe), EXE, StringComparison.OrdinalIgnoreCase)
                && File.Exists(exe)
                ? Path.GetDirectoryName(Path.GetFullPath(exe))
                : null;
        }
        catch
        {
            return null;
        }
    }

    public static string Bestaand()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(SLEUTEL))
                if (k != null)
                {
                    string m = k.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(m) && MapVan(Path.Combine(m, EXE)) != null) return m.TrimEnd('\\');
                }
        }
        catch { }
        if (PROEF) return null;
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RUN))
            {
                string m = k == null ? null : MapVan(Uit(k.GetValue(OUD) as string));
                if (m != null) return m;
            }
        }
        catch { }
        foreach (var n in new[] { NAAM, OUD })
        {
            string m = MapVan(Doel(Path.Combine(Programmas, n + ".lnk")));
            if (m != null) return m;
        }
        return null;
    }

    // Een gekozen map krijgt altijd een eigen DIXOS-map, zodat er nooit iets tussen andere bestanden belandt
    public static string Eigen(string m)
    {
        m = Path.GetFullPath(m).TrimEnd('\\');
        return string.Equals(Path.GetFileName(m), NAAM, StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.Combine(m, EXE))
            ? m
            : Path.Combine(m + (m.EndsWith(":") ? "\\" : ""), NAAM);
    }

    public static string Schrijfbaar(string map)
    {
        string eerste = map;
        while (!Directory.Exists(eerste))
        {
            eerste = Path.GetDirectoryName(eerste);
            if (eerste == null) return Taal.T("Die schijf is er niet. Kies een andere map.", "That drive does not exist. Choose another folder.");
        }
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if ((eerste + "\\").StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase))
            return Taal.T("Dat is de map van Windows zelf. Kies een andere map.", "That is the Windows folder itself. Choose another folder.");
        try
        {
            string p = Path.Combine(eerste, "dixak-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(p, "x");
            File.Delete(p);
        }
        catch
        {
            return Taal.T("In die map mag ik niets neerzetten. Kies een andere map.", "I am not allowed to write to that folder. Choose another one.");
        }
        try
        {
            if (new DriveInfo(Path.GetPathRoot(eerste)).AvailableFreeSpace < 300L << 20)
                return Taal.T("Op die schijf is te weinig ruimte. Kies een andere map.", "There is not enough space on that drive. Choose another folder.");
        }
        catch { }
        return null;
    }

    public static bool AutostartAan
    {
        get
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RUN)) return k != null && k.GetValue(OUD) != null;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool OpBureaublad(string map)
    {
        return string.Equals(
            MapVan(Doel(Path.Combine(Bureau, NAAM + ".lnk"))),
            map,
            StringComparison.OrdinalIgnoreCase);
    }

    // Kopieen waarmee eerder iets is verwijderd: alleen onze eigen mapjes, met niets anders erin
    public static void TijdelijkWeg(string ik)
    {
        try
        {
            foreach (var m in Directory.GetDirectories(Path.GetTempPath(), "DIXOS-*"))
                try
                {
                    string p = Path.Combine(m, WEG);
                    if (Path.GetFileName(m).Length == 38
                        && !ik.StartsWith(m + "\\", StringComparison.OrdinalIgnoreCase)
                        && File.Exists(p)
                        && Directory.GetFileSystemEntries(m).Length == 1)
                    {
                        File.Delete(p);
                        Directory.Delete(m);
                    }
                }
                catch { }
        }
        catch { }
    }

    // ---- Installeren of bijwerken ----
    public void Zet(Keuzes k)
    {
        string map = k.Map;
        bool bij = File.Exists(Path.Combine(map, EXE));
        Log("Installeren in " + map + (bij ? " (bijwerken)" : "") + ", versie " + Versie);
        Stap(Taal.T("Even kijken of alles klopt", "Checking everything"), 2);
        string mis = Pc.Ontbreekt() ?? Schrijfbaar(map);
        if (mis != null) throw new Melding(mis);
        if (!Pc.WebView)
        {
            Stap(Taal.T("Een onderdeel van Microsoft ophalen", "Getting a Microsoft component"), 6);
            HaalWebView();
        } // eerst dit: lukt het niet, dan is er nog niets neergezet
        if (bij || Process.GetProcessesByName("DixOS").Length > 0)
        {
            Stap(Taal.T("DIXOS even afsluiten", "Closing DIXOS"), 28);
            Sluit(map);
        }
        Stap(Taal.T("Bestanden neerzetten", "Copying files"), 32);
        Uitpakken(map);
        Taal.Bewaar(Path.Combine(map, "gegevens"));
        // Een nieuwe installatie begint met de vragenlijst
        if (!bij)
        {
            Directory.CreateDirectory(Path.Combine(map, "gegevens"));
            File.WriteAllText(Path.Combine(map, "gegevens", "wizard.txt"), "nieuw");
        }
        Stap(Taal.T("Snelkoppelingen maken", "Creating shortcuts"), 62);
        Registreer(map);
        Koppelingen(map, k);
        if (!PROEF)
        {
            Stap(Taal.T("Starten met Windows regelen", "Setting up start with Windows"), 66);
            Draai(Path.Combine(map, EXE), "--autostart " + (k.Autostart ? "aan" : "uit"), 20000);
        }
        if (k.Inlog || k.Achtergrond)
        {
            Stap(Taal.T("Je scherm in stijl brengen", "Styling your screen"), 70);
            Kleed(map, k);
        }
        if (k.Balkje)
        {
            Stap(Taal.T("Mac-balkje ophalen. Dit kan een paar minuten duren", "Getting the Mac-style bar. This can take a few minutes"), 78);
            Balkje(map);
        }
        Stap(Taal.T("Klaar", "Done"), 100);
    }

    static string PadVan(Process p)
    {
        try
        {
            return p.MainModule.FileName;
        }
        catch
        {
            return null;
        }
    }

    static void Sluit(string map)
    {
        string eigen = Path.Combine(map, EXE);
        foreach (var p in Process.GetProcessesByName("DixOS"))
        {
            string pad = PadVan(p);
            if (pad == null || PROEF && !string.Equals(pad, eigen, StringComparison.OrdinalIgnoreCase)) continue;
            Draai(pad, "--stop", 8000);
        }
        for (int i = 0; i < 40; i++)
        {
            var l = Process.GetProcessesByName("DixOS")
                .Where(p => string.Equals(PadVan(p), eigen, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (l.Length == 0) return;
            if (i == 30)
                foreach (var p in l)
                    try { p.Kill(); } catch { }
            Thread.Sleep(250);
        }
        throw new Melding(Taal.T("DIXOS laat zich niet afsluiten. Start je pc opnieuw op en probeer het nog eens.", "DIXOS will not close. Restart your PC and try again."));
    }

    static int Draai(string exe, string opdracht, int wacht)
    {
        try
        {
            using (var p =
                Process.Start(new ProcessStartInfo(
                    exe,
                    opdracht)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(exe)
                }))
                return p.WaitForExit(wacht) ? p.ExitCode : -1;
        }
        catch (Exception e)
        {
            Log(Path.GetFileName(exe) + " " + opdracht + ": " + e.Message);
            return -2;
        }
    }

    static string Hash(string p)
    {
        using (var s = SHA256.Create())
        using (var f = File.OpenRead(p))
            return BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }

    static Dictionary<string, string> Lees(string map)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string p = Path.Combine(map, LIJST);
            if (File.Exists(p))
                foreach (var r in File.ReadAllLines(p))
                {
                    int i = r.IndexOf(' ');
                    if (i == 64) d[r.Substring(65)] = r.Substring(0, 64);
                }
        }
        catch { }
        return d;
    }

    // Alleen paden binnen de map zelf; ook als iemand aan de lijst heeft gezeten
    static string Binnen(string map, string rel)
    {
        try
        {
            string p = Path.GetFullPath(Path.Combine(map, rel));
            return p.StartsWith(map + "\\", StringComparison.OrdinalIgnoreCase) ? p : null;
        }
        catch
        {
            return null;
        }
    }

    static void Probeer(Action a)
    {
        for (int i = 0; ; i++)
            try
            {
                a();
                return;
            }
            catch (Exception e)
            {
                if (i >= 24 || !(e is IOException || e is UnauthorizedAccessException)) throw;
                Thread.Sleep(250);
            }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool MoveFileEx(string van, string naar, uint vlag);

    void Uitpakken(string map)
    {
        var oud = Lees(map);
        var nieuw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(map);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pakket.zip"))
        using (var z = new ZipArchive(s, ZipArchiveMode.Read))
        {
            double tot = z.Entries.Sum(e => (double)e.Length), nu = 0;
            foreach (var e in z.Entries)
            {
                string rel = e.FullName.Replace('/', '\\');
                if (rel.EndsWith("\\")) continue;
                string doel = Binnen(map, rel);
                if (doel == null) throw new Exception("raar pad in het pakket: " + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(doel));
                string t = doel + ".nieuw";
                using (var b = e.Open())
                using (var f = File.Create(t)) b.CopyTo(f);
                nieuw[rel] = Hash(t);
                Probeer(() =>
                {
                    if (!MoveFileEx(t, doel, 9))
                        throw new IOException(rel + ": " + new System.ComponentModel.Win32Exception().Message);
                });
                nu += e.Length;
                Voortgang(stap, 32 + 28 * nu / tot);
            }
        }
        foreach (var o in oud)
            if (!nieuw.ContainsKey(o.Key))
            {
                string p = Binnen(map, o.Key);
                try
                {
                    if (p != null && File.Exists(p) && Hash(p) == o.Value) File.Delete(p);
                }
                catch { }
            } // hoort niet meer bij deze versie
        string ik = Assembly.GetExecutingAssembly().Location, weg = Path.Combine(map, WEG);
        if (!string.Equals(ik, weg, StringComparison.OrdinalIgnoreCase))
        {
            var b = File.ReadAllBytes(ik);
            Probeer(() => File.WriteAllBytes(weg, b));
        }
        File.WriteAllLines(
            Path.Combine(map, LIJST),
            nieuw.OrderBy(x => x.Key).Select(x => x.Value + " " + x.Key),
            new UTF8Encoding(false));
    }

    void Registreer(string map)
    {
        long n = 0;
        foreach (var r in Lees(map).Keys)
            try { n += new FileInfo(Path.Combine(map, r)).Length; } catch { }
        using (var k = Registry.CurrentUser.CreateSubKey(SLEUTEL))
        {
            string weg = "\"" + Path.Combine(map, WEG) + "\"";
            k.SetValue("DisplayName", NAAM);
            k.SetValue("DisplayVersion", Versie);
            k.SetValue("Publisher", "DIXOS");
            k.SetValue("DisplayIcon", Path.Combine(map, EXE) + ",0");
            k.SetValue("InstallLocation", map);
            k.SetValue("UninstallString", weg);
            k.SetValue("QuietUninstallString", weg + " /stil");
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(n / 1024) + 2048, RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    static string Doel(string lnk)
    {
        try
        {
            if (!File.Exists(lnk)) return null;
            dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            return (string)w.CreateShortcut(lnk).TargetPath;
        }
        catch
        {
            return null;
        }
    }

    static void Koppel(string lnk, string exe)
    {
        dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic s = w.CreateShortcut(lnk);
        s.TargetPath = exe;
        s.Arguments = "";
        s.WorkingDirectory = Path.GetDirectoryName(exe);
        s.Description = Taal.T("Startscherm van je pc", "Home screen for your PC");
        s.Save();
    }

    void Koppelingen(string map, Keuzes k)
    {
        string exe = Path.Combine(map, EXE), b = Path.Combine(Bureau, NAAM + ".lnk");
        try
        {
            if (!string.Equals(Doel(Path.Combine(Programmas, OUD + ".lnk")), exe, StringComparison.OrdinalIgnoreCase))
                Koppel(Path.Combine(Programmas, NAAM + ".lnk"), exe);
            if (k.Bureaublad)
                Koppel(b, exe);
            else if (string.Equals(Doel(b), exe, StringComparison.OrdinalIgnoreCase)) File.Delete(b);
        }
        catch (Exception e)
        {
            Log("Snelkoppeling: " + e.Message);
            Opmerkingen.Add(Taal.T("De snelkoppeling is niet gelukt. Je vindt DIXOS in de map ", "Creating the shortcut failed. You will find DIXOS in the folder ") + map + ".");
        }
    }

    // ---- WebView2 van Microsoft, als dat ontbreekt ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct BESTAND
    {
        public uint cb;
        public string pad;
        public IntPtr h, onderwerp;
    }

    [StructLayout(LayoutKind.Sequential)] struct VRAAG
    {
        public uint cb;
        public IntPtr terug, sip;
        public uint scherm, intrekken, soort;
        public IntPtr bestand;
        public uint stand;
        public IntPtr geheugen, url;
        public uint vlaggen, wat;
        public IntPtr instelling;
    }

    [DllImport("wintrust.dll")]
    static extern int WinVerifyTrust(IntPtr h, [MarshalAs(UnmanagedType.LPStruct)] Guid actie, IntPtr d);

    // Alleen starten als de handtekening klopt en echt van Microsoft is
    public static bool VanMicrosoft(string p)
    {
        var f = new BESTAND { pad = p };
        f.cb = (uint)Marshal.SizeOf(f);
        IntPtr a = Marshal.AllocHGlobal((int)f.cb), b = IntPtr.Zero;
        Marshal.StructureToPtr(f, a, false);
        try
        {
            var v = new VRAAG { scherm = 2, soort = 1, bestand = a };
            v.cb = (uint)Marshal.SizeOf(v);
            b = Marshal.AllocHGlobal((int)v.cb);
            Marshal.StructureToPtr(v, b, false);
            int r = WinVerifyTrust(new IntPtr(-1), new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"), b);
            if (r != 0)
            {
                Log("Handtekening: 0x" + r.ToString("X8"));
                return false;
            }
            string wie = X509Certificate.CreateFromSignedFile(p).Subject;
            Log("Getekend door: " + wie);
            return (", " + wie + ",").Contains(", O=Microsoft Corporation,");
        }
        catch (Exception e)
        {
            Log("Handtekening: " + e.Message);
            return false;
        }
        finally
        {
            Marshal.DestroyStructure(a, typeof(BESTAND));
            Marshal.FreeHGlobal(a);
            if (b != IntPtr.Zero) Marshal.FreeHGlobal(b);
        }
    }

    void HaalWebView()
    {
        string GEEN = Taal.T("DIXOS heeft een gratis onderdeel van Microsoft nodig (WebView2), "
            + "en dat ophalen lukt nu niet. Controleer je internet en "
            + "probeer het nog eens.", "DIXOS needs a free Microsoft component (WebView2), and getting it fails right now. Check your internet and try again.");
        string url = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
#if PROEF
        url = Environment.GetEnvironmentVariable("DIXOS_GEENWEBVIEW");
#endif
        string map = Path.Combine(Path.GetTempPath(), "DIXOS-" + Guid.NewGuid().ToString("N")),
            p = Path.Combine(map, "MicrosoftEdgeWebview2Setup.exe");
        Directory.CreateDirectory(map);
        try
        {
            try
            {
                var r = WebRequest.Create(url);
                r.Timeout = 30000;
                using (var a = r.GetResponse())
                using (var s = a.GetResponseStream())
                using (var f = File.Create(p)) s.CopyTo(f);
            }
            catch (Exception e)
            {
                Log("Ophalen: " + e.Message);
                throw new Melding(GEEN);
            }
            if (!VanMicrosoft(p))
                throw new Melding(Taal.T("Het onderdeel dat ik ophaalde komt niet aantoonbaar van "
                    + "Microsoft. Voor de zekerheid heb ik het niet gestart. Probeer "
                    + "het later nog eens, op je eigen internet.", "The component I downloaded cannot be verified as coming from Microsoft. To be safe I did not run it. Try again later, on your own internet."));
#if PROEF
            Log("Proef: hier zou WebView2 worden geinstalleerd");
            return;
#else
            Stap(Taal.T("Onderdeel van Microsoft installeren. Dit kan een minuut duren", "Installing the Microsoft component. This can take a minute"), 14);
            int c = Draai(p, "/silent /install", 600000);
            Log("WebView2: code " + c);
            for (int i = 0; i < 20 && !Pc.WebView; i++) Thread.Sleep(500);
            if (!Pc.WebView) throw new Melding(GEEN);
#endif
        }
        finally
        {
            try
            {
                File.Delete(p);
                Directory.Delete(map);
            }
            catch { }
        }
    }

    // ---- Inlogscherm en achtergrond ----
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(uint wat, uint n, string pad, uint vlag);

    const string BUREAU = @"Control Panel\Desktop",
        SPOT = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
        SPOTNAAM = "RotatingLockScreenEnabled";

    static string Vooraf(string map) { return Path.Combine(map, "gegevens", "vooraf"); }

    static Dictionary<string, string> Onthouden(string map)
    {
        var d = new Dictionary<string, string>();
        try
        {
            string p = Path.Combine(Vooraf(map), "vooraf.txt");
            if (File.Exists(p))
                foreach (var r in File.ReadAllLines(p))
                {
                    int i = r.IndexOf('=');
                    if (i > 0) d[r.Substring(0, i)] = r.Substring(i + 1);
                }
        }
        catch { }
        return d;
    }

    static void Onthoud(string map, Dictionary<string, string> d)
    {
        Directory.CreateDirectory(Vooraf(map));
        File.WriteAllLines(Path.Combine(Vooraf(map), "vooraf.txt"), d.Select(x => x.Key + "=" + x.Value));
    }

    static string Reg(string naam)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(BUREAU)) return k.GetValue(naam) as string ?? "";
    }

    static void Wacht(IAsyncInfo a)
    {
        for (int i = 0; a.Status == AsyncStatus.Started; i++)
        {
            if (i > 1500) throw new TimeoutException("Windows gaf geen antwoord");
            Thread.Sleep(20);
        }
        if (a.Status == AsyncStatus.Error) throw a.ErrorCode;
    }

    static void ZetInlog(string pad)
    {
        var f = StorageFile.GetFileFromPathAsync(pad);
        Wacht(f);
        Wacht(LockScreen.SetImageFileAsync(f.GetResults()));
    }

    static byte[] InlogNu()
    {
        using (var s = LockScreen.GetImageStream())
        using (var r = new DataReader(s.GetInputStreamAt(0)))
        {
            Wacht(r.LoadAsync((uint)s.Size));
            var b = new byte[r.UnconsumedBufferLength];
            r.ReadBytes(b);
            return b;
        }
    }

    // Windows-spotlight (elke dag een andere foto op het vergrendelscherm) staat op veel pc's aan en zou ons plaatje
    // weer vervangen
    static string Spotlight
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(SPOT))
            {
                var x = k == null ? null : k.GetValue(SPOTNAAM);
                return x == null ? "" : x.ToString();
            }
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(SPOT))
                k.SetValue(SPOTNAAM, value == "1" ? 1 : 0, RegistryValueKind.DWord);
        }
    }

    static void ZetAchtergrond(string pad, string stijl, string tegel)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(BUREAU, true))
        {
            k.SetValue("WallpaperStyle", stijl);
            k.SetValue("TileWallpaper", tegel);
        }
        SystemParametersInfo(20, 0, pad, 3);
    }

    void Kleed(string map, Keuzes k)
    {
        int w, h;
        double s;
        Pc.Scherm(out w, out h, out s);
        var oud = Onthouden(map);
        if (k.Inlog)
            try
            {
                string p = Path.Combine(map, "gegevens", "inlogscherm.png");
                Directory.CreateDirectory(Vooraf(map));
                if (!oud.ContainsKey("inlog"))
                {
                    oud["inlog"] = "";
                    oud["spotlight"] = Spotlight;
                    try
                    {
                        var u = LockScreen.OriginalImageFile;
                        if (u != null && u.IsFile) oud["inlogbestand"] = u.LocalPath;
                    }
                    catch { }
                    try
                    {
                        var x = InlogNu();
                        if (x.Length > 1000)
                        {
                            string o = Path.Combine(Vooraf(map), "inlog" + (x[0] == 0x89 ? ".png" : ".jpg"));
                            File.WriteAllBytes(o, x);
                            oud["inlog"] = o;
                        }
                    }
                    catch (Exception e)
                    {
                        Log("Oud inlogplaatje: " + e.Message);
                    }
                    Onthoud(map, oud);
                }
                Plaat.Bewaar(Plaat.Inlog(w, h, s, !Pc.Windows11), p);
                ZetInlog(p);
                if (oud.ContainsKey("spotlight") && oud["spotlight"] != "0") Spotlight = "0";
                Log("Inlogscherm: " + w + "x" + h + " op " + Math.Round(s * 100) + "%");
            }
            catch (Exception e)
            {
                Log("Inlogscherm: " + e);
                Opmerkingen.Add(Taal.T("Het inlogscherm kon ik op deze pc niet veranderen. De rest werkt gewoon.", "I could not change the lock screen on this PC. Everything else works."));
            }
        if (k.Achtergrond)
            try
            {
                string p = Path.Combine(map, "gegevens", "achtergrond.png");
                if (!oud.ContainsKey("achtergrond"))
                {
                    oud["achtergrond"] = Reg("WallPaper");
                    oud["stijl"] = Reg("WallpaperStyle");
                    oud["tegel"] = Reg("TileWallpaper");
                    Onthoud(map, oud);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                Plaat.Bewaar(Plaat.Achtergrond(w, h, 1.5), p);
                ZetAchtergrond(p, "10", "0");
            }
            catch (Exception e)
            {
                Log("Achtergrond: " + e);
                Opmerkingen.Add(Taal.T("De achtergrond kon ik op deze pc niet veranderen. De rest werkt gewoon.", "I could not change the wallpaper on this PC. Everything else works."));
            }
    }

    // Alleen terugzetten als het nog ons plaatje is; heeft iemand er zelf iets anders neergezet, dan blijft dat
    static void KleedUit(string map)
    {
        var oud = Onthouden(map);
        string o;
        if (oud.TryGetValue("achtergrond", out o))
            try
            {
                if (Reg("WallPaper").StartsWith(map + "\\", StringComparison.OrdinalIgnoreCase))
                    ZetAchtergrond(
                        o != "" && File.Exists(o)
                            ? o
                            : o == ""
                            ? ""
                            : Path.Combine(
                                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                                @"Web\Wallpaper\Windows\img0.jpg"),
                        oud.ContainsKey("stijl") && oud["stijl"] != "" ? oud["stijl"] : "10",
                        oud.ContainsKey("tegel") && oud["tegel"] != "" ? oud["tegel"] : "0");
            }
            catch (Exception e)
            {
                Log("Achtergrond terug: " + e.Message);
            }
        if (oud.TryGetValue("inlog", out o))
            try
            {
                var nu = LockScreen.OriginalImageFile;
                Log("Inlogscherm is nu: " + nu);
                if (nu != null && nu.IsFile && !nu.LocalPath.StartsWith(map + "\\", StringComparison.OrdinalIgnoreCase))
                    return;
                string zelf;
                if (oud.TryGetValue("inlogbestand", out zelf) && File.Exists(zelf)) o = zelf;
                if (o == "" || !File.Exists(o))
                    o = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        @"Web\Screen\img100.jpg");
                if (File.Exists(o)) ZetInlog(o);
                if (oud.ContainsKey("spotlight") && oud["spotlight"] == "1") Spotlight = "1";
            }
            catch (Exception e)
            {
                Log("Inlogscherm terug: " + e.Message);
            }
    }

    // ---- Mac-balkje: Seelen UI, via het installatieprogramma van Windows zelf (winget) ----
    void Balkje(string map)
    {
        if (Pc.Seelen)
        {
            Log("Seelen UI staat er al");
            return;
        }
        string p = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "com.seelen.seelen-ui",
            "settings.json");
        // Alleen als het programma hier nog nooit instellingen heeft gehad: balk en dock aan en vanzelf verborgen, de
        // eigen achtergronden en vensterindeling uit
        try
        {
            if (!File.Exists(p))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("seelen.json"))
                using (var f = File.Create(p)) s.CopyTo(f);
            }
        }
        catch (Exception e)
        {
            Log("Instellingen Mac-balkje: " + e.Message);
        }
        string winget = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WindowsApps\winget.exe");
        int c = -3;
        if (File.Exists(winget))
        {
            foreach (var soort in new[] { " --installer-type msix", "" })
            {
                c = Draai(
                    winget,
                    "install --id Seelen.SeelenUI --exact --source winget"
                        + soort
                        + " --silent --accept-package-agreements --accept-source-agreements --disable-interactivity",
                    900000);
                Log("winget" + soort + ": code " + c);
                if (c == 0 || Pc.Seelen) break;
            }
        }
        for (int i = 0; i < 20 && c == 0 && !Pc.Seelen; i++) Thread.Sleep(500);
        if (Pc.Seelen)
        {
            var d = Onthouden(map);
            d["balkje"] = "1";
            Onthoud(map, d);
            Open("explorer.exe", "shell:AppsFolder\\" + Pc.SEELEN + "!App");
            Opmerkingen.Add(Taal.T("Het balkje onderin is geïnstalleerd. Windows kan daarvoor "
                + "één keer om toestemming vragen (Seelen UI). Ga met je muis "
                + "naar de onderkant van je scherm om het te zien.", "The bar at the bottom is installed. Windows may ask for permission once (Seelen UI). Move your mouse to the bottom of your screen to see it."));
            return;
        }
        Opmerkingen.Add(Taal.T("Het Mac-balkje ophalen lukte niet vanzelf. Ik heb de pagina "
            + "in de Microsoft Store geopend; daar kun je het gratis installeren.", "Getting the Mac-style bar did not work by itself. I opened its page in the Microsoft Store; you can install it there for free."));
        Open("ms-windows-store://pdp/?PFN=" + Pc.SEELEN, "");
    }
#if PROEF
    public void WingetProef()
    {
        string w = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WindowsApps\winget.exe");
        Log("winget is er: " + File.Exists(w) + ", balkje staat er: " + Pc.Seelen);
        foreach (var soort in new[] { " --installer-type msix", "" })
            Log("winget show"
                + soort
                + ": code "
                + Draai(
                    w,
                    "show --id Seelen.SeelenUI --exact --source winget"
                        + soort
                        + " --accept-source-agreements --disable-interactivity",
                    60000));
        Log("winget onbekend programma: code "
            + Draai(
                w,
                "show --id Dixos.BestaatNiet --exact --source winget --accept-source-agreements "
                    + "--disable-interactivity",
                60000));
    }
#endif
    static void Open(string wat, string opdracht)
    {
        try
        {
            Process.Start(new ProcessStartInfo(wat, opdracht) { UseShellExecute = true });
        }
        catch (Exception e)
        {
            Log("Openen: " + e.Message);
        }
    }

    // Als gewone gebruiker starten, ook als het installatieprogramma zelf als beheerder draait
    public static void Start(string map)
    {
        string e = Path.Combine(map, EXE);
        if (Pc.Beheerder) Open("explorer.exe", "\"" + e + "\""); else Open(e, "");
    }

    // ---- Verwijderen ----
    public void Verwijder(string map, bool bewaren)
    {
        var lijst = Lees(map);
        if (lijst.Count == 0 || !File.Exists(Path.Combine(map, EXE)))
        {
            Registry.CurrentUser.DeleteSubKeyTree(SLEUTEL, false);
            throw new Melding(Taal.T("Hier staat geen DIXOS meer. De regel in de lijst met programma's is weggehaald.", "DIXOS is no longer here. Its entry in the list of apps has been removed."));
        }
        Log("Verwijderen uit " + map + (bewaren ? ", indeling bewaren" : ""));
        bool balkje = Onthouden(map).ContainsKey("balkje");
        Stap(Taal.T("DIXOS afsluiten", "Closing DIXOS"), 6);
        Sluit(map);
        Stap(Taal.T("Windows terugzetten zoals het was", "Restoring Windows"), 20);
        if (!PROEF) Draai(Path.Combine(map, EXE), "--opruimen", 30000);
        KleedUit(map);
        Stap(Taal.T("Bestanden weghalen", "Removing files"), 50);
        foreach (var r in lijst.Keys)
        {
            string p = Binnen(map, r);
            if (p != null)
                Probeer(() =>
                {
                    if (File.Exists(p)) File.Delete(p);
                });
        }
        string g = Path.Combine(map, "gegevens");
        if (Directory.Exists(g))
            foreach (var m in bewaren
                ? new[] { Path.Combine(g, "webview"), Path.Combine(g, "beeld"), Path.Combine(g, "vooraf") }
                : new[] { g })
                try
                {
                    if (Directory.Exists(m)) Probeer(() => Directory.Delete(m, true));
                }
                catch (Exception e)
                {
                    Log("Weghalen: " + e.Message);
                }
        foreach (var n in new[] { LIJST, WEG })
            try
            {
                Probeer(() =>
                {
                    string p = Path.Combine(map, n);
                    if (File.Exists(p)) File.Delete(p);
                });
            }
            catch (Exception e)
            {
                Log("Weghalen: " + e.Message);
            }
        foreach (var m in lijst.Keys
            .Select(r => Path.GetDirectoryName(r))
            .SelectMany(Ouders)
            .Distinct()
            .OrderByDescending(m => m.Length)
            .Concat(new[] { "" }))
            try
            {
                string p = m == "" ? map : Binnen(map, m);
                if (p != null
                    && Directory.Exists(p)
                    && !Directory.EnumerateFileSystemEntries(p).Any())
                    Directory.Delete(p);
            }
            catch { }
        foreach (var l in new[] { Path.Combine(Programmas, NAAM + ".lnk"), Path.Combine(Bureau, NAAM + ".lnk") })
            try
            {
                if (string.Equals(Doel(l), Path.Combine(map, EXE), StringComparison.OrdinalIgnoreCase)) File.Delete(l);
            }
            catch { }
        Registry.CurrentUser.DeleteSubKeyTree(SLEUTEL, false);
        if (balkje)
            Opmerkingen.Add(Taal.T("Het Mac-balkje (Seelen UI) is een eigen programma. Wil "
                + "je dat ook weg, dan kan dat bij Instellingen, Apps.", "The Mac-style bar (Seelen UI) is a separate program. If you want it gone too, remove it in Settings, Apps."));
        if (bewaren && Directory.Exists(g)) Opmerkingen.Add(Taal.T("Je indeling staat nog in ", "Your layout is still in ") + g + ".");
        Stap(Taal.T("Klaar", "Done"), 100);
    }

    static IEnumerable<string> Ouders(string m)
    {
        while (!string.IsNullOrEmpty(m))
        {
            yield return m;
            m = Path.GetDirectoryName(m);
        }
    }
}
