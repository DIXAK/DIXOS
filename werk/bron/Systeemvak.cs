using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Klein pictogram naast de klok van Windows: één klik wisselt tussen Big Picture en je bureaublad. Vooral handig als je
// geen Mac-balkje hebt.
class Systeemvak
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string pad, int nr, IntPtr[] groot, IntPtr[] klein, uint n);

    static Icon Klein()
    {
        var k = new IntPtr[1];
        return ExtractIconEx(Application.ExecutablePath, 0, null, k, 1) > 0 && k[0] != IntPtr.Zero
            ? Icon.FromHandle(k[0])
            : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }

    readonly NotifyIcon n;

    public Systeemvak(Kern k)
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Big Picture", null, (s, e) => k.Thuis());
        m.Items.Add("Naar je bureaublad", null, (s, e) =>
        {
            if (!k.Bureau) k.Wissel();
        });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("DIXOS afsluiten", null, (s, e) => k.Stop());
        n = new NotifyIcon { Text = "DIXOS", Icon = Klein(), ContextMenuStrip = m, Visible = true };
        n.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left) k.Wissel();
        };
        Application.ApplicationExit += (s, e) => Weg();
    }

    public void Weg()
    {
        try
        {
            n.Visible = false;
            n.Dispose();
        }
        catch { }
    }
}
