using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

// Windows zelf laten meekleuren met je achtergrond: knoppen, schakelaars, selecties en je dock.
// Je oude kleur wordt bewaard en komt terug zodra je dit uitzet.
class WindowsKleur
{
    [StructLayout(LayoutKind.Sequential)] struct KLEUR
    {
        public uint start, accent;
    } // allebei als ABGR

    [DllImport("uxtheme.dll", EntryPoint = "#120")]
    static extern int Haal(out KLEUR k, [MarshalAs(UnmanagedType.U1)] bool vers);

    [DllImport("uxtheme.dll", EntryPoint = "#122")]
    static extern int Zet(ref KLEUR k, [MarshalAs(UnmanagedType.U1)] bool nu);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, string l);

    const string ACCENT = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
        DWM = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM";

    readonly Kern kern;
    readonly string pad;
    uint wens, gezet;
    ulong sinds, laatst;
    volatile bool bezig, kapot;
    bool vorigVast;
    Dictionary<string, object> oudeKleur;

    public WindowsKleur(Kern k)
    {
        kern = k;
        pad = Path.Combine(Kern.Gegevens, "windows-kleur.json");
        try
        {
            if (File.Exists(pad))
            {
                oudeKleur = Kern.Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(pad));
                gezet = Getal("laatste");
            }
        }
        catch { }
    }

    uint Getal(string n)
    {
        object o;
        return oudeKleur != null && oudeKleur.TryGetValue(n, out o) && o is string && ((string)o).Length == 8
            ? Convert.ToUInt32((string)o, 16)
            : 0;
    }

    bool Aan { get
    {
        var o = kern.Alg("winkleur");
        return o is bool && (bool)o;
    } } // pas als je het zelf aanzet

    // Loopt mee met de gewone controle. Alleen als je op je startscherm bent, dus nooit midden in een game.
    public void Tik()
    {
        if (bezig || kapot) return;
        if (!Aan)
        {
            if (File.Exists(pad)) Werk(Terug);
            return;
        }
        var v = kern.Home;
        if (v == null || !v.Zichtbaar || kern.SchermUit) return;
        var lijst = kern.Alg("kleur") as ArrayList;
        bool vast = lijst != null && lijst.Count == 3;
        float[] c = vast
            ? new[] { Convert.ToSingle(lijst[0]), Convert.ToSingle(lijst[1]), Convert.ToSingle(lijst[2]) }
            : v.Palet;
        if (c == null) return;
        ulong nu = N.GetTickCount64();
        uint w = Reken(c, .60);
        if (w != wens)
        {
            wens = w;
            sinds = nu;
            vorigVast = vast;
            return;
        }
        if (wens == gezet
            || nu - sinds < (vast ? 1200u : 5000u)
            || !vast && !vorigVast && laatst != 0 && nu - laatst < 120000)
            return;
        laatst = nu;
        Werk(() => Kleur(wens));
    }

    void Werk(Action f)
    {
        bezig = true;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                f();
            }
            catch (Exception e)
            {
                kapot = true;
                Log.Schrijf("Windows-kleur: " + e.Message);
            }
            finally
            {
                bezig = false;
            }
        });
    }

    static uint Reken(float[] c, double licht)
    {
        double L, A, B;
        Achtergrond.NaarLab((int)c[0], (int)c[1], (int)c[2], out L, out A, out B);
        var r = Achtergrond.NaarRgb(licht, Math.Min(.16, Math.Sqrt(A * A + B * B) * 1.06), Math.Atan2(B, A));
        return 0xFF000000 | (uint)r[2] << 16 | (uint)r[1] << 8 | (uint)r[0];
    }

    static uint Argb(uint abgr, uint a) { return a << 24 | (abgr & 255) << 16 | (abgr & 0xFF00) | abgr >> 16 & 255; }

    void Kleur(uint w)
    {
        KLEUR oud;
        if (Haal(out oud, true) != 0)
        {
            kapot = true;
            Log.Schrijf("Windows-kleur: niet te lezen");
            return;
        }
        if (oudeKleur == null || oud.accent != gezet)
            oudeKleur = new Dictionary<string, object>
            {
            { "start", oud.start.ToString("X8") },
            { "accent", oud.accent.ToString("X8") },
            { "color", Lees("ColorizationColor") },
            { "after", Lees("ColorizationAfterglow") },
            {
                "tinten",
                Convert.ToBase64String(Registry.GetValue(ACCENT, "AccentPalette", null) as byte[] ?? new byte[0])
            }
            }; // de kleur die je zelf had, of intussen zelf koos
        oudeKleur["laatste"] = w.ToString("X8");
        File.WriteAllText(pad, Kern.Js.Serialize(oudeKleur));
        if (oud.accent != w)
        {
            var t = Tinten(w);
            Voer(new KLEUR { accent = w, start = 0xFF000000 | (uint)t[18] << 16 | (uint)t[17] << 8 | t[16] }, t);
        }
        gezet = w;
        Log.Schrijf("Windows kleurt mee: #" + (Argb(w, 0)).ToString("X6"));
    }

    static string Lees(string n)
    {
        var o = Registry.GetValue(DWM, n, null);
        return o is int ? ((int)o).ToString("X8") : "";
    }

    public void Herstel()
    {
        if (File.Exists(pad))
            try
            {
                Terug();
            }
            catch (Exception e)
            {
                Log.Schrijf("Windows-kleur: " + e.Message);
            }
    }

    void Terug()
    {
        var k = new KLEUR { start = Getal("start"), accent = Getal("accent") };
        object tb;
        byte[] tint = oudeKleur != null && oudeKleur.TryGetValue("tinten", out tb) && tb is string
            ? Convert.FromBase64String((string)tb)
            : null;
        if (k.accent != 0) Voer(k, tint != null && tint.Length == 32 ? tint : null);
        if (Getal("color") != 0)
        {
            Registry.SetValue(DWM, "ColorizationColor", unchecked((int)Getal("color")), RegistryValueKind.DWord);
            Registry.SetValue(DWM, "ColorizationAfterglow", unchecked((int)Getal("after")), RegistryValueKind.DWord);
        }
        File.Delete(pad);
        oudeKleur = null;
        gezet = 0;
        wens = 0;
        laatst = 0;
        Log.Schrijf("Windows heeft zijn eigen kleur terug");
    }

    // Zeven tinten van licht naar donker, gelijkmatig voor het oog. De tinten die Windows zelf verzint worden snel vaal
    // of juist te fel.
    static byte[] Tinten(uint accent)
    {
        double L, A, B;
        Achtergrond.NaarLab(
            (int)(accent & 255),
            (int)(accent >> 8 & 255),
            (int)(accent >> 16 & 255),
            out L,
            out A,
            out B);
        double C = Math.Sqrt(A * A + B * B), h = Math.Atan2(B, A);
        double[] l = { .89, .80, .70, .60, .50, .40, .29 }, c = { .42, .70, .92, 1, .95, .84, .68 };
        var p = new byte[32];
        for (int i = 0; i < 7; i++)
        {
            var q = Achtergrond.NaarRgb(l[i], C * c[i], h);
            p[i * 4] = (byte)q[0];
            p[i * 4 + 1] = (byte)q[1];
            p[i * 4 + 2] = (byte)q[2];
            p[i * 4 + 3] = 255;
        }
        p[28] = 0x88;
        p[29] = 0x17;
        p[30] = 0x98;
        return p;
    }

    static void Voer(KLEUR k, byte[] tinten)
    {
        int r = Zet(ref k, true);
        if (r != 0) throw new Exception("instellen gaf " + r.ToString("X8"));
        if (tinten != null)
        {
            Registry.SetValue(ACCENT, "AccentPalette", tinten, RegistryValueKind.Binary);
            Registry.SetValue(ACCENT, "StartColorMenu", unchecked((int)k.start), RegistryValueKind.DWord);
        }
        Registry.SetValue(DWM, "AccentColor", unchecked((int)k.accent), RegistryValueKind.DWord);
        Registry.SetValue(DWM, "ColorizationColor", unchecked((int)Argb(k.accent, 0xC4)), RegistryValueKind.DWord);
        Registry.SetValue(DWM, "ColorizationAfterglow", unchecked((int)Argb(k.accent, 0xC4)), RegistryValueKind.DWord);
        SendNotifyMessage(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "ImmersiveColorSet");
    }

    public static string Stand()
    {
        KLEUR k;
        int r = Haal(out k, true);
        return "hr "
            + r
            + " accent "
            + k.accent.ToString("X8")
            + " start "
            + k.start.ToString("X8")
            + " register "
            + ((int)(Registry.GetValue(ACCENT, "AccentColorMenu", 0) ?? 0)).ToString("X8")
            + " dwm "
            + Lees("AccentColor")
            + " "
            + Lees("ColorizationColor")
            + " palet "
            + BitConverter.ToString(Registry.GetValue(ACCENT, "AccentPalette", new byte[0]) as byte[] ?? new byte[0]);
    }
}

