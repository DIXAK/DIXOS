using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// "Terug naar je pc": komt tevoorschijn in de zwarte rand naast het beeld van je Mac, zodra je muis daar is. Daarna
// verdwijnt hij weer, zodat er niets in je scherm kan inbranden.
// Is er geen rand, of kan de muis er niet komen, dan staat er in het begin even welke toetsen je terugbrengen.
class Terugknop : Form
{
    [StructLayout(LayoutKind.Sequential)] struct Punt
    {
        public int x, y;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Meng
    {
        public byte op, vlag, alfa, soort;
    }

    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(
        IntPtr h,
        IntPtr naar,
        ref Punt plek,
        ref Punt maat,
        IntPtr van,
        ref Punt bron,
        int kleur,
        ref Meng m,
        int vlag);

    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr h);
    readonly Mac mac;
    readonly IntPtr beeld;
    readonly Rectangle scherm;
    readonly int rand;
    readonly float s;
    readonly string tekst;
    readonly bool uitleg, rond;
    readonly Size maat;
    readonly Timer t = new Timer { Interval = 90 };
    double zicht;
    bool licht, gedaan;
    long begin, sinds, laatst;
    Bitmap plaat;
    static long Nu { get { return (long)N.GetTickCount64(); } }

    public Terugknop(Mac m, IntPtr venster, Rectangle waar, Size stroom)
    {
        mac = m;
        beeld = venster;
        scherm = waar;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Cursor = Cursors.Hand;
        int d = GetDpiForWindow(venster);
        s = (d > 0 ? d : 96) / 96f;
        double k = Math.Min((double)waar.Width / stroom.Width, (double)waar.Height / stroom.Height);
        rand = (int)((waar.Width - stroom.Width * k) / 2);
        uitleg = rand < 76 * s || Screen.AllScreens.Length < 2;
#if PROEF
        if (Mac.NepKnop) uitleg = rand < 76 * s;
#endif
        tekst = uitleg ? "Terug naar je pc:  Ctrl + Alt + Shift + Q" : "Terug naar je pc";
        SizeF w;
        using (var b = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(b))
        using (var f = Letter()) w = g.MeasureString(tekst, f, 9999, StringFormat.GenericTypographic);
        int h = (int)(52 * s), breed = (int)(w.Width + (uitleg ? 52 : 78) * s);
        rond = !uitleg && breed + 40 * s > rand;
        maat = new Size(rond ? h : breed, h);
        if (uitleg)
            Zet(scherm.X + (scherm.Width - maat.Width) / 2, scherm.Y + (int)(26 * s));
        else Zet(scherm.Right - rand / 2 - maat.Width / 2, scherm.Y + scherm.Height / 2 - h / 2);
        t.Tick += (o, e) => Tik();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var c = base.CreateParams;
            c.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x8000000;
            return c;
        }
    } // doorzichtig, blijft voor, staat niet in het dock en pakt het toetsenbord niet af

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = new IntPtr(3);
            return;
        }
        base.WndProc(ref m);
    }

    Font Letter() { return new Font("Segoe UI Semibold", 15.5f * s, GraphicsUnit.Pixel); }
    int px, py;

    void Zet(int x, int y)
    {
        px = x;
        py = y;
    }

    public void Begin()
    {
        begin = laatst = Nu;
        CreateHandle();
        t.Start();
    }

    void Tik()
    {
        long nu = Nu;
        if (!N.IsWindow(beeld))
        {
            Close();
            return;
        }
        N.POINT p;
        N.GetCursorPos(out p);
#if PROEF
        if (Mac.NepMuis != null)
        {
            p.X = Mac.NepMuis.Value.X;
            p.Y = Mac.NepMuis.Value.Y;
        }
#endif
        bool klein = N.IsIconic(beeld),
            erop = zicht > .3 && new Rectangle(px, py, maat.Width, maat.Height).Contains(p.X, p.Y),
            doel = false;
        if (uitleg)
            doel = nu - begin < 6000;
        else
        {
            bool langs = scherm.Contains(p.X, p.Y) && (p.X < scherm.X + rand || p.X >= scherm.Right - rand),
                vast = N.GetAsyncKeyState(1) < 0 || N.GetAsyncKeyState(2) < 0;
            if (!langs)
                sinds = 0;
            else
            {
                laatst = nu;
                if (sinds == 0) sinds = nu;
            }
            if (langs && zicht <= .01 && nu - sinds > 180 && !vast)
            {
                bool links = p.X < scherm.X + rand;
                Zet(
                    (links ? scherm.X + rand / 2 : scherm.Right - rand / 2) - maat.Width / 2,
                    Math.Max(
                        scherm.Y + (int)(70 * s),
                        Math.Min(p.Y - maat.Height / 2, scherm.Bottom - maat.Height - (int)(70 * s))));
                gedaan = true;
            }
            doel = !gedaan && nu - begin < 5000
                || langs && (zicht > 0 || nu - sinds > 180 && !vast)
                || zicht > 0 && nu - laatst < 420;
            if (nu - begin > 5000) gedaan = true;
        }
        if (klein) doel = false;
        double was = zicht;
        zicht = Math.Max(0, Math.Min(1, zicht + (doel ? .11 : -.09)));
        if (klein) zicht = 0;
        bool anders = erop != licht;
        licht = erop;
        if (zicht != was || anders) Teken(anders);
        if (zicht == 0 && was > 0) N.ShowWindow(Handle, 0);
        int tempo = zicht != was || zicht > 0 ? 15 : 90;
        if (t.Interval != tempo) t.Interval = tempo;
        if (uitleg && zicht == 0 && nu - begin > 6500) Close();
    }

    void Teken(bool nieuw)
    {
        if (plaat == null || nieuw)
        {
            if (plaat != null) plaat.Dispose();
            plaat = new Bitmap(maat.Width, maat.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(plaat))
            using (var pad = new GraphicsPath())
            using (var f = Letter())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float h = maat.Height - 2, b = maat.Width - 2;
                pad.AddArc(1, 1, h, h, 90, 180);
                pad.AddArc(1 + b - h, 1, h, h, 270, 180);
                pad.CloseFigure();
                bool wit = licht && !uitleg;
                var ink = wit ? Color.FromArgb(20, 24, 31) : Color.FromArgb(245, 247, 250);
                using (var k =
                    new SolidBrush(wit ? Color.FromArgb(246, 240, 243, 248) : Color.FromArgb(240, 40, 45, 56)))
                    g.FillPath(k, pad);
                using (var q = new Pen(Color.FromArgb(wit ? 0 : 46, 255, 255, 255), Math.Max(1, s))) g.DrawPath(q, pad);
                float x = uitleg ? 26 * s : 22 * s, m = maat.Height / 2f;
                if (!uitleg)
                {
                    if (rond) x = maat.Width / 2f - 8.5f * s;
                    using (var q = new Pen(
                        ink,
                        2.3f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        g.DrawLines(
                            q,
                            new[]
                            {
                                new PointF(x + 7 * s, m - 6.5f * s),
                                new PointF(x + .5f * s, m),
                                new PointF(x + 7 * s, m + 6.5f * s)
                            });
                        g.DrawLine(q, x + 1 * s, m, x + 17 * s, m);
                    }
                    x += 30 * s;
                }
                if (!rond)
                    using (var k = new SolidBrush(ink))
                    {
                        var z = g.MeasureString(tekst, f, 9999, StringFormat.GenericTypographic);
                        g.DrawString(tekst, f, k, x, m - z.Height / 2 - .5f * s, StringFormat.GenericTypographic);
                    }
            }
        }
        var dc = N.CreateCompatibleDC(IntPtr.Zero);
        var bm = plaat.GetHbitmap(Color.FromArgb(0));
        var oud = N.SelectObject(dc, bm);
        var plek = new Punt { x = px, y = py + (int)((1 - zicht) * 10 * s) };
        var gr = new Punt { x = maat.Width, y = maat.Height };
        var nul = new Punt();
        var e = zicht * zicht * (3 - 2 * zicht);
        var a = new Meng { alfa = (byte)(255 * e), soort = 1 };
        UpdateLayeredWindow(Handle, IntPtr.Zero, ref plek, ref gr, dc, ref nul, 0, ref a, 2);
        N.SelectObject(dc, oud);
        N.DeleteObject(bm);
        N.DeleteDC(dc);
        if (zicht > 0 && !N.IsWindowVisible(Handle))
            N.SetWindowPos(
                Handle,
                N.BOVENOP,
                0,
                0,
                0,
                0,
                N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE | N.SWP_SHOWWINDOW);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !uitleg)
        {
            t.Stop();
            N.ShowWindow(Handle, 0);
            mac.Terug();
        }
    }

    protected override void Dispose(bool weg)
    {
        if (weg)
        {
            t.Dispose();
            if (plaat != null) plaat.Dispose();
        }
        base.Dispose(weg);
    }
}
