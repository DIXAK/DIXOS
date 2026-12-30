using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// Haalt alleen het beeld van Wallpaper Engine op (nooit je vensters) en bepaalt daaruit de kleuren.
class Achtergrond
{
    class Bron
    {
        public Venster v;
        public IntPtr hwnd, dc, bmp, oud, bits;
        public int w, h;
        public int kw, kh;
        public int deel;
        public byte[] vorig;
        public long volgende;
        public double rust = 600;
        public float[] palet;
        public long paletTijd, zoekSinds = -1;
        public bool eerste = true;
        public bool wacht;
        public long gezien = -1, live = -1, bewaarOp = 20000;
        public string vast;

        public void Ruim()
        {
            if (dc != IntPtr.Zero)
            {
                N.SelectObject(dc, oud);
                N.DeleteObject(bmp);
                N.DeleteDC(dc);
                dc = IntPtr.Zero;
            }
        }
    }

    readonly List<Bron> bronnen = new List<Bron>();
    readonly Kern kern;
    HashSet<uint> wePids = new HashSet<uint>();
    long pidTijd;
    readonly Stopwatch klok = Stopwatch.StartNew();
    volatile bool stop;
    public volatile bool Pauze;
    public Action<string> NaPalet;
    public Achtergrond(Kern k) { kern = k; }
    // Vlak na het inloggen draait Wallpaper Engine nog niet. Tot die er is, laten we het laatst bewaarde beeld ervan
    // zien.
    public bool Straks;
    static string Pad(Venster v) { return Path.Combine(Kern.Gegevens, "beeld", "laatst-" + v.Soort + ".jpg"); }

    public void Voeg(Venster v)
    {
        if (Straks && File.Exists(Pad(v)))
            v.Achter = "https://beeld.example/laatst-" + v.Soort + ".jpg?" + File.GetLastWriteTimeUtc(Pad(v)).Ticks;
        lock (bronnen) bronnen.Add(new Bron { v = v, wacht = Straks });
    }

    void Overnemen(Bron b)
    {
        b.wacht = false;
        b.v.Achter = null;
        b.v.Post("{\"t\":\"achter\"}");
    }

