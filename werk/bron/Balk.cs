using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class V
{
    [StructLayout(LayoutKind.Sequential)] public struct Volg
    {
        public int cb, vlag;
        public IntPtr h;
        public int tijd;
    }

    [StructLayout(LayoutKind.Sequential)] public struct Verf
    {
        public IntPtr dc;
        public int wis;
        public N.RECT r;
        public int a, b;
        public long c1, c2, c3, c4;
    }

    [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref Volg v);
    [DllImport("user32.dll")] public static extern IntPtr BeginPaint(IntPtr h, out Verf v);
    [DllImport("user32.dll")] public static extern bool EndPaint(IntPtr h, ref Verf v);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr h, IntPtr r, bool wis);
    [DllImport("user32.dll")] public static extern bool UpdateWindow(IntPtr h);

    [DllImport("gdi32.dll")]
    public static extern bool BitBlt(IntPtr a, int x, int y, int w, int h, IntPtr b, int x2, int y2, uint op);

    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int InternalGetWindowText(IntPtr h, StringBuilder s, int n);

    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
    [DllImport("user32.dll")] public static extern int GetDoubleClickTime();
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, int k, byte a, int f);
    [DllImport("user32.dll")] public static extern IntPtr GetSystemMenu(IntPtr h, bool terug);
    [DllImport("user32.dll")] public static extern int GetMenuState(IntPtr m, int id, int f);
    public const uint STIL = 0x10 | 0x200 | 0x400;

    public static IntPtr Muis()
    {
        N.POINT p;
        N.GetCursorPos(out p);
        return new IntPtr((p.Y & 0xFFFF) << 16 | (p.X & 0xFFFF));
    }

    // Naar voren halen. Wacht het venster op een vraag, dan krijg je die vraag te zien
    public static bool Naar(IntPtr h)
    {
        bool vrij = IsWindowEnabled(h);
        var t = vrij ? h : GetLastActivePopup(h);
        if (N.GetForegroundWindow() != t) N.SetForegroundWindow(t);
        return vrij;
    }

    public static readonly IntPtr[] PIJL =
    {
        Cursors.Default.Handle,
        Cursors.Default.Handle,
        Cursors.SizeWE.Handle,
        Cursors.SizeNS.Handle,
        Cursors.SizeNWSE.Handle,
        Cursors.SizeNESW.Handle
    };

    public static IntPtr Wijzer(int ht)
    {
        return ht == 10 || ht == 11
            ? PIJL[2]
            : ht == 12 || ht == 15
            ? PIJL[3]
            : ht == 13 || ht == 17
            ? PIJL[4]
            : ht == 14 || ht == 16
            ? PIJL[5]
            : PIJL[0];
    }
}

// Slepen en groter trekken. Naar de bovenkant van je scherm slepen maakt een venster groot, naar links of rechts vult
// het de helft.
class Sleep
{
    [StructLayout(LayoutKind.Sequential)] struct Maten
    {
        public N.POINT a, b, c, min, max;
    }

    [StructLayout(LayoutKind.Sequential)] struct Stand
    {
        public int cb, vlag, toon;
        public N.POINT a, b;
        public N.RECT gewoon;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    static extern IntPtr Vraag(IntPtr h, uint m, IntPtr w, ref Maten l, uint f, uint ms, out IntPtr uit);

    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref Stand s);
    readonly Ronding.Doel d;
    readonly int ht;
    N.POINT begin;
    N.RECT start, laatst;
    ulong tijd;
    bool gewacht;
    readonly int minB, minH;
    static NativeWindow schim;
    N.RECT doel;
    int plak;

    public Sleep(Ronding.Doel doelen, int soort, N.POINT p)
    {
        d = doelen;
        d.sleept = true;
        ht = soort;
        begin = p;
        N.GetWindowRect(d.h, out start);
        double s = d.ss / 100.0;
        minB = (int)(180 * s);
        minH = d.kap + (int)(60 * s);
        var m = new Maten();
        IntPtr u;
        if (ht != 2 && Vraag(d.h, 0x24, IntPtr.Zero, ref m, 2, 200, out u) != IntPtr.Zero)
        {
            minB = Math.Max(minB, m.min.X);
            minH = Math.Max(minH, m.min.Y);
        }
        if (ht == 2 && Ronding.IsZoomed(d.h))
        {
            var w = new Stand { cb = 44 };
            GetWindowPlacement(d.h, ref w);
            int b = w.gewoon.W, h = w.gewoon.H;
            double deel = (p.X - d.vlak.L) / (double)Math.Max(1, d.vlak.W);
            int l = p.X - (int)(b * deel), t = d.vlak.T + Extra;
            N.ShowWindow(d.h, 9);
            start = new N.RECT { L = l, T = t, R = l + b, B = t + h };
        }
        laatst = start;
    }

