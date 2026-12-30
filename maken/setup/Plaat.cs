using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

// Tekent de achtergrond van DIXOS op elke schermmaat: voor het inlogscherm, het bureaublad en het installatievenster.
static class Plaat
{
    static readonly double[] TEAL = { 94, 226, 232 }, BLAUW = { 84, 148, 255 }, PAARS = { 158, 104, 255 };

    static double Zacht(double a, double b, double x)
    {
        x = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
        return x * x * (3 - 2 * x);
    }

    static void Kleur(double t, double[] uit)
    {
        t = Math.Max(0, Math.Min(1, t));
        double[] a = t < .5 ? TEAL : BLAUW, b = t < .5 ? BLAUW : PAARS;
        double k = t < .5 ? t * 2 : t * 2 - 1;
        k = k * k * (3 - 2 * k);
        for (int i = 0; i < 3; i++) uit[i] = a[i] + (b[i] - a[i]) * k;
    }

    // Een baan: hoogte van de rand, golven, hoe diep het licht naar beneden loopt, sterkte van het licht, dekking,
    // kleurverschuiving
    class Baan
    {
        public double h, a1, f1, p1, a2, f2, p2, diep, licht, dek, kleur, rand;
    }

    static readonly Baan[] banen = {
        new Baan
        {
            h = .660,
            a1 = .085,
            f1 = 1.55,
            p1 = 2.55,
            a2 = .022,
            f2 = 3.9,
            p2 = 0.4,
            diep = .30,
            licht = .20,
            dek = .80,
            kleur = -.10,
            rand = .20
        },
        new Baan
        {
            h = .735,
            a1 = .075,
            f1 = 1.85,
            p1 = 0.35,
            a2 = .020,
            f2 = 4.3,
            p2 = 1.9,
            diep = .24,
            licht = .25,
            dek = .86,
            kleur = .06,
            rand = .30
        },
        new Baan
        {
            h = .815,
            a1 = .062,
            f1 = 2.10,
            p1 = 3.60,
            a2 = .018,
            f2 = 4.9,
            p2 = 3.1,
            diep = .22,
            licht = .30,
            dek = .90,
            kleur = -.04,
            rand = .38
        },
        new Baan
        {
            h = .905,
            a1 = .050,
            f1 = 2.35,
            p1 = 1.35,
            a2 = .014,
            f2 = 5.4,
            p2 = 0.9,
            diep = .20,
            licht = .34,
            dek = .92,
            kleur = .10,
            rand = .45
        },
    };

