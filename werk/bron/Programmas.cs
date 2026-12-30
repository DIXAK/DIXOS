using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Lijst van programma's en games, hun pictogrammen, en het openen ervan
class Programmas
{
    [StructLayout(LayoutKind.Sequential)] struct MAAT
    {
        public int w, h;
    }

    [StructLayout(LayoutKind.Sequential)] struct BITMAP
    {
        public int soort, w, h, stap;
        public short vlakken, bits;
        public IntPtr data;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBeeld
    {
        [PreserveSig] int GetImage(MAAT m, int vlag, out IntPtr h);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(
        string pad,
        IntPtr bc,
        [MarshalAs(UnmanagedType.LPStruct)] Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IBeeld uit);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr p, int f, StringBuilder s, ref int n);

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint r, bool e, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);

    readonly Kern kern;
    readonly BlockingCollection<Action> werk = new BlockingCollection<Action>();

    readonly ConcurrentDictionary<string, string> url = new ConcurrentDictionary<string, string>(),
        namen = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        doelen = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        logos = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    readonly string beeld;
    public readonly string SteamMap, SteamBeeld;
    string vorigP, vorigG;

    static readonly HashSet<string> WEGLATEN = new HashSet<string>
    {
        "228980",
        "431960",
        "1812620",
        "250820",
        "613220",
        "480"
    };

    static readonly Regex ROMMEL = new Regex(
        @"\b(uninstall\w*|readme|read me|release notes|changelog|licen[sc]e|documentation|user "
            + @"guide|manual|faqs?|website|web site|homepage|support|help)\b|verwijder|installatie "
            + @"ongedaan|licentie|handleiding|^DIXOS (Home|OS)$",
        RegexOptions.IgnoreCase);