    public void Stap()
    {
        N.POINT p;
        N.GetCursorPos(out p);
        int dx = p.X - begin.X, dy = p.Y - begin.Y;
        var r = start;
        if (ht == 2)
        {
            r.L += dx;
            r.R += dx;
            r.T += dy;
            r.B += dy;
            Rand(p);
        }
        else
        {
            if (ht == 10 || ht == 13 || ht == 16) r.L = Math.Min(r.L + dx, r.R - minB);
            if (ht == 11 || ht == 14 || ht == 17) r.R = Math.Max(r.R + dx, r.L + minB);
            if (ht == 12 || ht == 13 || ht == 14) r.T = Math.Min(r.T + dy, r.B - minH);
            if (ht == 15 || ht == 16 || ht == 17) r.B = Math.Max(r.B + dy, r.T + minH);
        }
        Zet(r, false);
    }

    // Een traag programma krijgt pas de volgende maat als het de vorige verwerkt heeft
    void Zet(N.RECT r, bool zeker)
    {
        ulong nu = N.GetTickCount64();
        if (!zeker && gewacht && nu - tijd < 70)
        {
            N.RECT q;
            N.GetWindowRect(d.h, out q);
            if (q.L != laatst.L || q.T != laatst.T || q.W != laatst.W || q.H != laatst.H) return;
        }
        laatst = r;
        tijd = nu;
        gewacht = true;
        N.SetWindowPos(d.h, IntPtr.Zero, r.L, r.T, r.W, r.H, 0x4000 | 0x214 | (ht == 2 && r.W == start.W ? 1u : 0));
    }

    void Rand(N.POINT p)
    {
        var m = N.MonitorFromPoint(p, 2);
        var i = new N.MONITORINFO { cb = 40 };
        N.GetMonitorInfo(m, ref i);
        var k = i.werk;
        int nieuw = 0;
        long st = N.Stijl(d.h);
        if ((st & 0x10000) != 0 && d.rek)
            nieuw = p.Y <= i.vlak.T + 1 && Leeg(p.X, p.Y - 8)
                ? 1
                : p.X <= i.vlak.L + 1 && Leeg(p.X - 8, p.Y)
                ? 2
                : p.X >= i.vlak.R - 2 && Leeg(p.X + 8, p.Y)
                ? 3
                : 0;
        if (nieuw == plak) return;
        plak = nieuw;
        int half = (k.L + k.R) / 2;
        doel = plak == 2
            ? new N.RECT { L = k.L, T = k.T, R = half, B = k.B }
            : plak == 3
            ? new N.RECT { L = half, T = k.T, R = k.R, B = k.B }
            : k;
        if (plak == 0)
        {
            Weg();
            return;
        }
        if (schim == null)
        {
            schim = new NativeWindow();
            schim.CreateHandle(new CreateParams
            {
                ClassName = "STATIC",
                Caption = "",
                Style = unchecked((int)0x80000004),
                ExStyle = 0x80000 | 0x20 | 0x80 | 0x8000000
            });
            V.SetLayeredWindowAttributes(schim.Handle, 0, 70, 2);
        }
        int g = (int)(8 * d.ss / 100.0);
        var z = new N.RECT { L = doel.L + g, T = doel.T + g, R = doel.R - g, B = doel.B - g };
        N.SetWindowPos(schim.Handle, new IntPtr(-1), z.L, z.T, z.W, z.H, V.STIL | 0x40);
        Ronding.Rond(schim.Handle, Ronding.Gebied(schim.Handle, z, Ronding.Hoek(d.ss / 100.0), 0, 0));
    }

    int Extra { get { return d.soort >= 3 ? d.kap : 0; } } // hier zit onze balk boven het venster in plaats van erin
    static bool Leeg(int x, int y) { return N.MonitorFromPoint(new N.POINT { X = x, Y = y }, 0) == IntPtr.Zero; }