    void Bewaar(Bron b)
    {
        try
        {
            string p = Pad(b.v), t = p + ".nieuw";
            using (var m = new Bitmap(b.w, b.h, b.w * 4, PixelFormat.Format32bppRgb, b.bits))
            using (var e = new EncoderParameters(1))
            {
                e.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                m.Save(t, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), e);
            }
            if (File.Exists(p)) File.Replace(t, p, null); else File.Move(t, p);
        }
        catch (Exception e)
        {
            Log.Schrijf("Beeld bewaren: " + e.Message);
        }
    }

    public void Vers()
    {
        lock (bronnen)
            foreach (var b in bronnen)
            {
                b.volgende = 0;
                b.eerste = true;
                b.hwnd = IntPtr.Zero;
                b.palet = null;
            }
    }

    public void Start()
    {
        var t = new Thread(Lus) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Achtergrond" };
        t.Start();
    }

    void Lus()
    {
        while (!stop)
        {
            Bron[] l;
            lock (bronnen) l = bronnen.ToArray();
            long nu = klok.ElapsedMilliseconds, straks = nu + 1000;
            foreach (var b in l)
            {
                if (Pauze || !b.v.Zichtbaar || b.v.Geheugen == IntPtr.Zero)
                {
                    continue;
                }
                if (nu >= b.volgende)
                {
                    try
                    {
                        Pak(b);
                    }
                    catch (Exception e)
                    {
                        Log.Schrijf("Achtergrond: " + e.Message);
                        b.volgende = klok.ElapsedMilliseconds + 5000;
                        b.Ruim();
                    }
                }
                straks = Math.Min(straks, b.volgende);
            }
            Thread.Sleep((int)Math.Max(40, Math.Min(500, straks - klok.ElapsedMilliseconds)));
        }
    }

    // Zoek het venster waarin Wallpaper Engine op dit scherm tekent
    IntPtr Zoek(Bron b)
    {
        if (klok.ElapsedMilliseconds - pidTijd > (b.wacht ? 700 : 15000) || wePids.Count == 0)
        {
            var s = new HashSet<uint>();
            foreach (var n in new[] { "wallpaper32", "wallpaper64" })
                foreach (var p in Process.GetProcessesByName(n))
                {
                    s.Add((uint)p.Id);
                    p.Dispose();
                }
#if PROEF
            if (Opstart.Nep) s.Clear();
#endif
            wePids = s;
            pidTijd = klok.ElapsedMilliseconds;
        }
        if (wePids.Count == 0) return IntPtr.Zero;
        IntPtr beste = IntPtr.Zero;
        long meest = 0;
        var vlak = b.v.Vlak;
        N.EnumWindows(delegate(IntPtr h, IntPtr x)
        {
            string k = N.Klasse(h);
            if (k != "WorkerW" && k != "Progman") return true;
            N.EnumChildWindows(h, delegate(IntPtr c, IntPtr y)
            {
                if (!wePids.Contains(N.Pid(c)) || !N.IsWindowVisible(c)) return true;
                N.RECT r;
                N.GetWindowRect(c, out r);
                if (r.W < 300 || r.H < 300) return true;
                var o = Rectangle.Intersect(vlak, Rectangle.FromLTRB(r.L, r.T, r.R, r.B));
                long m = (long)o.Width * o.Height;
                if (m > meest && r.W <= vlak.Width + 4 && r.H <= vlak.Height + 4)
                {
                    meest = m;
                    beste = c;
                }
                return true;
            }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        return meest > (long)vlak.Width * vlak.Height / 2 ? beste : IntPtr.Zero;
    }

    unsafe void Pak(Bron b)
    {
        if (b.hwnd == IntPtr.Zero || !N.IsWindow(b.hwnd) || !N.IsWindowVisible(b.hwnd)) b.hwnd = Zoek(b);
        bool we = b.hwnd != IntPtr.Zero && !N.IsHungAppWindow(b.hwnd);
        int w, h;
        if (b.wacht && !we)
        {
            if (klok.ElapsedMilliseconds > 150000)
                Overnemen(b);
            else if (b.palet != null)
            {
                b.volgende = klok.ElapsedMilliseconds + 400;
                return;
            }
        }
        // Wallpaper Engine draait wel maar tekent (nog) niet, bijvoorbeeld net na het wakker worden: het vorige beeld
        // even laten staan
        if (we || wePids.Count == 0 || b.wacht)
            b.zoekSinds = -1;
        else
        {
            long n0 = klok.ElapsedMilliseconds;
            if (b.zoekSinds < 0) b.zoekSinds = n0;
            if (n0 - b.zoekSinds < 25000)
            {
                b.volgende = n0 + 400;
                return;
            }
        }
        if (we)
        {
            N.RECT r;
            N.GetWindowRect(b.hwnd, out r);
            w = r.W;
            h = r.H;
        }
        else
        {
            var vk = b.v.Vlak;
            w = vk.Width;
            h = vk.Height;
        }
        Foto foto = null;
        if (we || b.wacht)
            b.vast = null;
        else
        {
            foto = Kies(b.v.Vlak);
            if (!b.eerste && b.vast == foto.sleutel && b.w == w && b.h == h)
            {
                b.volgende = klok.ElapsedMilliseconds + 4000;
                return;
            }
            b.vast = foto.sleutel;
        } // een gewone foto verandert niet: dan hoeft er ook niets opnieuw
        if (b.dc == IntPtr.Zero || b.w != w || b.h != h)
        {
            b.Ruim();
            var i = new N.BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            b.dc = N.CreateCompatibleDC(IntPtr.Zero);
            b.bmp = N.CreateDIBSection(b.dc, ref i, 0, out b.bits, IntPtr.Zero, 0);
            if (b.bmp == IntPtr.Zero)
            {
                N.DeleteDC(b.dc);
                b.dc = IntPtr.Zero;
                throw new Exception("geen geheugen voor beeld");
            }
            b.oud = N.SelectObject(b.dc, b.bmp);
            b.w = w;
            b.h = h;
            b.vorig = null;
        }
        var t = Stopwatch.StartNew();
        if (we)
        {
            if (!N.PrintWindow(b.hwnd, b.dc, 2))
            {
                b.hwnd = IntPtr.Zero;
                b.volgende = klok.ElapsedMilliseconds + 1500;
                return;
            }
        }
        else
        {
            using (var g = Graphics.FromHdc(b.dc))
                if (b.wacht)
                    try
                    {
                        using (var i = Image.FromFile(Pad(b.v))) g.DrawImage(i, 0, 0, w, h);
                    }
                    catch
                    {
                        Vast(g, Kies(b.v.Vlak), b.v.Vlak, w, h);
                    }
                else Vast(g, foto, b.v.Vlak, w, h);
        }
        // Verkleinen tot een kwart; het glas vervaagt het toch
        lock (b.v.Slot) Verklein(b, w, h, we, t);
    }

    unsafe void Verklein(Bron b, int w, int h, bool we, Stopwatch t)
    {
        if (b.v.Geheugen == IntPtr.Zero)
        {
            b.volgende = klok.ElapsedMilliseconds + 300;
            return;
        }
        int kw = w / 4, kh = h / 4;
        if ((ulong)(kw * kh * 8) > b.v.GeheugenMaat)
        {
            b.hwnd = IntPtr.Zero;
            b.volgende = klok.ElapsedMilliseconds + 1200;
            return;
        } /* schermen worden net opnieuw ingedeeld */
        b.kw = kw;
        b.kh = kh;
        b.deel ^= 1;
        long plek = b.deel * (long)kw * kh * 4;
        byte* uit = (byte*)b.v.Geheugen + plek;
        int* bron = (int*)b.bits;
        long licht = 0, n = 0;
        for (int y = 0; y < kh; y++)
        {
            int* a = bron + (y * 4 + 1) * w, c = bron + (y * 4 + 3) * w;
            int* o = (int*)(uit + y * kw * 4);
            for (int x = 0; x < kw; x++)
            {
                uint p = (uint)a[x * 4 + 1], q = (uint)a[x * 4 + 3], r = (uint)c[x * 4 + 1], s = (uint)c[x * 4 + 3];
                uint rb = ((p & 0xFF00FF) + (q & 0xFF00FF) + (r & 0xFF00FF) + (s & 0xFF00FF)) >> 2 & 0xFF00FF;
                uint gg = ((p & 0xFF00) + (q & 0xFF00) + (r & 0xFF00) + (s & 0xFF00)) >> 2 & 0xFF00;
                o[x] = (int)(rb | gg | 0xFF000000);
                if ((x & 15) == 0)
                {
                    licht += gg >> 8;
                    n++;
                }
            }
        }
        long nu = klok.ElapsedMilliseconds;
        if (we && licht / Math.Max(1, n) == 0 && b.eerste && !b.v.ZwartGezien)
        {
            b.v.ZwartGezien = true;
            b.volgende = nu + 400;
            return;
        } // nog niets getekend
        if (we && b.wacht)
        {
            if (b.gezien < 0) b.gezien = nu;
            if (licht / Math.Max(1, n) == 0 && nu - b.gezien < 8000)
            {
                b.volgende = nu + 300;
                return;
            }
        } // die laadt nog
        // Hoeveel verandert er? Een rustig beeld halen we minder vaak op
        int stap = 37, m = kw * kh / stap;
        if (b.vorig == null || b.vorig.Length != m) b.vorig = new byte[m];
        long verschil = 0;
        for (int i = 0; i < m; i++)
        {
            byte v = uit[i * stap * 4 + 1];
            verschil += Math.Abs(v - b.vorig[i]);
            b.vorig[i] = v;
        }
        double d = verschil / (double)m;
        bool sprong = d > 14;
        double doel = d > 2.2 ? 330 : d > .8 ? 520 : d > .25 ? 900 : 2200;
        b.rust = sprong ? 250 : b.rust * .6 + doel * .4;
        int duur = b.eerste || sprong ? 700 : (int)(b.rust + t.ElapsedMilliseconds);
        b.volgende = nu + (int)b.rust;
        if (d > .02 || b.eerste)
            b.v.Post("{\"t\":\"beeld\",\"plek\":" + plek + ",\"w\":" + kw + ",\"h\":" + kh + ",\"duur\":" + duur + "}");
        if (b.eerste || sprong || nu - b.paletTijd > 6000)
        {
            b.paletTijd = nu;
            Palet(b, (int*)uit, kw, kh);
        }
        b.eerste = false;
        if (!we) return;
        bool zwart = licht / Math.Max(1, n) == 0;
        if (b.wacht)
        {
            if (b.live < 0) b.live = nu;
            if (nu - b.live > 1200) Overnemen(b); else b.volgende = nu + 300;
        }
        else if (!zwart && nu > b.bewaarOp)
        {
            b.bewaarOp = nu + 600000;
            Bewaar(b);
        }
        else if (sprong) b.bewaarOp = Math.Min(b.bewaarOp, nu + 9000);
    }

    // ---- Zonder Wallpaper Engine: de gewone achtergrond van Windows, die per scherm anders kan zijn ----
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class BureaubladFoto
    {
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBureaubladFoto
    {
        [PreserveSig]
        int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string pad);

        [PreserveSig]
        int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] out string pad);

        [PreserveSig] int GetMonitorDevicePathAt(uint n, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetMonitorDevicePathCount(out uint n);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string id, out N.RECT r);
        [PreserveSig] int SetBackgroundColor(uint kleur);
        [PreserveSig] int GetBackgroundColor(out uint kleur);
        [PreserveSig] int SetPosition(int stand);
        [PreserveSig] int GetPosition(out int stand);
    }

    class Foto
    {
        public string pad = "", sleutel;
        public int stand = 4, nr = -1;
        public Color kleur = Color.FromArgb(18, 24, 36);
    }

    static Foto Kies(Rectangle vlak)
    {
        var f = new Foto();
        bool goed = false;
        try
        {
            var d = (IBureaubladFoto)new BureaubladFoto();
            try
            {
                uint n, c;
                int s;
                if (d.GetMonitorDevicePathCount(out n) == 0)
                    for (uint i = 0; i < n && !goed; i++)
                    {
                        string id, p;
                        N.RECT r;
                        if (d.GetMonitorDevicePathAt(i, out id) != 0
                            || d.GetMonitorRECT(id, out r) != 0
                            || !vlak.Contains((r.L + r.R) / 2, (r.T + r.B) / 2))
                            continue;
                        d.GetWallpaper(id, out p);
                        f.pad = p ?? "";
                        f.nr = (int)i;
                        goed = true;
                    }
                if (d.GetBackgroundColor(out c) == 0)
                    f.kleur = Color.FromArgb((int)(c & 255), (int)(c >> 8 & 255), (int)(c >> 16 & 255));
                if (d.GetPosition(out s) == 0) f.stand = s;
            }
            finally
            {
                Marshal.ReleaseComObject(d);
            }
        }
        catch { }
        if (!goed)
            try
            {
                f.pad =
                    Microsoft.Win32.Registry.GetValue(
                        @"HKEY_CURRENT_USER\Control Panel\Desktop",
                        "WallPaper",
                        "") as string ?? "";
            }
            catch { }
#if PROEF
        string proef = Path.Combine(Kern.Gegevens, "achtergrond.txt");
        if (File.Exists(proef))
        {
            var r = File.ReadAllLines(proef);
            f.pad = r[0];
            f.stand = r.Length > 1 ? int.Parse(r[1]) : 4;
            if (r.Length > 2) f.kleur = ColorTranslator.FromHtml(r[2]);
        }
#endif
        long tijd = 0;
        try
        {
            if (f.pad != "") tijd = File.GetLastWriteTimeUtc(f.pad).Ticks;
        }
        catch { }
        f.sleutel = f.pad + "|" + tijd + "|" + f.stand + "|" + f.kleur.ToArgb();
        return f;
    }

    // Is de foto zelf verplaatst of van een soort die .NET niet kent, dan heeft Windows er nog een eigen kopie van
    static void Vast(Graphics g, Foto f, Rectangle vlak, int w, int h)
    {
        g.Clear(f.kleur);
        if (f.pad == "") return;
        g.InterpolationMode = InterpolationMode.Low;
        string m = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Windows\Themes");
        foreach (var p in new[]
        {
            f.pad,
            Path.Combine(m, "Transcoded_" + Math.Max(0, f.nr).ToString("000")),
            Path.Combine(m, "TranscodedWallpaper")
        })
            try
            {
                if (!File.Exists(p)) continue;
                using (var i = Image.FromFile(p))
                {
                    float b = i.Width, o = i.Height, s;
                    if (f.stand == 2)
                    {
                        g.DrawImage(i, 0, 0, w, h);
                        return;
                    }
                    if (f.stand == 1)
                    {
                        for (float y = 0; y < h; y += o)
                            for (float x = 0; x < w; x += b) g.DrawImage(i, x, y, b, o);
                        return;
                    }
                    if (f.stand == 5)
                    {
                        var a = System.Windows.Forms.SystemInformation.VirtualScreen;
                        s = Math.Max(a.Width / b, a.Height / o);
                        g.DrawImage(
                            i,
                            a.X - vlak.X + (a.Width - b * s) / 2,
                            a.Y - vlak.Y + (a.Height - o * s) / 2,
                            b * s,
                            o * s);
                        return;
                    }
                    s = f.stand == 0 ? 1 : f.stand == 3 ? Math.Min(w / b, h / o) : Math.Max(w / b, h / o);
                    g.DrawImage(i, (w - b * s) / 2, (h - o * s) / 2, b * s, o * s);
                    return;
                }
            }
            catch { }
    }

    // ---- Kleuren (gerekend in OKLab, zodat ze er even helder uitzien als ze zijn) ----
    static double Lin(double v)
    {
        v /= 255;
        return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
    }

    static readonly double[] lin = MaakLin();

    static double[] MaakLin()
    {
        var l = new double[256];
        for (int i = 0; i < 256; i++) l[i] = Lin(i);
        return l;
    }

    public static void NaarLab(int r, int g, int b, out double L, out double A, out double B)
    {
        double R = lin[r], G = lin[g], Bl = lin[b];
        double l = Math.Pow(.4122214708 * R + .5363325363 * G + .0514459929 * Bl, 1 / 3.0),
            m = Math.Pow(.2119034982 * R + .6806995451 * G + .1073969566 * Bl, 1 / 3.0),
            s = Math.Pow(.0883024619 * R + .2817188376 * G + .6299787005 * Bl, 1 / 3.0);
        L = .2104542553 * l + .7936177850 * m - .0040720468 * s;
        A = 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s;
        B = .0259040371 * l + .7827717662 * m - .8086757660 * s;
    }

    public static float[] NaarRgb(double L, double C, double hoek)
    {
        for (int i = 0; i < 24; i++)
        {
            double A = C * Math.Cos(hoek),
                B = C * Math.Sin(hoek),
                l = L + .3963377774 * A + .2158037573 * B,
                m = L - .1055613458 * A - .0638541728 * B,
                s = L - .0894841775 * A - 1.2914855480 * B;
            l = l * l * l;
            m = m * m * m;
            s = s * s * s;
            double r = 4.0767416621 * l - 3.3077115913 * m + .2309699292 * s,
                g = -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s,
                b = -.0041960863 * l - .7034186147 * m + 1.7076147010 * s;
            if ((r >= -.002 && g >= -.002 && b >= -.002 && r <= 1.002 && g <= 1.002 && b <= 1.002) || i == 23)
            {
                Func<double, float> f = v =>
                {
                    v = Math.Max(0, Math.Min(1, v));
                    return (float)(255 * (v <= .0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - .055));
                };
                return new[] { f(r), f(g), f(b) };
            }
            C *= .93;
        }
        return null;
    }

    unsafe void Palet(Bron b, int* p, int w, int h)
    {
        const int V = 36;
        var vak = new double[V];
        var va = new double[V];
        var vb = new double[V];
        var vl = new double[V];
        double sL = 0, sA = 0, sB = 0;
        int n = 0;
        int st = Math.Max(1, (int)Math.Sqrt(w * h / 6000.0));
        for (int y = st / 2; y < h; y += st)
            for (int x = st / 2; x < w; x += st)
            {
                int c = p[y * w + x];
                double L, A, B;
                NaarLab((c >> 16) & 255, (c >> 8) & 255, c & 255, out L, out A, out B);
                double C = Math.Sqrt(A * A + B * B);
                sL += L;
                sA += A;
                sB += B;
                n++;
                if (C < .025) continue;
                double hk = Math.Atan2(B, A);
                int k = (int)Math.Floor((hk / (2 * Math.PI) + 1) * V) % V;
                double g = Math.Pow(C, 1.7) * Math.Min(1, Math.Max(0, (L - .12) / .3));
                vak[k] += g;
                va[k] += A * g;
                vb[k] += B * g;
                vl[k] += L * g;
            }
        sL /= n;
        sA /= n;
        sB /= n;
        var gl = new double[V];
        for (int i = 0; i < V; i++)
            gl[i] = vak[i] * 2
                + vak[(i + 1) % V] * 1.4
                + vak[(i + V - 1) % V] * 1.4
                + (vak[(i + 2) % V] + vak[(i + V - 2) % V]) * .5;
        int e = 0;
        for (int i = 1; i < V; i++)
            if (gl[i] > gl[e]) e = i;
        int z = -1;
        for (int i = 0; i < V; i++)
        {
            int af = Math.Abs(i - e);
            af = Math.Min(af, V - af);
            if (af >= 6 && (z < 0 || gl[i] > gl[z])) z = i;
        }
        Func<int, double[]> kl = i =>
        {
            double a = 0, bb = 0, l = 0, g = 1e-9;
            for (int q = -2; q <= 2; q++)
            {
                int k = (i + q + V) % V;
                a += va[k];
                bb += vb[k];
                l += vl[k];
                g += vak[k];
            }
            a /= g;
            bb /= g;
            return new[] { l / g, Math.Sqrt(a * a + bb * bb), Math.Atan2(bb, a) };
        };
        float[] a1, a2;
        double kracht = gl[e] / n;
        if (kracht < .00035)
        {
            a1 = new float[] { 226, 232, 242 };
            a2 = new float[] { 176, 190, 212 };
        } // zwart-wit achtergrond: neutraal
        else
        {
            var k1 = kl(e);
            a1 = NaarRgb(.80, Math.Max(.085, Math.Min(.15, k1[1] * 1.25)), k1[2]);
            if (z >= 0 && gl[z] > gl[e] * .05)
            {
                var k2 = kl(z);
                a2 = NaarRgb(.79, Math.Max(.10, Math.Min(.16, k2[1] * 1.25)), k2[2]);
            }
            else a2 = NaarRgb(.86, Math.Max(.06, Math.Min(.12, k1[1])), k1[2] + .7);
        }
        var tint = NaarRgb(
            Math.Max(.13, Math.Min(.30, sL * .62)),
            Math.Min(.055, Math.Sqrt(sA * sA + sB * sB) * .9),
            Math.Atan2(sB, sA));
        double helder = Math.Pow(sL, 2.2);
        var nw = new[] { a1[0], a1[1], a1[2], a2[0], a2[1], a2[2], tint[0], tint[1], tint[2], (float)helder * 200 };
        if (b.palet != null)
        {
            float v = 0;
            for (int i = 0; i < 10; i++) v += Math.Abs(nw[i] - b.palet[i]);
            if (v < 34) return;
        }
        b.palet = nw;
        var I = System.Globalization.CultureInfo.InvariantCulture;
        Func<float[], string> t = f => "[" + ((int)f[0]) + "," + ((int)f[1]) + "," + ((int)f[2]) + "]";
        string j = "{\"t\":\"palet\",\"a1\":"
            + t(a1)
            + ",\"a2\":"
            + t(a2)
            + ",\"tint\":"
            + t(tint)
            + ",\"helder\":"
            + helder.ToString("0.###", I)
            + "}";
        b.v.Palet = nw;
        b.v.Post(j);
        if (NaPalet != null) NaPalet(b.v.Soort);
    }

    // Voor de controleplaatjes: het laatst opgehaalde beeld
    public Bitmap Laatste(Venster v)
    {
        lock (bronnen)
            foreach (var b in bronnen)
                if (b.v == v && b.dc != IntPtr.Zero)
                {
                    var m = new Bitmap(b.w, b.h, PixelFormat.Format32bppRgb);
                    var d = m.LockBits(
                        new Rectangle(0, 0, b.w, b.h),
                        ImageLockMode.WriteOnly,
                        PixelFormat.Format32bppRgb);
                    var rij = new byte[b.w * 4];
                    for (int y = 0; y < b.h; y++)
                    {
                        Marshal.Copy(b.bits + y * b.w * 4, rij, 0, rij.Length);
                        Marshal.Copy(rij, 0, d.Scan0 + y * d.Stride, rij.Length);
                    }
                    m.UnlockBits(d);
                    return m;
                }
        return null;
    }
}