// Muisaanwijzers in de stijl van een Mac, zelf getekend. Je oude aanwijzers worden bewaard en komen terug zodra je dit
// uitzet.
static class Muispijl
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    const string SLEUTEL = @"Control Panel\Cursors";
    // zelfde opbouw als de aanwijzers van Windows zelf
    static readonly int[] MATEN = { 128, 96, 64, 48, 32 }, BEWEEG = { 64, 48, 32 };

    static readonly string[,] ROL =
    {
    { "Arrow", "pijl.cur" },
    { "Help", "hulp.cur" },
    { "AppStarting", "bezig.ani" },
    { "Wait", "wacht.ani" },
    { "Crosshair", "kruis.cur" },
    { "IBeam", "tekst.cur" },
    { "No", "nee.cur" },
    { "SizeNS", "ns.cur" },
    { "SizeWE", "we.cur" },
    { "SizeNWSE", "nwse.cur" },
    { "SizeNESW", "nesw.cur" },
    { "SizeAll", "alle.cur" },
    { "UpArrow", "op.cur" },
    { "Hand", "hand.cur" }
    };

    static string Map { get { return Path.Combine(Kern.Gegevens, "muispijl"); } }
    static string Oud { get { return Path.Combine(Kern.Gegevens, "muispijl-oud.json"); } }
    public static bool Aan { get { return File.Exists(Oud); } }

    public static void Zet(bool aan)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(SLEUTEL))
            {
                if (aan)
                {
                    Maak(Map);
                    if (!File.Exists(Oud))
                    {
                        var m = new Dictionary<string, object>();
                        m[""] = k.GetValue("");
                        m["Scheme Source"] = k.GetValue("Scheme Source");
                        for (int i = 0; i < ROL.GetLength(0); i++)
                            m[ROL[i, 0]] = k.GetValue(
                                ROL[i, 0],
                                null,
                                RegistryValueOptions.DoNotExpandEnvironmentNames);
                        File.WriteAllText(Oud, Kern.Js.Serialize(m));
                    }
                    for (int i = 0; i < ROL.GetLength(0); i++)
                        k.SetValue(ROL[i, 0], Path.Combine(Map, ROL[i, 1]), RegistryValueKind.String);
                    k.SetValue("", "DIXOS");
                    k.SetValue("Scheme Source", 1, RegistryValueKind.DWord);
                }
                else if (File.Exists(Oud))
                {
                    var m = Kern.Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Oud));
                    foreach (var p in m)
                    {
                        if (p.Value == null)
                            k.DeleteValue(p.Key, false);
                        else if (p.Key == "Scheme Source")
                            k.SetValue(p.Key, Convert.ToInt32(p.Value), RegistryValueKind.DWord);
                        else
                        {
                            string w = p.Value.ToString();
                            k.SetValue(
                                p.Key,
                                w,
                                w.Contains("%") ? RegistryValueKind.ExpandString : RegistryValueKind.String);
                        }
                    }
                    File.Delete(Oud);
                }
            }
            SystemParametersInfo(0x57, 0, IntPtr.Zero, 2);
            Log.Schrijf("Muispijl: " + (Aan ? "Mac-stijl" : "gewone van Windows"));
        }
        catch (Exception e)
        {
            Log.Schrijf("Muispijl: " + e.Message);
        }
    }

    // ---- Tekenen (op een vel van 32 bij 32, daarna voor elke maat opnieuw) ----
    static PointF P(double x, double y) { return new PointF((float)x, (float)y); }

    static GraphicsPath Veel(params double[] a)
    {
        var p = new GraphicsPath();
        var l = new PointF[a.Length / 2];
        for (int i = 0; i < l.Length; i++) l[i] = P(a[i * 2], a[i * 2 + 1]);
        p.AddPolygon(l);
        return p;
    }

    static Pen Lijn(Color k, double d)
    {
        return new Pen(k, (float)d) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    static void Schaduw(Graphics g, GraphicsPath p, double extra)
    {
        var s = g.Save();
        g.TranslateTransform(0, .95f);
        for (int i = 0; i < 4; i++)
            using (var pen = Lijn(Color.FromArgb(17, 0, 0, 0), extra + .4 + i * .85)) g.DrawPath(pen, p);
        g.Restore(s);
    }

    static void Vorm(Graphics g, GraphicsPath p, Color binnen, Color rand, double dik)
    {
        Schaduw(g, p, dik * 2);
        using (var pen = Lijn(rand, dik * 2)) g.DrawPath(pen, p);
        using (var b = new SolidBrush(binnen))
        {
            g.FillPath(b, p);
            using (var pen = Lijn(binnen, .35)) g.DrawPath(pen, p);
        }
    }

    static GraphicsPath PijlPad()
    {
        return Veel(5, 3.6, 5, 20.2, 8.75, 16.65, 11.25, 22.55, 13.95, 21.4, 11.5, 15.65, 16.75, 15.65);
    }

    static void Pijl(Graphics g)
    {
        using (var p = PijlPad()) Vorm(g, p, Color.Black, Color.White, 1.15);
    }

    static void Dubbel(Graphics g, float hoek, double half)
    {
        var s = g.Save();
        g.TranslateTransform(16, 16);
        g.RotateTransform(hoek);
        using (var p = Veel(
            -1.15,
            -half + 4.2,
            -4.1,
            -half + 4.2,
            0,
            -half,
            4.1,
            -half + 4.2,
            1.15,
            -half + 4.2,
            1.15,
            half - 4.2,
            4.1,
            half - 4.2,
            0,
            half,
            -4.1,
            half - 4.2,
            -1.15,
            half - 4.2))
            Vorm(g, p, Color.Black, Color.White, 1.15);
        g.Restore(s);
    }

    static void Spaken(Graphics g, double mx, double my, double r, int stap)
    {
        for (int i = 0; i < 12; i++)
        {
            double h = i * Math.PI / 6 - Math.PI / 2;
            int na = (stap - i + 12) % 12, a = 255 - na * 17;
            var van = P(mx + Math.Cos(h) * r * .5, my + Math.Sin(h) * r * .5);
            var tot = P(mx + Math.Cos(h) * r, my + Math.Sin(h) * r);
            using (var w = Lijn(Color.FromArgb(210, 255, 255, 255), r * .36)) g.DrawLine(w, van, tot);
            using (var z = Lijn(Color.FromArgb(Math.Max(48, a), 30, 32, 38), r * .19)) g.DrawLine(z, van, tot);
        }
    }

    static void Hand(Graphics g)
    {
        // Vingers als afgeronde staafjes: eerst alles met rand in zwart, dan alles gevuld in wit
        double[][] st =
        {
            new[] { 11.2, 5.4, 11.2, 16 },
            new[] { 14.9, 11.4, 14.9, 17 },
            new[] { 18.5, 12, 18.5, 17.4 },
            new[] { 22, 13.3, 22, 19 },
            new[] { 6.3, 16.7, 10.4, 21.6 }
        };
        using (var palm = new GraphicsPath())
        {
            palm.AddPolygon(new[]
            {
                P(9.6, 15.2),
                P(23.6, 15.2),
                P(23.7, 20.4),
                P(21.6, 25),
                P(21.4, 27.4),
                P(11.7, 27.4),
                P(11.5, 25.6),
                P(8.4, 21.6)
            });
            palm.CloseFigure();
            using (var heel = new GraphicsPath())
            {
                foreach (var s in st)
                {
                    heel.StartFigure();
                    heel.AddLine(P(s[0], s[1]), P(s[2], s[3]));
                }
                heel.AddPath(palm, false);
                var q = g.Save();
                g.TranslateTransform(0, .95f);
                for (int i = 0; i < 4; i++)
                {
                    using (var pen = Lijn(Color.FromArgb(9, 0, 0, 0), 5.6 + i * .8))
                        foreach (var s in st) g.DrawLine(pen, P(s[0], s[1]), P(s[2], s[3]));
                    using (var pen = Lijn(Color.FromArgb(14, 0, 0, 0), 2.4 + i * .8)) g.DrawPath(pen, palm);
                }
                g.Restore(q);
            }
            using (var z = Lijn(Color.Black, 5.7))
                foreach (var s in st) g.DrawLine(z, P(s[0], s[1]), P(s[2], s[3]));
            using (var z = Lijn(Color.Black, 2.3)) g.DrawPath(z, palm);
            using (var w = Lijn(Color.White, 3.3))
                foreach (var s in st) g.DrawLine(w, P(s[0], s[1]), P(s[2], s[3]));
            g.FillPath(Brushes.White, palm);
            using (var z = Lijn(Color.Black, .95))
            {
                g.DrawLine(z, P(13.05, 14.4), P(13.05, 18.2));
                g.DrawLine(z, P(16.7, 14.4), P(16.7, 18.2));
                g.DrawLine(z, P(20.3, 15), P(20.3, 18.6));
            }
        }
    }

    static void Tekst(Graphics g)
    {
        using (var p = new GraphicsPath())
        {
            p.AddBezier(P(12.6, 7), P(14.6, 7), P(16, 7.6), P(16, 9.4));
            p.AddLine(P(16, 9.4), P(16, 22.6));
            p.AddBezier(P(16, 22.6), P(16, 24.4), P(14.6, 25), P(12.6, 25));
            p.StartFigure();
            p.AddBezier(P(19.4, 7), P(17.4, 7), P(16, 7.6), P(16, 9.4));
            p.StartFigure();
            p.AddBezier(P(19.4, 25), P(17.4, 25), P(16, 24.4), P(16, 22.6));
            p.StartFigure();
            p.AddLine(P(13.9, 16.8), P(18.1, 16.8));
            using (var w = Lijn(Color.FromArgb(235, 255, 255, 255), 2.9)) g.DrawPath(w, p);
            using (var z = Lijn(Color.Black, 1.15)) g.DrawPath(z, p);
        }
    }

    static void Doe(string wat, Graphics g, int stap)
    {
        switch (wat)
        {
            case "pijl":
                Pijl(g);
                break;
            case "hand":
                Hand(g);
                break;
            case "tekst":
                Tekst(g);
                break;
            case "bezig":
                Pijl(g);
                Spaken(g, 22.6, 23, 5.4, stap);
                break;
            case "wacht":
                Spaken(g, 16, 16, 9.6, stap);
                break;
            case "ns":
                Dubbel(g, 0, 10);
                break;
            case "we":
                Dubbel(g, 90, 10);
                break;
            case "nwse":
                Dubbel(g, -45, 10.4);
                break;
            case "nesw":
                Dubbel(g, 45, 10.4);
                break;
            case "op":
                using (var p = Veel(16, 5, 21.4, 11.4, 17.5, 11.4, 17.5, 25, 14.5, 25, 14.5, 11.4, 10.6, 11.4))
                    Vorm(g, p, Color.Black, Color.White, 1.15);
                break;
            case "kruis":
                using (var p = new GraphicsPath())
                {
                    p.AddLine(P(16, 6), P(16, 26));
                    p.StartFigure();
                    p.AddLine(P(6, 16), P(26, 16));
                    using (var w = Lijn(Color.FromArgb(235, 255, 255, 255), 2.9)) g.DrawPath(w, p);
                    using (var z = Lijn(Color.Black, 1.15)) g.DrawPath(z, p);
                }
                break;
            case "alle":
                {
                    double h = 10.6, b = 3.7, s = 1.05, k = h - 3.8;
                    using (var p = Veel(
                        16,
                        16 - h,
                        16 + b,
                        16 - k,
                        16 + s,
                        16 - k,
                        16 + s,
                        16 - s,
                        16 + k,
                        16 - s,
                        16 + k,
                        16 - b,
                        16 + h,
                        16,
                        16 + k,
                        16 + b,
                        16 + k,
                        16 + s,
                        16 + s,
                        16 + s,
                        16 + s,
                        16 + k,
                        16 + b,
                        16 + k,
                        16,
                        16 + h,
                        16 - b,
                        16 + k,
                        16 - s,
                        16 + k,
                        16 - s,
                        16 + s,
                        16 - k,
                        16 + s,
                        16 - k,
                        16 + b,
                        16 - h,
                        16,
                        16 - k,
                        16 - b,
                        16 - k,
                        16 - s,
                        16 - s,
                        16 - s,
                        16 - s,
                        16 - k,
                        16 - b,
                        16 - k))
                        Vorm(g, p, Color.Black, Color.White, 1.15);
                }
                break;
            case "nee":
                {
                    var r = new RectangleF(8, 8, 16, 16);
                    using (var p = new GraphicsPath())
                    {
                        p.AddEllipse(r);
                        p.StartFigure();
                        p.AddLine(P(10.6, 10.6), P(21.4, 21.4));
                        Schaduw(g, p, 4.4);
                        using (var w = Lijn(Color.White, 4.8)) g.DrawPath(w, p);
                        using (var z = Lijn(Color.Black, 2.4)) g.DrawPath(z, p);
                    }
                }
                break;
            case "hulp":
                Pijl(g);
                {
                    var r = new RectangleF(16.2f, 15.6f, 12.4f, 12.4f);
                    using (var p = new GraphicsPath())
                    {
                        p.AddEllipse(r);
                        Vorm(g, p, Color.Black, Color.White, 1.1);
                    }
                    using (var p = new GraphicsPath())
                    {
                        p.AddArc(20.3f, 18.3f, 4.2f, 4.2f, 180, 235);
                        p.AddLine(P(22.4, 22.6), P(22.4, 23.3));
                        using (var w = Lijn(Color.White, 1.35)) g.DrawPath(w, p);
                        g.FillEllipse(Brushes.White, 21.55f, 24.6f, 1.7f, 1.7f);
                    }
                }
                break;
        }
    }

    static Bitmap Plaat(string wat, int m, int stap)
    {
        const int F = 4;
        using (var b = new Bitmap(m * F, m * F, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (m < 64 && (wat == "tekst" || wat == "kruis")) g.TranslateTransform(F / 2f, F / 2f);
                g.ScaleTransform(m * F / 32f, m * F / 32f);
                Doe(wat, g, stap);
            }
            return Klein(b, F);
        }
    }

    // Verkleinen met behoud van zuivere randen: gemiddelde van elk blokje, gewogen naar doorzichtigheid
    static Bitmap Klein(Bitmap b, int f)
    {
        int w = b.Width / f, h = b.Height / f;
        var uit = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var bd = b.LockBits(
            new Rectangle(0, 0, b.Width, b.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        var ud = uit.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var br = new byte[bd.Stride * b.Height];
        Marshal.Copy(bd.Scan0, br, 0, br.Length);
        var dl = new byte[ud.Stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int A = 0, R = 0, G = 0, B = 0;
                for (int j = 0; j < f; j++)
                    for (int i = 0; i < f; i++)
                    {
                        int o = (y * f + j) * bd.Stride + (x * f + i) * 4, a = br[o + 3];
                        A += a;
                        B += br[o] * a;
                        G += br[o + 1] * a;
                        R += br[o + 2] * a;
                    }
                int q = y * ud.Stride + x * 4;
                if (A > 0)
                {
                    dl[q] = (byte)(B / A);
                    dl[q + 1] = (byte)(G / A);
                    dl[q + 2] = (byte)(R / A);
                    dl[q + 3] = (byte)(A / (f * f));
                }
            }
        Marshal.Copy(dl, 0, ud.Scan0, dl.Length);
        b.UnlockBits(bd);
        uit.UnlockBits(ud);
        return uit;
    }

    // ---- Bestanden ----
    static byte[] Cur(string wat, int stap, double hx, double hy, int[] maten)
    {
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write((short)0);
        w.Write((short)2);
        w.Write((short)maten.Length);
        int plek = 6 + 16 * maten.Length;
        var delen = new List<byte[]>();
        foreach (int m in maten)
        {
            byte[] d;
            using (var b = Plaat(wat, m, stap)) d = Beeld(b);
            delen.Add(d);
            w.Write((byte)m);
            w.Write((byte)m);
            w.Write((short)0);
            w.Write((short)Math.Round(hx * m / 32));
            w.Write((short)Math.Round(hy * m / 32));
            w.Write(d.Length);
            w.Write(plek);
            plek += d.Length;
        }
        foreach (var d in delen) w.Write(d);
        w.Flush();
        return ms.ToArray();
    }

    static byte[] Beeld(Bitmap b)
    {
        int m = b.Width, mr = (m + 31) / 32 * 4;
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(40);
        w.Write(m);
        w.Write(m * 2);
        w.Write((short)1);
        w.Write((short)32);
        w.Write(0);
        w.Write(m * m * 4 + mr * m);
        w.Write(0);
        w.Write(0);
        w.Write(0);
        w.Write(0);
        var d = b.LockBits(new Rectangle(0, 0, m, m), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var r = new byte[d.Stride * m];
        Marshal.Copy(d.Scan0, r, 0, r.Length);
        b.UnlockBits(d);
        for (int y = m - 1; y >= 0; y--) w.Write(r, y * d.Stride, m * 4);
        for (int y = m - 1; y >= 0; y--)
        {
            var rij = new byte[mr];
            for (int x = 0; x < m; x++)
                if (r[y * d.Stride + x * 4 + 3] == 0) rij[x >> 3] |= (byte)(128 >> (x & 7));
            w.Write(rij);
        }
        w.Flush();
        return ms.ToArray();
    }

    static byte[] Ani(string wat, double hx, double hy)
    {
        var fr = new List<byte[]>();
        int som = 4;
        for (int i = 0; i < 12; i++)
        {
            var c = Cur(wat, i, hx, hy, BEWEEG);
            fr.Add(c);
            som += 8 + c.Length + (c.Length & 1);
        }
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        Action<string> t = s => w.Write(Encoding.ASCII.GetBytes(s));
        t("RIFF");
        w.Write(4 + 8 + 36 + 8 + som);
        t("ACON");
        t("anih");
        w.Write(36);
        w.Write(36);
        w.Write(12);
        w.Write(12);
        w.Write(0);
        w.Write(0);
        w.Write(32);
        w.Write(1);
        w.Write(5);
        w.Write(1);
        t("LIST");
        w.Write(som);
        t("fram");
        foreach (var c in fr)
        {
            t("icon");
            w.Write(c.Length);
            w.Write(c);
            if ((c.Length & 1) == 1) w.Write((byte)0);
        }
        w.Flush();
        return ms.ToArray();
    }

    public static void Maak(string map)
    {
        Directory.CreateDirectory(map);
        Action<string, double, double> c = (
            n,
            x,
            y) => File.WriteAllBytes(Path.Combine(map, n + ".cur"), Cur(n, 0, x, y, MATEN));
        c("pijl", 4.6, 3);
        c("hulp", 4.6, 3);
        c("hand", 11.2, 3.2);
        c("tekst", 16, 16);
        c("kruis", 16, 16);
        c("nee", 16, 16);
        c("ns", 16, 16);
        c("we", 16, 16);
        c("nwse", 16, 16);
        c("nesw", 16, 16);
        c("alle", 16, 16);
        c("op", 16, 4.4);
        File.WriteAllBytes(Path.Combine(map, "bezig.ani"), Ani("bezig", 4.6, 3));
        File.WriteAllBytes(Path.Combine(map, "wacht.ani"), Ani("wacht", 16, 16));
    }
#if PROEF
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadImage(IntPtr i, string n, uint t, int w, int h, uint f);

    [DllImport("user32.dll")]
    static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr i, int w, int h, uint stap, IntPtr b, uint f);

    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr c);

    // Controleplaat: elk bestand laten laden en tekenen door Windows zelf, op licht en donker
    public static void Blad(string png)
    {
        string map = Path.Combine(Path.GetDirectoryName(png), "pijl-proef");
        Maak(map);
        int n = ROL.GetLength(0) + 2;
        using (var b = new Bitmap(n * 100 + 20, 460, PixelFormat.Format32bppRgb))
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(38, 44, 56));
            g.FillRectangle(Brushes.WhiteSmoke, 0, 170, b.Width, 60);
            for (int i = 0; i < n; i++)
            {
                int y = 14;
                foreach (int m in new[] { 32, 48, 32, 128 })
                {
                    var c = LoadImage(
                        IntPtr.Zero,
                        i < n - 2
                            ? Path.Combine(map, ROL[i, 1])
                            : @"C:\Windows\Cursors\" + (i == n - 2 ? "aero_arrow.cur" : "aero_busy.ani"),
                        2,
                        m,
                        m,
                        0x10);
                    if (c == IntPtr.Zero) Log.Schrijf("Laden " + i + ": " + Marshal.GetLastWin32Error());
                    if (y == 122) y = 184;
                    if (c == IntPtr.Zero)
                    {
                        g.DrawString("fout", SystemFonts.DefaultFont, Brushes.Red, 20 + i * 100, y);
                    }
                    else
                    {
                        int t = Math.Min(m, 96), y2 = m == 128 ? 260 : y;
                        var dc = g.GetHdc();
                        DrawIconEx(dc, 14 + i * 100, y2, c, t, t, 3, IntPtr.Zero, 3);
                        g.ReleaseHdc(dc);
                        DestroyCursor(c);
                    }
                    y += m == 32 && y < 100 ? 46 : 62;
                }
            }
            b.Save(png, ImageFormat.Png);
        }
        using (var b = new Bitmap(1540, 470, PixelFormat.Format32bppRgb))
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(38, 44, 56));
            g.FillRectangle(Brushes.WhiteSmoke, 0, 160, b.Width, 155);
            g.FillRectangle(Brushes.SteelBlue, 0, 315, b.Width, 155);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < ROL.GetLength(0); i++)
                for (int r = 0; r < 3; r++)
                {
                    string w = Path.GetFileNameWithoutExtension(ROL[i, 1]);
                    using (var k = Plaat(w, 32, 3))
                    {
                        g.DrawImage(k, 6 + i * 110, 8 + r * 155, 96, 96);
                        g.DrawImage(k, 12 + i * 110, 112 + r * 155, 32, 32);
                    }
                    using (var k = Plaat(w, 48, 3)) g.DrawImage(k, 52 + i * 110, 104 + r * 155, 48, 48);
                }
            b.Save(png.Replace(".png", "-zacht.png"), ImageFormat.Png);
        }
    }
#endif
}