    static void Weg()
    {
        if (schim != null) N.ShowWindow(schim.Handle, 0);
    }

    public void Klaar(bool los)
    {
        d.sleept = false;
        if (los) Stap();
        Weg();
        if (!los || plak == 0)
        {
            if (los) Zet(laatst, true);
            return;
        }
        if (plak == 1)
        {
            Zet(start, true);
            V.PostMessage(d.h, 0x112, new IntPtr(0xF030), IntPtr.Zero);
            return;
        }
        var m = d.marge;
        Zet(new N.RECT { L = doel.L - m.L, T = doel.T - m.T + Extra, R = doel.R + m.R, B = doel.B + m.B }, true);
    }
}

// De onzichtbare rand om een venster waaraan je het groter of kleiner trekt
class Greep : NativeWindow
{
    readonly Ronding.Doel d;
    int m, w, h;
    Sleep sleep;

    public Greep(Ronding.Doel doel)
    {
        d = doel;
        CreateHandle(new CreateParams
        {
            Caption = "",
            Style = unchecked((int)0x80000000),
            ExStyle = 0x80000 | 0x80 | 0x8000000
        });
        V.SetLayeredWindowAttributes(Handle, 0, 1, 2);
    }

    public void Weg()
    {
        if (N.IsWindowVisible(Handle)) N.ShowWindow(Handle, 0);
    }

    public void Bij()
    {
        m = (int)Math.Round(7 * d.ss / 100.0);
        var v = d.vlak;
        int nw = v.W + 2 * m, nh = v.H + 2 * m;
        N.SetWindowPos(Handle, d.h, v.L - m, v.T - m, nw, nh, V.STIL | 0x40 | (N.IsWindowVisible(Handle) ? 4u : 0));
        w = nw;
        h = nh;
    }

    int Raak(int x, int y)
    {
        int k = m * 3;
        bool l = x < m, r = x >= w - m, t = y < m, b = y >= h - m;
        if (!l && !r && !t && !b) return x < k ? y < k ? 13 : 16 : y < k ? 14 : 17;
        if (y < k && (l || t && x < k)) return 13;
        if (y < k && r || t && x >= w - k) return 14;
        if (y >= h - k && l || b && x < k) return 16;
        if (y >= h - k && r || b && x >= w - k) return 17;
        return l ? 10 : r ? 11 : t ? 12 : 15;
    }

    protected override void WndProc(ref Message msg)
    {
        if (msg.Msg == 0x21)
        {
            msg.Result = new IntPtr(3);
            return;
        }
        if (msg.Msg == 0x20)
        {
            N.POINT p;
            N.GetCursorPos(out p);
            V.SetCursor(V.Wijzer(Raak(p.X - d.vlak.L + m, p.Y - d.vlak.T + m)));
            msg.Result = new IntPtr(1);
            return;
        }
        if (msg.Msg == 0x201)
        {
            int l = msg.LParam.ToInt32();
            if (V.Naar(d.h))
            {
                N.POINT p;
                N.GetCursorPos(out p);
                sleep = new Sleep(d, Raak((short)l, (short)(l >> 16)), p);
                V.SetCapture(Handle);
            }
            return;
        }
        if (msg.Msg == 0x200)
        {
            if (sleep != null) sleep.Stap();
            return;
        }
        if (msg.Msg == 0x202 || msg.Msg == 0x215)
        {
            var k = sleep;
            sleep = null;
            if (k != null)
            {
                k.Klaar(msg.Msg == 0x202);
                if (msg.Msg == 0x202) V.ReleaseCapture();
            }
            return;
        }
        base.WndProc(ref msg);
    }
}

// De glazen titelbalk: drie bolletjes links, de naam in het midden. Slepen, dubbelklikken en de rechterknop doen wat je
// gewend bent.
class Balk : NativeWindow
{
    readonly Ronding.Doel d;
    string titel = "";
    int b, g, over, ks = -1, sleepX, sleepY;
    bool binnen, neer;
    int op = -1, vast = -1;
    ulong klik;
    Sleep sleep;
    N.POINT pak;
    IntPtr beeldDc, beeld, was;
    int beeldB, beeldG;
    bool actief;
    public static Color Kleur = Color.FromArgb(70, 80, 110);