    public Programmas(Kern k)
    {
        kern = k;
        beeld = Path.Combine(Kern.Gegevens, "beeld");
        string s = null;
        try
        {
            s = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                "SteamPath",
                null) as string;
        }
        catch { }
        if (string.IsNullOrEmpty(s) || !Directory.Exists(s))
            s = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        SteamMap = s.Replace('/', '\\');
        SteamBeeld = Path.Combine(SteamMap, "appcache", "librarycache");
    }

    public void Start()
    {
        var t = new Thread(() =>
        {
            foreach (var a in werk.GetConsumingEnumerable())
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    Log.Schrijf("Programma's: " + e.Message);
                }
        }) { IsBackground = true, Name = "Programma's", Priority = ThreadPriority.BelowNormal };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        werk.Add(LeesGames);
        werk.Add(LeesApps);
        if (kern.Inlog) Kern.Later(60000, () => werk.Add(LeesApps));
        int n = 0;
        var k = new System.Windows.Forms.Timer { Interval = 180000 };
        k.Tick += (s, e) =>
        {
            if (!kern.IetsZichtbaar) return;
            werk.Add(LeesGames);
            if (++n % 10 == 0) werk.Add(LeesApps);
        };
        k.Start();
    }

    public void VersGames() { werk.Add(LeesGames); }

    public string NaamVan(string id)
    {
        string n;
        return namen.TryGetValue(id, out n) ? n : null;
    }

    static string Hash(string s)
    {
        using (var m = MD5.Create())
            return BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(s)))
                .Replace("-", "")
                .Substring(0, 16)
                .ToLowerInvariant();
    }

    void LeesApps()
    {
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        var l = new List<KeyValuePair<string, string>>();
        var gezien = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items())
        {
            string n = i.Name, p = i.Path;
            if (string.IsNullOrEmpty(n)
                || string.IsNullOrEmpty(p)
                || Regex.IsMatch(p, "^https?://", RegexOptions.IgnoreCase)
                || ROMMEL.IsMatch(n))
                continue;
            string d = null;
            try { d = i.ExtendedProperty("System.Link.TargetParsingPath") as string; } catch { }
            if (!string.IsNullOrEmpty(d)
                && Regex.IsMatch(d, @"^[A-Za-z]:\\")
                && !File.Exists(d)
                && !Directory.Exists(d))
                continue; // programma bestaat niet meer
            if (!gezien.Add(n)) continue;
            l.Add(new KeyValuePair<string, string>(p, n));
            namen[p] = n;
            if (!string.IsNullOrEmpty(d)) doelen[p] = d;
            try
            {
                string lp = i.ExtendedProperty("System.Tile.SmallLogoPath") as string,
                    ip = i.ExtendedProperty("System.AppUserModel.PackageInstallPath") as string;
                if (!string.IsNullOrEmpty(lp) && !string.IsNullOrEmpty(ip))
                {
                    string b = BesteLogo(ip, lp);
                    if (b != null) logos[p] = b;
                }
            }
            catch { }
        }
        Marshal.FinalReleaseComObject(sh);
        string j =
            Kern.Js.Serialize(new
            {
                t = "programmas",
                lijst = l.OrderBy(x => x.Value, StringComparer.CurrentCultureIgnoreCase)
                    .Select(x => new { id = x.Key, naam = x.Value })
                    .ToArray()
            });
        if (j == vorigP) return;
        vorigP = j;
        kern.StuurTekst("programmas", j);
    }

    // ---- Pictogrammen ----
    // Apps uit de Store hebben hun logo in veel maten; neem de grootste zonder gekleurd vlak erachter
    static string BesteLogo(string map, string logo)
    {
        string vol = Path.Combine(map, logo),
            m = Path.GetDirectoryName(vol),
            b = Path.GetFileNameWithoutExtension(vol),
            x = Path.GetExtension(vol);
        if (!Directory.Exists(m)) return null;
        string beste = null;
        double top = -1;
        foreach (var f in Directory.EnumerateFiles(m, b + "*" + x, SearchOption.AllDirectories))
        {
            string r = f.Substring(m.Length).ToLowerInvariant(), n = Path.GetFileName(f).ToLowerInvariant();
            if (n != (b + x).ToLowerInvariant() && !n.StartsWith(b.ToLowerInvariant() + ".")) continue;
            if (r.Contains("contrast-") || r.Contains("theme-light") || r.Contains("lightunplated")) continue;
            var t = Regex.Match(r, @"targetsize-(\d+)");
            var s = Regex.Match(r, @"scale-(\d+)");
            double maat = t.Success
                ? int.Parse(t.Groups[1].Value)
                : s.Success
                ? 44 * int.Parse(s.Groups[1].Value) / 100.0
                : 44;
            double punten = Math.Min(maat, 256) + (r.Contains("altform-unplated") && maat >= 48 ? 1000 : 0);
            if (punten > top)
            {
                top = punten;
                beste = f;
            }
        }
        return beste;
    }

    public void Iconen(string[] ids, Venster v)
    {
        for (int i = 0; i < ids.Length; i += 6)
        {
            var deel = ids.Skip(i).Take(6).ToArray();
            werk.Add(() =>
            {
                var u = new Dictionary<string, string>();
                foreach (var id in deel)
                {
                    string a = IcoonUrl(id, true);
                    if (a != null) u[id] = a;
                }
                if (u.Count > 0) v.Post(Kern.Js.Serialize(new { t = "iconen", lijst = u }));
            });
        }
    }

    public string IcoonUrl(string id, bool app)
    {
        string u;
        if (url.TryGetValue(id, out u)) return u;
        string naam = "ic4-" + Hash(id) + ".png", pad = Path.Combine(beeld, naam);
        try
        {
            if (!File.Exists(pad) || (DateTime.Now - File.GetLastWriteTime(pad)).TotalDays > 30)
            {
                string lg = null;
                if (app) logos.TryGetValue(id, out lg);
                using (var b = lg != null && File.Exists(lg)
                    ? Logo(lg)
                    : Icoon(app && !File.Exists(id) ? "shell:AppsFolder\\" + id : id))
                {
                    if (b == null) return null;
                    b.Save(pad, ImageFormat.Png);
                }
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Pictogram: " + e.Message);
            if (!File.Exists(pad)) return null;
        }
        return url[id] = "https://beeld.example/" + naam;
    }

    static Bitmap Icoon(string pad)
    {
        IBeeld f;
        SHCreateItemFromParsingName(pad, IntPtr.Zero, typeof(IBeeld).GUID, out f);
        try
        {
            var g = Haal(f, 256);
            if (g == null) return null;
            var r = Rand(g, 0);
            if (r.IsEmpty)
            {
                g.Dispose();
                return null;
            }
            // Alleen een klein pictogram beschikbaar (Windows zet het dan verloren in een groot kader): scherpe kleine
            // versie op een eigen vlak
            var bin = Rand(g, 10);
            if (Math.Max(r.Width, r.Height) <= 64 || !bin.IsEmpty && Math.Max(bin.Width, bin.Height) <= 80)
            {
                var k = Haal(f, 48);
                if (k != null)
                {
                    var q = Rand(k, 0);
                    if (!q.IsEmpty)
                    {
                        g.Dispose();
                        using (k) return OpVlak(k, q);
                    }
                }
            }
            using (g) return Passend(g, r);
        }
        finally
        {
            Marshal.ReleaseComObject(f);
        }
    }

    static Bitmap Logo(string pad)
    {
        using (var o = new Bitmap(pad))
        using (var g = new Bitmap(o.Width, o.Height, PixelFormat.Format32bppArgb))
        {
            using (var t = Graphics.FromImage(g))
                t.DrawImage(o, new Rectangle(0, 0, o.Width, o.Height), 0, 0, o.Width, o.Height, GraphicsUnit.Pixel);
            var r = Rand(g, 0);
            return r.IsEmpty ? null : Passend(g, r);
        }
    }

    static Bitmap Passend(Bitmap g, Rectangle r)
    {
        int m = Math.Max(r.Width, r.Height), doel = Math.Min(192, m);
        var uit = new Bitmap(doel, doel, PixelFormat.Format32bppArgb);
        Teken(uit, g, r, doel);
        return uit;
    }

    static void Teken(Bitmap uit, Bitmap g, Rectangle r, float maat)
    {
        using (var t = Graphics.FromImage(uit))
        {
            t.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            t.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            float s = maat / Math.Max(r.Width, r.Height);
            t.DrawImage(
                g,
                new RectangleF(
                    (uit.Width - r.Width * s) / 2,
                    (uit.Height - r.Height * s) / 2,
                    r.Width * s,
                    r.Height * s),
                r,
                GraphicsUnit.Pixel);
        }
    }

    static Bitmap OpVlak(Bitmap g, Rectangle r)
    {
        const int M = 192, H = 46;
        var uit = new Bitmap(M, M, PixelFormat.Format32bppArgb);
        using (var t = Graphics.FromImage(uit))
        using (var p = new System.Drawing.Drawing2D.GraphicsPath())
        {
            t.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            p.AddArc(1, 1, H * 2, H * 2, 180, 90);
            p.AddArc(M - 2 - H * 2, 1, H * 2, H * 2, 270, 90);
            p.AddArc(M - 2 - H * 2, M - 2 - H * 2, H * 2, H * 2, 0, 90);
            p.AddArc(1, M - 2 - H * 2, H * 2, H * 2, 90, 90);
            p.CloseFigure();
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(
                new Rectangle(0, 0, M, M),
                Color.FromArgb(78, 255, 255, 255),
                Color.FromArgb(26, 255, 255, 255),
                65f))
                t.FillPath(b, p);
            using (var l = new Pen(Color.FromArgb(56, 255, 255, 255), 2)) t.DrawPath(l, p);
        }
        Teken(uit, g, r, 112);
        return uit;
    }

    static Bitmap Haal(IBeeld f, int m)
    {
        IntPtr h;
        if (f.GetImage(new MAAT { w = m, h = m }, 4, out h) != 0
            && f.GetImage(new MAAT { w = m, h = m }, 0, out h) != 0)
            return null;
        IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(BITMAP)));
        try
        {
            N.GetObject(h, Marshal.SizeOf(typeof(BITMAP)), p);
            var b = (BITMAP)Marshal.PtrToStructure(p, typeof(BITMAP));
            if (b.bits != 32 || b.data == IntPtr.Zero) return Image.FromHbitmap(h);
            using (var t = new Bitmap(b.w, b.h, -b.stap, PixelFormat.Format32bppPArgb, b.data + (b.h - 1) * b.stap))
            {
                var u = new Bitmap(b.w, b.h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(u)) g.DrawImageUnscaled(t, 0, 0);
                return u;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(p);
            N.DeleteObject(h);
        }
    }

    static unsafe Rectangle Rand(Bitmap b, int rand)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int l = b.Width, t = b.Height, r = -1, o = -1;
        for (int y = rand; y < b.Height - rand; y++)
        {
            byte* p = (byte*)d.Scan0 + y * d.Stride;
            for (int x = rand; x < b.Width - rand; x++)
                if (p[x * 4 + 3] > 24)
                {
                    if (x < l) l = x;
                    if (x > r) r = x;
                    if (y < t) t = y;
                    if (y > o) o = y;
                }
        }
        b.UnlockBits(d);
        return r < 0 ? Rectangle.Empty : Rectangle.FromLTRB(l, t, r + 1, o + 1);
    }

    // ---- Games ----
    class Vdf : Dictionary<string, object>
    {
        public Vdf() : base(StringComparer.OrdinalIgnoreCase) { }

        public Vdf Vak(string k)
        {
            object o;
            return TryGetValue(k, out o) ? o as Vdf : null;
        }

        public string T(string k)
        {
            object o;
            return TryGetValue(k, out o) ? o as string ?? "" : "";
        }
    }

    static Vdf LeesVdf(string pad)
    {
        string s = File.ReadAllText(pad);
        int i = 0;
        var wortel = new Vdf();
        var stapel = new Stack<Vdf>();
        stapel.Push(wortel);
        string sl = null;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '"')
            {
                var b = new StringBuilder();
                i++;
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length) i++;
                    b.Append(s[i++]);
                }
                i++;
                if (sl == null)
                    sl = b.ToString();
                else
                {
                    stapel.Peek()[sl] = b.ToString();
                    sl = null;
                }
            }
            else if (c == '{')
            {
                var v = new Vdf();
                if (sl != null) stapel.Peek()[sl] = v;
                stapel.Push(v);
                sl = null;
                i++;
            }
            else if (c == '}')
            {
                if (stapel.Count > 1) stapel.Pop();
                sl = null;
                i++;
            }
            else if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
            {
                while (i < s.Length && s[i] != '\n') i++;
            }
            else i++;
        }
        return wortel;
    }

    static long L(string s)
    {
        long v;
        return long.TryParse(s, out v) ? v : 0;
    }

    string Plaat(string appid, params string[] n)
    {
        string m = Path.Combine(SteamBeeld, appid);
        if (!Directory.Exists(m)) return null;
        foreach (var x in n)
        {
            string p = Path.Combine(m, x);
            if (!File.Exists(p)) p = Directory.EnumerateFiles(m, x, SearchOption.AllDirectories).FirstOrDefault();
            if (p != null)
                return "https://steam.example/"
                    + string.Join("/", p.Substring(SteamBeeld.Length + 1).Split('\\').Select(Uri.EscapeDataString));
        }
        return null;
    }

    void LeesGames()
    {
        var uit = new List<object>();
        var tijd = new Dictionary<string, long[]>();
        try
        {
            string um = Path.Combine(SteamMap, "userdata");
            if (Directory.Exists(um))
                foreach (var u in Directory.GetDirectories(um))
                {
                    string f = Path.Combine(u, "config", "localconfig.vdf");
                    if (!File.Exists(f)) continue;
                    var w = LeesVdf(f).Vak("UserLocalConfigStore");
                    foreach (var k in new[] { "Software", "Valve", "Steam", "apps" }) w = w == null ? null : w.Vak(k);
                    if (w != null)
                        foreach (var a in w)
                        {
                            var v = a.Value as Vdf;
                            if (v == null) continue;
                            long[] o;
                            if (!tijd.TryGetValue(a.Key, out o)) tijd[a.Key] = o = new long[2];
                            o[0] = Math.Max(o[0], L(v.T("LastPlayed")));
                            o[1] += L(v.T("Playtime"));
                        }
                }
        }
        catch (Exception e)
        {
            Log.Schrijf("Speeltijd: " + e.Message);
        }
        var bieb = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SteamMap };
        try
        {
            var v = LeesVdf(Path.Combine(SteamMap, "steamapps", "libraryfolders.vdf")).Vak("libraryfolders");
            if (v != null)
                foreach (var x in v.Values.OfType<Vdf>())
                    if (x.T("path") != "") bieb.Add(x.T("path").TrimEnd('\\'));
        }
        catch { }
        foreach (var b in bieb)
        {
            string m = Path.Combine(b, "steamapps");
            if (!Directory.Exists(m)) continue;
            foreach (var f in Directory.GetFiles(m, "appmanifest_*.acf"))
                try
                {
                    var a = LeesVdf(f).Vak("AppState");
                    string id = a.T("appid");
                    if (WEGLATEN.Contains(id) || (L(a.T("StateFlags")) & 4) == 0) continue;
                    long[] t;
                    tijd.TryGetValue(id, out t);
                    uit.Add(new
                    {
                        id = "steam:" + id,
                        naam = a.T("name"),
                        laatst = Math.Max(L(a.T("LastPlayed")), t == null ? 0 : t[0]),
                        uren = t == null ? 0 : (int)Math.Round(t[1] / 60.0),
                        poster = Plaat(id, "library_600x900.jpg", "library_capsule.jpg"),
                        held = Plaat(id, "library_hero.jpg"),
                        logo = Plaat(id, "logo.png")
                    });
                }
                catch (Exception e)
                {
                    Log.Schrijf("Game: " + e.Message);
                }
        }
        try
        {
            string em = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            if (Directory.Exists(em))
                foreach (var f in Directory.GetFiles(em, "*.item"))
                {
                    var a = Kern.Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
                    Func<string, string> g = k =>
                    {
                        object o;
                        return a.TryGetValue(k, out o) && o != null ? o.ToString() : "";
                    };
                    string an = g("AppName"),
                        hoofd = g("MainGameAppName"),
                        plek = g("InstallLocation"),
                        exe = Path.Combine(plek, g("LaunchExecutable").Replace('/', '\\'));
                    if (an == ""
                        || g("bIsApplication") != "True"
                        || (hoofd != "" && hoofd != an)
                        || !Directory.Exists(plek))
                        continue;
                    uit.Add(new
                    {
                        id = "epic:" + an,
                        naam = Regex.Replace(g("DisplayName"), "[®™©]", "").Trim(),
                        laatst = EpicTijd(an, plek),
                        uren = 0,
                        poster = (string)null,
                        held = (string)null,
                        logo = (string)null,
                        icoon = File.Exists(exe) ? IcoonUrl(exe, false) : null
                    });
                }
        }
        catch (Exception e)
        {
            Log.Schrijf("Epic: " + e.Message);
        }
        string j = Kern.Js.Serialize(new { t = "games", lijst = uit });
        if (j == vorigG) return;
        vorigG = j;
        kern.StuurTekst("games", j);
    }

    // Epic bewaart geen speeldatum die uit te lezen is; het logboek van de game zelf verraadt wanneer hij het laatst
    // draaide
    static long EpicTijd(string an, string plek)
    {
        var l = new List<string> { Path.Combine(plek, ".egstore") };
        if (an == "Fortnite")
            l.Insert(
                0,
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"FortniteGame\Saved\Logs\FortniteGame.log"));
        if (an == "Sugar")
            l.Insert(
                0,
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    @"My Games\Rocket League\TAGame\Logs\Launch.log"));
        foreach (var p in l)
            try
            {
                if (File.Exists(p) || Directory.Exists(p))
                    return (long)(File.GetLastWriteTimeUtc(p) - new DateTime(1970, 1, 1)).TotalSeconds;
            }
            catch { }
        return 0;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetKnownFolderPath(
        [MarshalAs(UnmanagedType.LPStruct)] Guid g,
        uint vlag,
        IntPtr wie,
        out IntPtr pad);

    // De map Downloads van Windows, of een eigen map (instelling downloads)
    string Downloads()
    {
        string s = kern.Alg("downloads") as string;
        if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) return s;
        IntPtr p;
        if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) != 0)
            return null;
        try
        {
            return Marshal.PtrToStringUni(p);
        }
        finally
        {
            Marshal.FreeCoTaskMem(p);
        }
    }

    // Met welke browser deze pc websites opent; die krijgt bij de eerste start de eerste tegel
    public static string Browser
    {
        get
        {
            try
            {
                return Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserCh"
                        + @"oice",
                    "ProgId",
                    null) as string;
            }
            catch
            {
                return null;
            }
        }
    }

    public object[] Mappen()
    {
        var l = new List<object>();
        Action<string, string> v = (n, p) =>
        {
            if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) l.Add(new { naam = n, pad = p });
        };
        v("Bureaublad", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        v("Downloads", Downloads());
        v("Documenten", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        v("Afbeeldingen", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        v("Video's", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        v("Muziek", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        foreach (var d in DriveInfo.GetDrives())
            if (d.DriveType == DriveType.Fixed && d.IsReady) v(d.Name.Substring(0, 1) + "-schijf", d.Name);
        return l.ToArray();
    }

    // De app Files lijkt op Finder. Staat hij op de pc, dan gaan mappen daarin open (uit te zetten bij Aanpassen).
    public static readonly string Files = VindFiles();

    static string VindFiles()
    {
        try
        {
            string p = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\files-stable.exe");
            return File.Exists(p) ? p : null;
        }
        catch
        {
            return null;
        }
    }

    // ---- Openen ----
    public void Open(string soort, string doel, bool controller)
    {
        if (string.IsNullOrEmpty(doel)) return;
        N.AllowSetForegroundWindow(-1);
        if (controller && soort != "game") kern.Ctl.VerwachtMuis();
        var t = new Thread(() =>
        {
            try
            {
                if (soort == "app")
                {
                    if (doel == "Spotify")
                    {
                        var k = namen.FirstOrDefault(x => x.Value == "Spotify");
                        if (k.Key != null) doel = k.Key;
                    }
                    string exe;
                    if (!doelen.TryGetValue(doel, out exe)) exe = File.Exists(doel) ? doel : null;
                    if (exe != null && NaarBestaand(exe)) return;
                    if (File.Exists(doel))
                        Process.Start(new ProcessStartInfo(doel)
                        {
                            UseShellExecute = true,
                            WorkingDirectory = Path.GetDirectoryName(doel)
                        });
                    else Process.Start("explorer.exe", "shell:AppsFolder\\" + doel);
                }
                else if (soort == "game")
                {
                    var d = doel.Split(new[] { ':' }, 2);
                    if (d.Length < 2 || !Regex.IsMatch(d[1], "^[A-Za-z0-9_.-]+$")) return;
                    Process.Start(d[0] == "steam"
                        ? "steam://rungameid/" + d[1]
                        : "com.epicgames.launcher://apps/" + d[1] + "?action=launch&silent=true");
                }
                else if (soort == "map")
                {
                    if (!Directory.Exists(doel))
                    {
                        kern.Meld("Deze map bestaat niet meer");
                        return;
                    }
                    var fs = kern.Alg("files");
                    if (Files != null && !(fs is bool && !(bool)fs))
                        try
                        {
                            Process.Start(new ProcessStartInfo(
                                Files,
                                doel.Length <= 3 ? doel : "\"" + doel.TrimEnd('\\') + "\"") { UseShellExecute = true });
                            return;
                        }
                        catch (Exception e)
                        {
                            Log.Schrijf("Files: " + e.Message);
                        }
                    Process.Start(new ProcessStartInfo(doel) { UseShellExecute = true });
                }
                else if (soort == "site")
                {
                    Uri u;
                    if (Uri.TryCreate(doel, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https"))
                        Process.Start(u.AbsoluteUri);
                }
                else if (soort == "bestand")
                {
                    if (!File.Exists(doel))
                    {
                        kern.Meld("Dit bestand bestaat niet meer");
                        return;
                    }
                    Process.Start(new ProcessStartInfo(doel)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(doel)
                    });
                }
            }
            catch (Exception e)
            {
                Log.Schrijf("Openen (" + soort + "): " + e.Message);
                kern.Meld("Openen is niet gelukt");
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    // Staat het programma al open, dan dat venster naar voren halen in plaats van een tweede te starten
    bool NaarBestaand(string exe)
    {
        IntPtr gevonden = IntPtr.Zero;
        var pids = new Dictionary<uint, bool>();
        N.EnumWindows((h, l) =>
        {
            if (!N.IsWindowVisible(h)
                || N.GetWindow(h, 4) != IntPtr.Zero
                || (N.ExStijl(h) & 0x80) != 0
                || N.Verhuld(h)
                || GetWindowTextLength(h) == 0)
                return true;
            uint p = N.Pid(h);
            bool ja;
            if (!pids.TryGetValue(p, out ja))
                pids[p] = ja = string.Equals(ProcesPad(p), exe, StringComparison.OrdinalIgnoreCase);
            if (!ja) return true;
            gevonden = h;
            return false;
        }, IntPtr.Zero);
        if (gevonden == IntPtr.Zero) return false;
        if (N.IsIconic(gevonden)) N.ShowWindowAsync(gevonden, 9);
        return N.SetForegroundWindow(gevonden) || true;
    }

    static string ProcesPad(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        try
        {
            var s = new StringBuilder(1024);
            int n = s.Capacity;
            return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : "";
        }
        finally
        {
            CloseHandle(p);
        }
    }
}
