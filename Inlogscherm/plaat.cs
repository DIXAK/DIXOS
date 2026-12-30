// Maakt het plaatje voor het vergrendel- en inlogscherm (3440x1440). Het midden blijft rustig: daar zet Windows je
// foto, naam en pincode neer.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
class Plaat
{
    const int W = 3440, H = 1440;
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

    static byte[] Achtergrond()
    {
        var px = new byte[W * H * 4];
        Parallel.For(0, H, y =>
        {
            var r = new Random(y * 7919 + 17);
            var c = new double[3];
            var k = new double[3];
            double Y = (y + .5) / H;
            for (int x = 0; x < W; x++)
            {
                double X = (x + .5 - W / 2.0) / H, u = (double)x / W;
                // Diepe, bijna zwarte lucht met een zachte gloed achter het midden
                double g = Math.Exp(-(X * X) / (2 * .62 * .62) - (Y - .46) * (Y - .46) / (2 * .25 * .25));
                Kleur(.5 + X * .55, k);
                for (int i = 0; i < 3; i++) c[i] = k[i] * g * .150 + (i == 2 ? 3.0 : i == 1 ? 1.6 : 1.0) * (1 - Y * .5);
                foreach (var b in banen)
                {
                    double s1 = b.f1 * X + b.p1,
                        s2 = b.f2 * X + b.p2,
                        yr = b.h + b.a1 * Math.Sin(s1) + b.a2 * Math.Sin(s2),
                        helling = b.a1 * b.f1 * Math.Cos(s1) + b.a2 * b.f2 * Math.Cos(s2);
                    // afstand tot de rand, naar beneden positief
                    double d = (Y - yr) / Math.Sqrt(1 + helling * helling);
                    double sterk = (.62 + .38 * Math.Sin(X * 1.7 + b.p2 * 2 + b.p1)) * (.88 + .95 * u * u);
                    Kleur(u * 1.05 + b.kleur - .02, k);
                    if (d < 0)
                    {
                        double gloed = Math.Exp(d / .050) * b.licht * .22 * sterk;
                        for (int i = 0; i < 3; i++) c[i] += k[i] * gloed;
                        if (d < -.0016) continue;
                    }
                    double dek = b.dek * Zacht(-.0010, .0010, d),
                        val = Math.Exp(-Math.Max(0, d) / (b.diep * (.45 + .35 * sterk))),
                        lijn =
                            Math.Exp(-(d - .0012) * (d - .0012) / (2 * .0011 * .0011)) * b.rand * (.35 + .65 * sterk),
                        zoom = Math.Exp(-Math.Max(0, d) / .018) * .16 * sterk;
                    for (int i = 0; i < 3; i++)
                        c[i] = c[i] * (1 - dek)
                            + dek * (k[i] * (b.licht * val * (.45 + .55 * sterk) + zoom) + 2.2)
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
        return px;
    }

    static LinearGradientBrush Verloop()
    {
        return new LinearGradientBrush(Color.FromRgb(94, 226, 232), Color.FromRgb(150, 110, 255), 35);
    }

    static FrameworkElement Logo(double hoog)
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
                FontWeight = i < 3 ? FontWeights.SemiBold : FontWeights.Light,
                FontSize = hoog * .50,
                Foreground = i < 3
                    ? Brushes.White
                    : new SolidColorBrush(i == 3 ? Color.FromRgb(79, 227, 224) : Color.FromRgb(154, 107, 255)),
                Margin = new Thickness(0, 0, i == t.Length - 1 ? 0 : i == 2 ? hoog * .34 : hoog * .115, hoog * .02),
                VerticalAlignment = VerticalAlignment.Center
            });
        return rij;
    }

    static BitmapSource Teken(byte[] achter, bool namaak, double wazig)
    {
        var bg = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, achter, W * 4);
        var vel = new Grid { Width = W, Height = H };
        var onder = new Grid();
        onder.Children.Add(new Image { Source = bg, Stretch = Stretch.None });
        var logo = Logo(104);
        logo.Margin = new Thickness(0, 142, 11, 0);
        onder.Children.Add(logo);
        vel.Children.Add(onder);
        if (wazig > 0)
        {
            onder.Effect = new BlurEffect { Radius = wazig, KernelType = KernelType.Gaussian };
            onder.Margin = new Thickness(-60);
        }
        if (namaak) vel.Children.Add(Windowsdeel());
        vel.Measure(new Size(W, H));
        vel.Arrange(new Rect(0, 0, W, H));
        vel.UpdateLayout();
        var rt = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        rt.Render(vel);
        return rt;
    }

    // Alleen voor het voorbeeld: ongeveer wat Windows er zelf overheen zet (125%)
    static UIElement Windowsdeel()
    {
        var c = new Canvas();
        Action<UIElement, double, double> zet = (e, x, y) =>
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            c.Children.Add(e);
        };
        Func<string, double, FontWeight, double, TextBlock> tekst = (
            s,
            maat,
            w,
            breed) =>
            new TextBlock
            {
                Text = s,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = maat,
                FontWeight = w,
                Foreground = Brushes.White,
                Width = breed,
                TextAlignment = TextAlignment.Center
            };
        zet(
            new Ellipse { Width = 240, Height = 240, Fill = new SolidColorBrush(Color.FromRgb(150, 156, 166)) },
            W / 2 - 120,
            392);
        zet(new Ellipse { Width = 84, Height = 84, Stroke = Brushes.White, StrokeThickness = 7 }, W / 2 - 42, 440);
        zet(
            new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 0,64 A 66,66 0 0 1 132,64"),
                Stroke = Brushes.White,
                StrokeThickness = 7
            },
            W / 2 - 66,
            536);
        zet(tekst("Naam", 56, FontWeights.Light, 800), W / 2 - 400, 656);
        zet(
            new Border
            {
                Width = 370,
                Height = 40,
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)),
                BorderThickness = new Thickness(2),
                Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
                Child = new TextBlock
                {
                    Text = "Pincode",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 19,
                    Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
                    Margin = new Thickness(12, 4, 0, 0)
                }
            },
            W / 2 - 185,
            768);
        zet(tekst("Ik ben mijn pincode vergeten", 18, FontWeights.Normal, 600), W / 2 - 300, 830);
        zet(tekst("Aanmeldingsopties", 18, FontWeights.Normal, 600), W / 2 - 300, 880);
        for (int i = 0; i < 3; i++)
            zet(
                new Ellipse { Width = 26, Height = 26, Stroke = Brushes.White, StrokeThickness = 2.5 },
                W - 190 + i * 58,
                H - 66);
        return c;
    }

    static void Bewaar(BitmapSource b, string pad)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0)));
        using (var f = File.Create(pad)) e.Save(f);
    }

    [STAThread] static void Main(string[] a)
    {
        var bg = Achtergrond();
        Bewaar(Teken(bg, false, 0), a[0]);
        if (a.Length > 1) Bewaar(Teken(bg, true, 0), a[1]);
        if (a.Length > 2) Bewaar(Teken(bg, true, 44), a[2]);
        Console.WriteLine("klaar");
    }
}