    public Balk(Ronding.Doel doel)
    {
        d = doel;
        CreateHandle(new CreateParams { Caption = "", Style = unchecked((int)0x80000000), ExStyle = 0x80 | 0x8000000 });
        titel = Lees();
    }

    string Lees()
    {
        var s = new StringBuilder(300);
        V.InternalGetWindowText(d.h, s, 300);
        return s.ToString();
    }

    public void Opnieuw()
    {
        if (N.IsWindowVisible(Handle)) Schets(); else Ruim();
    }

    static Color Glas(double licht, double deel)
    {
        double g = (Kleur.R * .3 + Kleur.G * .59 + Kleur.B * .11) + 1, f = Math.Min(2.2, 105 / g);
        Func<int, int> k = c =>
            (int)Math.Max(0, Math.Min(255, licht * (1 - deel) + Math.Min(255, c * f) * licht / 105 * deel));
        return Color.FromArgb(255, k(Kleur.R), k(Kleur.G), Math.Min(255, k(Kleur.B) + 3));
    }

    public void Titel()
    {
        var t = Lees();
        if (t == titel) return;
        titel = t;
        Schets();
    }

    public void Weg()
    {
        if (N.IsWindowVisible(Handle)) N.ShowWindow(Handle, 0);
    }

    public void Klaar()
    {
        Ruim();
        DestroyHandle();
    }

    void Ruim()
    {
        if (beeld != IntPtr.Zero)
        {
            N.SelectObject(beeldDc, was);
            N.DeleteObject(beeld);
            N.DeleteDC(beeldDc);
            beeld = IntPtr.Zero;
        }
    }

    // De balk loopt onder het venster een stukje door: bij snel slepen zie je dan geen kier
    public void Bij()
    {
        double s = d.ss / 100.0;
        int r = d.groot ? 0 : Math.Max(1, (int)Math.Round(s));
        over = d.vlak.H > 200 ? (int)(26 * s) : 0;
        int nb = d.vlak.W, ng = d.kap + over;
        bool maat = nb != b || ng != g || ks != d.ss + (d.groot ? 1000 : 0), z = N.IsWindowVisible(Handle);
        b = nb;
        g = ng;
        N.SetWindowPos(Handle, d.h, d.vlak.L, d.vlak.T, b, g, V.STIL | (z ? 4u : 0) | (maat ? 0u : 1u));
        if (maat)
        {
            ks = d.ss + (d.groot ? 1000 : 0);
            var v = d.vlak;
            v.B = v.T + g + 60;
            Ronding.Rond(Handle, Ronding.Gebied(Handle, v, d.groot ? 0 : Ronding.Hoek(s), r, 0));
        }
        if (maat || actief != d.actief || beeld == IntPtr.Zero)
        {
            actief = d.actief;
            Schets();
        }
        if (!z) N.ShowWindow(Handle, 8);
    }

    double S { get { return d.ss / 100.0; } }

    RectangleF Bol(int i)
    {
        double s = S,
            m = 12.5 * s,
            x = (d.groot ? 13 : 14) * s + i * 20.5 * s,
            y = (d.kap - m) / 2 + (d.groot ? 0 : .5 * s);
        return new RectangleF((float)x, (float)y, (float)m, (float)m);
    }

    bool Kan(int i)
    {
        long st = N.Stijl(d.h);
        if ((st & 0x80000) == 0) return false;
        if (i == 1) return (st & 0x20000) != 0;
        if (i == 2) return (st & 0x10000) != 0;
        int m = V.GetMenuState(V.GetSystemMenu(d.h, false), 0xF060, 0);
        return m == -1 || (m & 3) == 0;
    }

    int Raak(int x, int y)
    {
        if (y >= d.kap || x > 14 * S + 3 * 20.5 * S || (N.Stijl(d.h) & 0x80000) == 0) return -1;
        for (int i = 0; i < 3; i++)
        {
            var q = Bol(i);
            q.Inflate((float)(4 * S), (float)(6 * S));
            if (q.Contains(x, y)) return i;
        }
        return -1;
    }