    // licht = hoeveel helderder dan het inlogscherm; op een bureaublad mag er wat meer kleur in
    public static BitmapSource Achtergrond(int W, int H, double licht)
    {
        var px = new byte[W * H * 4];
        Parallel.For(0, H, y =>
        {
            var r = new Random(y * 7919 + 17);
            var c = new double[3];
            var k = new double[3];
            double Y = (y + .5) / H, dun = 1.2 / H + .0004;
            for (int x = 0; x < W; x++)
            {
                double X = (x + .5 - W / 2.0) / H,
                    u = (double)x / W,
                    g = Math.Exp(-(X * X) / (2 * .62 * .62) - (Y - .46) * (Y - .46) / (2 * .25 * .25));
                Kleur(.5 + X * .55, k); // diepe, bijna zwarte lucht met een zachte gloed achter het midden
                for (int i = 0; i < 3; i++)
                    c[i] = k[i] * g * .150 * licht + (i == 2 ? 3.0 : i == 1 ? 1.6 : 1.0) * (1 - Y * .5);
                foreach (var b in banen)
                {
                    double s1 = b.f1 * X + b.p1,
                        s2 = b.f2 * X + b.p2,
                        yr = b.h + b.a1 * Math.Sin(s1) + b.a2 * Math.Sin(s2),
                        helling = b.a1 * b.f1 * Math.Cos(s1) + b.a2 * b.f2 * Math.Cos(s2);
                    double d = (Y - yr) / Math.Sqrt(1 + helling * helling),
                        sterk = (.62 + .38 * Math.Sin(X * 1.7 + b.p2 * 2 + b.p1)) * (.88 + .95 * u * u);
                    Kleur(u * 1.05 + b.kleur - .02, k); // d = afstand tot de rand, naar beneden positief
                    if (d < 0)
                    {
                        double gloed = Math.Exp(d / .050) * b.licht * .22 * sterk * licht;
                        for (int i = 0; i < 3; i++) c[i] += k[i] * gloed;
                        if (d < -.0016) continue;
                    }
                    double dek = b.dek * Zacht(-.0010, .0010, d),
                        val = Math.Exp(-Math.Max(0, d) / (b.diep * (.45 + .35 * sterk))),
                        lijn = Math.Exp(-(d - .0012) * (d - .0012) / (2 * dun * dun)) * b.rand * (.35 + .65 * sterk),
                        zoom = Math.Exp(-Math.Max(0, d) / .018) * .16 * sterk;
                    for (int i = 0; i < 3; i++)
                        c[i] = c[i] * (1 - dek)
                            + dek * (k[i] * (b.licht * val * (.45 + .55 * sterk) + zoom) * licht + 2.2)
                            + k[i] * lijn * .55;
                }
                double rand = 1 - .30 * Zacht(.70, 1.25, Math.Abs(X)) - .35 * Zacht(.86, 1.02, Y);
                int o = (y * W + x) * 4;
                for (int i = 0; i < 3; i++)
                    px[o + 2 - i] = (byte)Math.Max(
                        0,
                        // fijne korrel, zodat donkere overgangen geen strepen geven
                        Math.Min(255, c[i] * rand + r.NextDouble() + r.NextDouble() - .5));
                px[o + 3] = 255;
            }
        });
        var uit = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4);
        uit.Freeze();
        return uit;
    }

    static LinearGradientBrush Verloop()
    {
        return new LinearGradientBrush(Color.FromRgb(94, 226, 232), Color.FromRgb(150, 110, 255), 35);
    }

    public static FrameworkElement Logo(double hoog)
    {
        var teken = new Canvas { Width = 150, Height = 190 };
        string[] g = { "M 30,15 L 90,15 A 80,80 0 0 1 90,175 L 30,175 Z", "M 66,62 L 122,128", "M 122,62 L 66,128" };
        for (int i = 0; i < 3; i++)
            teken.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(g[i]),
                Stroke = Verloop(),
                StrokeThickness = i == 0 ? 11 : 13,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        teken.Effect = new DropShadowEffect
        {
            Color = Color.FromRgb(94, 190, 255),
            BlurRadius = 34,
            ShadowDepth = 0,
            Opacity = .75
        };
        var rij = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top
        };
        rij.Children.Add(new Viewbox { Child = teken, Height = hoog, Margin = new Thickness(0, 0, hoog * .34, 0) });
        string t = "DIXOS";
        for (int i = 0; i < t.Length; i++)
            rij.Children.Add(new TextBlock
            {
                Text = t[i].ToString(),
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = i < 5 ? FontWeights.SemiBold : FontWeights.Light,
                FontSize = hoog * .50,
                Foreground = i < 5 ? Brushes.White : new SolidColorBrush(Color.FromRgb(94, 226, 232)),
                Margin = new Thickness(0, 0, i == t.Length - 1 ? 0 : hoog * .115, hoog * .02),
                VerticalAlignment = VerticalAlignment.Center
            });
        return rij;
    }

    // Het plaatje voor het inlogscherm. Windows zet je foto, naam en pincode in het midden, altijd even groot in
    // punten; het logo past zich aan de ruimte daarboven aan.
    // Op Windows 11 staat de klok bovenin het vergrendelscherm. Daar laten we het logo weg.
    public static BitmapSource Inlog(int W, int H, double schaal, bool logo)
    {
        var bg = Achtergrond(W, H, 1);
        double ruimte = (H / schaal / 2 - 263) * schaal, hoog = Math.Min(H * .0722, ruimte * .40);
        if (!logo || hoog < 26) return bg;
        var vel = new Grid { Width = W, Height = H };
        vel.Children.Add(new Image { Source = bg, Stretch = Stretch.None });
        var l = Logo(hoog);
        l.Margin = new Thickness(0, ruimte / 2 - hoog / 2, hoog * .106, 0);
        vel.Children.Add(l);
        vel.Measure(new Size(W, H));
        vel.Arrange(new Rect(0, 0, W, H));
        vel.UpdateLayout();
        var rt = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        rt.Render(vel);
        rt.Freeze();
        return rt;
    }

    public static void Bewaar(BitmapSource b, string pad)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0)));
        using (var f = File.Create(pad)) e.Save(f);
    }
}
