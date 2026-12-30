using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// Doorzichtig venster vlak boven het bureaublad en onder al je andere vensters
class Venster : Form
{
    public readonly string Soort;
    readonly Kern kern;
    public Rectangle Vlak;
    public CoreWebView2Controller Ctl;
    public CoreWebView2 Web;
    public volatile bool Zichtbaar = true;
    public bool Klaar, ZwartGezien;
    public float[] Palet;
    public IntPtr Greep;
    public string Achter;
    public string DoorWie = "";

    public string Status()
    {
        return Soort
            + ": zichtbaar="
            + Zichtbaar
            + " web="
            + (Ctl == null ? "-" : Ctl.IsVisible.ToString())
            + " venster="
            + Visible
            + " weg="
            + Weg
            + " vooraan="
            + vooraan
            + " afgedekt door="
            + DoorWie;
    }

    public volatile bool Aanwezig;
    CoreWebView2SharedBuffer buf;
    public IntPtr Geheugen;
    public ulong GeheugenMaat;
    CoreWebView2Environment env;
    bool vooraan;
    const string HOST = "dixos.example";

    public Venster(Kern k, string soort, Rectangle vlak)
    {
        kern = k;
        Soort = soort;
        Vlak = vlak;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Text = soort == "home" ? "DIXOS Home" : "DIXOS Paneel";
        BackColor = Color.Black;
        Bounds = vlak;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.Style = unchecked((int)0x80000000) | 0x02000000 | 0x04000000;
            p.ExStyle = 0x80;
            return p;
        }
    } // popup, geen taakbalkknop

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        IntPtr r = N.CreateRectRgn(0, 0, -1, -1);
        var b = new N.DWM_BLURBEHIND { dwFlags = 3, aan = true, rgn = r };
        N.DwmEnableBlurBehindWindow(Handle, ref b);
        N.DeleteObject(r);
        int ja = 1;
        N.DwmSetWindowAttribute(Handle, 12, ref ja, 4); /* niet meedoen met 'bureaublad gluren' */
        N.DwmSetWindowAttribute(Handle, 33, ref ja, 4); // en in Windows 11 geen ronde hoeken aan je hele scherm
    }

    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Color.Black); }

    public async Task Maak(CoreWebView2Environment e)
    {
        env = e;
        CreateHandle();
        Greep = Handle;
        Ctl = await env.CreateCoreWebView2ControllerAsync(Handle);
        Web = Ctl.CoreWebView2;
        Ctl.DefaultBackgroundColor = Color.FromArgb(0, 0, 0, 0);
        Ctl.AllowExternalDrop = false;
        Ctl.Bounds = new Rectangle(0, 0, Vlak.Width, Vlak.Height);
        Passend();
        Ctl.RasterizationScaleChanged += (o, a) => Passend();
        var s = Web.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.AreDevToolsEnabled = false;
        s.IsBuiltInErrorPageEnabled = false;
        s.AreHostObjectsAllowed = false;
        Web.SetVirtualHostNameToFolderMapping(
            HOST,
            Path.Combine(Kern.Map, "web"),
            CoreWebView2HostResourceAccessKind.Allow);
        Web.SetVirtualHostNameToFolderMapping(
            "beeld.example",
            Path.Combine(Kern.Gegevens, "beeld"),
            CoreWebView2HostResourceAccessKind.Allow);
        if (Directory.Exists(kern.Progs.SteamBeeld))
            Web.SetVirtualHostNameToFolderMapping(
                "steam.example",
                kern.Progs.SteamBeeld,
                CoreWebView2HostResourceAccessKind.Allow);
        // Alleen onze eigen pagina; nooit iets van internet in dit venster
        Web.NavigationStarting += (o, a) =>
        {
            if (!a.Uri.StartsWith("https://" + HOST + "/")) a.Cancel = true;
        };
        Web.NewWindowRequested += (o, a) => { a.Handled = true; };
        Web.PermissionRequested += (o, a) =>
        {
            a.State = CoreWebView2PermissionState.Deny;
            a.Handled = true;
        };
        Web.WebMessageReceived += (o, a) =>
        {
            if (!a.Source.StartsWith("https://" + HOST + "/")) return;
            try
            {
                kern.Bericht(this, a.WebMessageAsJson);
            }
            catch (Exception x)
            {
                Log.Schrijf("Bericht: " + x);
            }
        };
        Web.ProcessFailed += (o, a) =>
        {
            Log.Schrijf(Soort + ": onderdeel gestopt (" + a.ProcessFailedKind + ")");
            if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited
                || a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                Kern.Later(1500, () => Web.Reload());
            else if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) Kern.Herstart();
        };
        MaakGeheugen();
        Web.Navigate("https://" + HOST + "/" + Soort + ".html");
        Toon();
    }

    // Alles is ontworpen voor een scherm van 1152 punten hoog (het paneel: 1080 breed als het staat, 1080 hoog als het
    // ligt). Op een ander scherm schaalt alles mee, tot aan wat nog goed leesbaar is.
    // Je eigen maat (Aanpassen), bovenop wat bij het scherm past
    double EigenMaat()
    {
        object w = kern.Alg(Soort == "home" ? "schaalHome" : "schaalPhilips");
        try
        {
            return w == null ? 1 : Math.Max(.8, Math.Min(1.3, Convert.ToDouble(w)));
        }
        catch
        {
            return 1;
        }
    }

    public void Herschaal()
    {
        Passend();
        Randen();
    }

    public double Zoom = 1;

    void Passend()
    {
        if (Ctl == null) return;
#if PROEF
        if (Kern.Los && Ctl.RasterizationScale != kern.NepSchaal[Nr])
        {
            Ctl.ShouldDetectMonitorScaleChanges = false;
            Ctl.RasterizationScale = kern.NepSchaal[Nr];
        }
#endif
        double s = Ctl.RasterizationScale,
            b = Vlak.Width / s,
            h = Vlak.Height / s,
            z = Soort == "home"
                ? Math.Max(Math.Min(h / 1152, b / 1200), Math.Min(.8, Math.Min(h / 860, b / 1200)))
                : h > b
                ? Math.Max(Math.Min(h / 1840, b / 1080), Math.Min(.8, Math.Min(h / 1700, b / 940)))
                : Math.Max(Math.Min(h / 1080, b / 1500), Math.Min(.8, Math.Min(h / 900, b / 1500)));
        z *= EigenMaat();
        z = Math.Abs(z - 1) < .03 ? 1 : Math.Round(Math.Min(3, z), 3);
        if (Math.Abs(Ctl.ZoomFactor - z) < .0005)
        {
            Zoom = z;
            return;
        }
        Zoom = z;
        Ctl.ZoomFactor = z;
        Log.Schrijf(Soort
            + ": "
            + Vlak.Width
            + "x"
            + Vlak.Height
            + " op "
            + Math.Round(s * 100)
            + "%, maat "
            + Math.Round(z * 100)
            + "%");
    }

    // Ruimte die de taakbalk van Windows inneemt (boven, rechts, onder, links), in de maten van de pagina
    int Nr { get { return Soort == "home" ? 0 : 1; } }
    public int[] Rand = new int[4];
    string randen = "0,0,0,0";

    public void Randen()
    {
        if (Ctl == null) return;
        var i = new N.MONITORINFO { cb = 40 };
        if (!N.GetMonitorInfo(N.MonitorFromWindow(Handle, 2), ref i)) return;
        var r = new[] { i.werk.T - i.vlak.T, i.vlak.R - i.werk.R, i.vlak.B - i.werk.B, i.werk.L - i.vlak.L };
#if PROEF
        if (Kern.Los) r = new[] { 0, 0, kern.NepBalk[Nr], 0 };
#endif
        double f = Ctl.RasterizationScale * Zoom;
        for (int k = 0; k < 4; k++) r[k] = r[k] < 8 ? 0 : (int)Math.Ceiling(r[k] / f);
        string j = string.Join(",", r);
        if (j == randen) return;
        randen = j;
        Rand = r;
        if (Klaar) Post("{\"t\":\"randen\",\"r\":[" + j + "]}");
    }

    void MaakGeheugen()
    {
        ulong n = (ulong)(Vlak.Width / 4 * (Vlak.Height / 4)) * 8;
        if (buf != null && GeheugenMaat == n) return;
        lock (Slot)
        {
            var oud = buf;
            Geheugen = IntPtr.Zero;
            buf = env.CreateSharedBuffer(n);
            GeheugenMaat = n;
            Geheugen = buf.Buffer;
            if (oud != null)
                try { oud.Close(); } catch { }
        }
    }

    public readonly object Slot = new object(); // zolang het beeld geschreven wordt, mag het geheugen niet wisselen
    public void StuurGeheugen() { Web.PostSharedBufferToScript(buf, CoreWebView2SharedBufferAccess.ReadOnly, "{}"); }

    public void Toon()
    {
        N.SetWindowPos(
            Handle,
            N.ONDER,
            Vlak.X,
            Vlak.Y,
            Vlak.Width,
            Vlak.Height,
            N.SWP_NOACTIVATE | (Weg ? 0 : N.SWP_SHOWWINDOW));
        if (!Visible && !Weg) Visible = true;
        Aanwezig = true;
        if (Ctl != null) Ctl.IsVisible = Zichtbaar;
        HoudBovenBureau();
    }

    // Op je bureaublad is het startscherm helemaal weg, zodat je dat gewoon kunt gebruiken
    public bool Weg;

    public void ZetWeg(bool weg)
    {
        Weg = weg;
        if (weg)
        {
            Zakken();
            ZetZicht(false);
            Hide();
        }
        else Toon();
    }

    public void Verberg()
    {
        Aanwezig = false;
        Zichtbaar = false;
        try
        {
            if (Ctl != null) Ctl.IsVisible = false;
        }
        catch { }
        Hide();
    }

    public bool OpPlek
    {
        get
        {
            N.RECT q;
            return !Visible
                || !N.GetWindowRect(Handle, out q)
                || q.L == Vlak.Left && q.T == Vlak.Top && q.R == Vlak.Right && q.B == Vlak.Bottom;
        }
    }

    public void Zet(Rectangle r)
    {
        if (r == Vlak)
        {
            Passend();
            Toon();
            return;
        }
        Vlak = r;
        N.SetWindowPos(Handle, N.ONDER, r.X, r.Y, r.Width, r.Height, N.SWP_NOACTIVATE);
        if (Ctl != null)
        {
            Ctl.Bounds = new Rectangle(0, 0, r.Width, r.Height);
            Passend();
            MaakGeheugen();
            StuurGeheugen();
        }
        HoudBovenBureau();
    }

    public void ZetZicht(bool aan)
    {
        if (Ctl == null || Zichtbaar == aan && Ctl.IsVisible == aan) return;
        Zichtbaar = aan;
        try { Ctl.IsVisible = aan; } catch { }
        if (aan) Post("{\"t\":\"zicht\",\"aan\":true}");
    }

    public void Post(string j)
    {
        Kern.Ui.Post(_ =>
        {
            try
            {
                if (Web != null) Web.PostWebMessageAsJson(j);
            }
            catch { }
        }, null);
    }

    public void NaarVoren()
    {
        // Een lege muisbeweging geeft Windows toestemming om dit venster actief te maken
        Invoer.Leeg();
        N.SetForegroundWindow(Handle);
        try { Ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
    }

    // Na Windows+D ligt het bureaublad van Windows overal overheen. Staat er op dit scherm geen venster open, dan gaat
    // dit venster er tijdelijk net boven.
    // In alle andere gevallen blijft het onderop: het mag nooit over je mappen en programma's heen liggen.
    public void HoudBovenBureau()
    {
        bool boven = !Weg && kern.BureauVooraan() && !kern.VensterOp(this);
        if (!boven)
        {
            Zakken();
            return;
        }
        if (!vooraan)
        {
            vooraan = true;
            N.SetWindowPos(
                Handle,
                N.BOVENOP,
                0,
                0,
                0,
                0,
                N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE | N.SWP_NOOWNERZORDER);
        }
        OnderDock();
    }

    public void Zakken()
    {
        if (!vooraan) return;
        vooraan = false;
        N.SetWindowPos(
            Handle,
            N.ONDER,
            0,
            0,
            0,
            0,
            N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE | N.SWP_NOOWNERZORDER);
    }

    // Het dock en de balk bovenin, of de gewone taakbalk, horen er ook dan voor te blijven, zodat je ze kunt aanklikken
    void OnderDock()
    {
        IntPtr dock = IntPtr.Zero;
        bool zelf = false, ervoor = false;
        N.EnumWindows((h, l) =>
        {
            if (h == Handle)
                zelf = true;
            else if ((N.ExStijl(h) & 8) != 0
                && N.IsWindowVisible(h)
                && (N.Klasse(h).EndsWith("TrayWnd") || kern.ProcesNaam(h) == "seelen-ui"))
            {
                dock = h;
                ervoor |= zelf;
            }
            return true;
        }, IntPtr.Zero);
        if (ervoor)
            N.SetWindowPos(
                Handle,
                dock,
                0,
                0,
                0,
                0,
                N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE | N.SWP_NOOWNERZORDER);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x46 && !vooraan && IsHandleCreated)
        {
            var p = (N.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(N.WINDOWPOS));
            if ((p.flags & N.SWP_NOZORDER) == 0)
            {
                p.na = N.ONDER;
                Marshal.StructureToPtr(p, m.LParam, false);
            }
        } // altijd onderaan blijven
        if (m.Msg == 0x112 && ((int)m.WParam & 0xFFF0) == 0xF020) return; // niet wegklappen
        if (m.Msg == 0x10)
        {
            if (!sluiten) return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x07 && Ctl != null)
            try { Ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
        if (m.Msg == 0x03 && Ctl != null)
            try { Ctl.NotifyParentWindowPositionChanged(); } catch { }
    }

    bool sluiten;

    public void Sluit()
    {
        sluiten = true;
        try
        {
            if (Ctl != null) Ctl.Close();
        }
        catch { }
        Close();
    }

#if PROEF
    // Controleplaatje: alleen dit eigen venster, over het beeld van Wallpaper Engine heen
    public async Task Foto(string pad)
    {
        using (var ms = new MemoryStream())
        {
            await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
            ms.Position = 0;
            using (var boven = new Bitmap(ms))
            using (var onder = kern.Beeld.Laatste(this))
            using (var uit = new Bitmap(boven.Width, boven.Height))
            {
                using (var g = Graphics.FromImage(uit))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    if (onder != null) g.DrawImage(onder, 0, 0, uit.Width, uit.Height);
                    g.DrawImage(boven, 0, 0, uit.Width, uit.Height);
                }
                uit.Save(pad, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
#endif
}