    void Schets()
    {
        if (b <= 0 || g <= 0) return;
        if (beeld == IntPtr.Zero || beeldB != b || beeldG != g)
        {
            Ruim();
            beeldDc = N.CreateCompatibleDC(IntPtr.Zero);
            var kop = new N.BITMAPINFOHEADER { biSize = 40, biWidth = b, biHeight = -g, biPlanes = 1, biBitCount = 32 };
            IntPtr bits;
            beeld = N.CreateDIBSection(beeldDc, ref kop, 0, out bits, IntPtr.Zero, 0);
            was = N.SelectObject(beeldDc, beeld);
            beeldB = b;
            beeldG = g;
            plek = bits;
        }
        float s = (float)S;
        using (var bm = new Bitmap(b, g, b * 4, PixelFormat.Format32bppPArgb, plek))
        using (var q = Graphics.FromImage(bm))
        {
            q.CompositingMode = CompositingMode.SourceCopy;
            using (var v = new LinearGradientBrush(
                new Rectangle(0, -1, b, d.kap + 2),
                Glas(actief ? 70 : 50, .62),
                Glas(actief ? 40 : 38, .5),
                90f))
                q.FillRectangle(v, 0, 0, b, d.kap);
            using (var v = new SolidBrush(Glas(actief ? 40 : 38, .5))) q.FillRectangle(v, 0, d.kap, b, over);
            q.CompositingMode = CompositingMode.SourceOver;
            q.SmoothingMode = SmoothingMode.AntiAlias;
            q.PixelOffsetMode = PixelOffsetMode.HighQuality;
            q.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float hoek = d.groot ? 0 : Ronding.Hoek(s), rn = d.groot ? 0 : (float)Math.Max(1, Math.Round(s));
            using (var v = new LinearGradientBrush(
                new RectangleF(hoek - 1, 0, Math.Max(4, b - 2 * hoek + 2), 4),
                Color.White,
                Color.White,
                0f))
            {
                v.InterpolationColors = new ColorBlend
                {
                    Colors = new[]
                    {
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(actief ? 70 : 34, 255, 255, 255),
                        Color.FromArgb(actief ? 70 : 34, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255)
                    },
                    Positions = new[] { 0f, .2f, .8f, 1f }
                };
                q.FillRectangle(v, hoek, rn, b - 2 * hoek, Math.Max(1, (float)Math.Round(s)));
            } // lichtje op de bovenrand
            bool lijst = (N.Stijl(d.h) & 0x80000) != 0;
            if (lijst)
                for (int i = 0; i < 3; i++) Bolletje(q, i, s);
            using (var f = new Font("Segoe UI Semibold", 12.5f * s, GraphicsUnit.Pixel))
            using (var v = new SolidBrush(Color.FromArgb(actief ? 235 : 130, 255, 255, 255)))
            using (var sf = new StringFormat(StringFormat.GenericTypographic)
            {
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap,
                LineAlignment = StringAlignment.Center,
                Alignment = StringAlignment.Near
            })
            {
                float links = lijst ? 84 * s : 16 * s,
                    breed = q.MeasureString(titel, f, 100000, sf).Width + 2,
                    x = (b - breed) / 2,
                    max = b - links - 16 * s;
                if (x < links) x = links;
                if (max > 10)
                    q.DrawString(titel, f, v, new RectangleF(x, rn, Math.Min(breed + 4, b - x - 12 * s), d.kap), sf);
            }
        }
        V.InvalidateRect(Handle, IntPtr.Zero, false);
        V.UpdateWindow(Handle);
    }

    IntPtr plek;

    static readonly Color[] KLEUR =
    {
        Color.FromArgb(255, 95, 87),
        Color.FromArgb(254, 188, 46),
        Color.FromArgb(40, 200, 64)
    };

    void Bolletje(Graphics q, int i, float s)
    {
        var r = Bol(i);
        bool kan = Kan(i), kleur = kan && (actief || binnen);
        var k = kleur ? KLEUR[i] : Color.FromArgb(kan ? 105 : 60, 255, 255, 255);
        if (vast == i && op == i) k = ControlPaint.Dark(k, .02f);
        using (var v = new SolidBrush(k)) q.FillEllipse(v, r);
        using (var p = new Pen(Color.FromArgb(50, 0, 0, 0), .8f * s)) q.DrawEllipse(p, r);
        if (!binnen || !kan) return;
        float x = r.X + r.Width / 2, y = r.Y + r.Height / 2, a = 2.7f * s;
        using (var p = new Pen(
            Color.FromArgb(165, 0, 0, 0),
            1.35f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            if (i == 0)
            {
                q.DrawLine(p, x - a, y - a, x + a, y + a);
                q.DrawLine(p, x - a, y + a, x + a, y - a);
            }
            else
            {
                a = 3.3f * s;
                q.DrawLine(p, x - a, y, x + a, y);
                if (i == 2 && !d.groot) q.DrawLine(p, x, y - a, x, y + a);
            }
        }
    }

    void Doe(int i)
    {
        if (!V.Naar(d.h) || !Kan(i)) return;
        V.PostMessage(
            d.h,
            0x112,
            new IntPtr(i == 0 ? 0xF060 : i == 1 ? 0xF020 : Ronding.IsZoomed(d.h) ? 0xF120 : 0xF030),
            IntPtr.Zero);
    }

    protected override void WndProc(ref Message m)
    {
        int l = m.Msg >= 0x200 && m.Msg <= 0x205 ? unchecked((int)m.LParam.ToInt64()) : 0,
            x = (short)l,
            y = (short)(l >> 16);
        switch (m.Msg)
        {
            case 0x14:
                m.Result = new IntPtr(1);
                return;
            case 0x0F:
                {
                    V.Verf v;
                    var dc = V.BeginPaint(Handle, out v);
                    if (beeld != IntPtr.Zero) V.BitBlt(dc, 0, 0, b, g, beeldDc, 0, 0, 0x00CC0020);
                    V.EndPaint(Handle, ref v);
                    return;
                }
            case 0x21:
                m.Result = new IntPtr(3);
                return; // klikken maakt niet de balk actief, maar het venster zelf
            case 0x20:
                V.SetCursor(V.PIJL[0]);
                m.Result = new IntPtr(1);
                return;
            case 0x200:
                {
                    if (neer)
                    {
                        if (Math.Abs(x - sleepX) + Math.Abs(y - sleepY) > 3)
                        {
                            neer = false;
                            if (V.IsWindowEnabled(d.h)) sleep = new Sleep(d, 2, pak);
                        }
                    }
                    if (sleep != null)
                    {
                        sleep.Stap();
                        return;
                    }
                    var t = new V.Volg { cb = Marshal.SizeOf(typeof(V.Volg)), vlag = 2, h = Handle };
                    V.TrackMouseEvent(ref t);
                    int nu = Raak(x, y);
                    bool bij = x < 14 * S + 3 * 20.5 * S && y < d.kap && y > 3;
                    if (nu != op || bij != binnen)
                    {
                        op = nu;
                        binnen = bij;
                        Schets();
                    }
                    return;
                }
            case 0x2A3:
                if (op != -1 || binnen)
                {
                    op = -1;
                    binnen = false;
                    Schets();
                }
                return;
            case 0x201:
                {
                    int i = Raak(x, y);
                    if (i >= 0)
                    {
                        vast = i;
                        V.SetCapture(Handle);
                        Schets();
                        return;
                    }
                    bool vrij = V.Naar(d.h);
                    ulong nu = N.GetTickCount64();
                    if (vrij && nu - klik < (ulong)V.GetDoubleClickTime() && Math.Abs(x - sleepX) < 6)
                    {
                        klik = 0;
                        if ((N.Stijl(d.h) & 0x10000) != 0) Doe(2);
                        return;
                    }
                    klik = nu;
                    sleepX = x;
                    sleepY = y;
                    neer = vrij;
                    N.GetCursorPos(out pak);
                    V.SetCapture(Handle);
                    return;
                }
            case 0x215:
                neer = false;
                if (sleep != null)
                {
                    var q = sleep;
                    sleep = null;
                    q.Klaar(false);
                }
                return;
            case 0x202:
                {
                    var q = sleep;
                    sleep = null;
                    V.ReleaseCapture();
                    if (q != null)
                    {
                        q.Klaar(true);
                        neer = false;
                        klik = 0;
                        return;
                    }
                    neer = false;
                    int i = vast;
                    vast = -1;
                    if (i >= 0)
                    {
                        bool raak = Raak(x, y) == i;
                        Schets();
                        if (raak) Doe(i);
                    }
                    return;
                }
            case 0x205:
                if (V.Naar(d.h)) V.PostMessage(d.h, 0x313, IntPtr.Zero, V.Muis());
                return;
        }
        base.WndProc(ref m);
    }
}
