using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// HDR van Windows: aan en uit per scherm, de helderheid van gewone (SDR) inhoud, Auto HDR en kalibreren
class Hdr
{
    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint vlag, out uint paden, out uint standen);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(
        uint vlag,
        ref uint paden,
        [Out] byte[] p,
        ref uint standen,
        [Out] byte[] s,
        IntPtr t);

    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] d);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo([In] byte[] d);

    // Nummers uit wingdi.h. Die met "24H2" bestaan pas sinds Windows 11 24H2; daarom steeds eerst proberen en dan
    // terugvallen.
    const int BRON = 1, DOEL = 2, KLEUR = 9, KLEUR_ZET = 10, WITNIVEAU = 11, KLEUR2 = 15 /* 24H2 */, HDR_ZET = 16 /* 24H2 */;
    // niet beschreven door Microsoft, wel wat de schuif in Instellingen gebruikt
    const int WITNIVEAU_ZET = unchecked((int)0xFFFFFFEE);
    const string AUTO = @"Software\Microsoft\DirectX\UserGpuPreferences", AUTO_NAAM = "DirectXUserGlobalSettings";
    const string KALIBRATIE = "Microsoft.WindowsHDRCalibration_8wekyb3d8bbwe";

    class Scherm
    {
        public byte[] doel = new byte[12];
        public string dev, naam;
        public bool kan, aan;
        public int sdr;
    }

    readonly Kern kern;
    readonly object slot = new object();
    public Hdr(Kern k) { kern = k; }

    static byte[] Pakket(byte[] doel, int soort, int maat)
    {
        var d = new byte[maat];
        BitConverter.GetBytes(soort).CopyTo(d, 0);
        BitConverter.GetBytes(maat).CopyTo(d, 4);
        Array.Copy(doel, 0, d, 8, 12);
        return d;
    }

    static byte[] Vraag(byte[] doel, int soort, int maat)
    {
        var d = Pakket(doel, soort, maat);
        return DisplayConfigGetDeviceInfo(d) == 0 ? d : null;
    }

    // Tekst uit een antwoord van Windows (ook gebruikt door Schermen)
    public static string Tekst(byte[] d, int plek, int lang)
    {
        string s = Encoding.Unicode.GetString(d, plek, lang * 2);
        int n = s.IndexOf('\0');
        return (n >= 0 ? s.Substring(0, n) : s).Trim();
    }

    // De schuif van Windows loopt van 0 tot 100, wat overeenkomt met 80 tot 480 nits
    static int NaarProcent(int niveau)
    {
        return Math.Max(0, Math.Min(100, (int)Math.Round((niveau * 80 / 1000.0 - 80) / 4)));
    }

    static int NaarNiveau(int procent) { return (80 + Math.Max(0, Math.Min(100, procent)) * 4) * 1000 / 80; }

    static List<Scherm> Lees()
    {
        var uit = new List<Scherm>();
        uint n, m;
        if (GetDisplayConfigBufferSizes(2, out n, out m) != 0) return uit;
        var p = new byte[n * 72];
        var q = new byte[m * 64];
        if (QueryDisplayConfig(2, ref n, p, ref m, q, IntPtr.Zero) != 0) return uit;
        for (int i = 0; i < n; i++)
        {
            var bron = new byte[12];
            Array.Copy(p, i * 72, bron, 0, 12);
            var s = new Scherm();
            Array.Copy(p, i * 72 + 20, s.doel, 0, 12);
            var b = Vraag(bron, BRON, 84);
            if (b == null) continue;
            s.dev = Tekst(b, 20, 32);
            var t = Vraag(s.doel, DOEL, 420);
            s.naam = t == null ? "Scherm" : Tekst(t, 36, 64);
            var k = Vraag(s.doel, KLEUR2, 36);
            if (k != null)
            {
                uint v = BitConverter.ToUInt32(k, 20);
                s.kan = (v & 0x10) != 0;
                s.aan = BitConverter.ToUInt32(k, 32) == 2;
            }
            else
            {
                k = Vraag(s.doel, KLEUR, 32);
                if (k != null)
                {
                    uint v = BitConverter.ToUInt32(k, 20);
                    s.kan = (v & 1) != 0 && (v & 8) == 0;
                    s.aan = (v & 2) != 0;
                }
            }
            var w = Vraag(s.doel, WITNIVEAU, 24);
            s.sdr = w == null ? 0 : NaarProcent(BitConverter.ToInt32(w, 20));
            uit.Add(s);
        }
        return uit;
    }

    // De schermen (Windows-namen) waarop HDR nu aan staat
    public static HashSet<string> Actief()
    {
        try
        {
            return new HashSet<string>(Lees().Where(x => x.aan).Select(x => x.dev));
        }
        catch
        {
            return new HashSet<string>();
        }
    }

    // Welk scherm hoort bij welk venster van DIXOS
    Dictionary<string, Scherm> Koppel()
    {
        var alle = Lees();
        var uit = new Dictionary<string, Scherm>();
        foreach (var v in kern.Vensters.ToArray())
        {
            if (!v.Aanwezig) continue;
            var vlak = v.Vlak;
            var sc = Screen.AllScreens.FirstOrDefault(x => x.Bounds == vlak);
            var s = sc == null ? null : alle.FirstOrDefault(x => x.dev == sc.DeviceName);
            if (s != null) uit[v.Soort] = s;
        }
        return uit;
    }

    static bool ZetAan(Scherm s, bool aan)
    {
        var d = Pakket(s.doel, HDR_ZET, 24);
        BitConverter.GetBytes(aan ? 1 : 0).CopyTo(d, 20);
        if (DisplayConfigSetDeviceInfo(d) == 0) return true;
        d = Pakket(s.doel, KLEUR_ZET, 24);
        BitConverter.GetBytes(aan ? 1 : 0).CopyTo(d, 20);
        return DisplayConfigSetDeviceInfo(d) == 0;
    }

    static bool ZetSdr(Scherm s, int procent)
    {
        var d = Pakket(s.doel, WITNIVEAU_ZET, 28);
        BitConverter.GetBytes(NaarNiveau(procent)).CopyTo(d, 20);
        d[24] = 1;
        return DisplayConfigSetDeviceInfo(d) == 0;
    }

    public static bool AutoAan
    {
        get
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(AUTO))
                    return k != null && Regex.IsMatch(k.GetValue(AUTO_NAAM) as string ?? "", "AutoHDREnable=1;");
            }
            catch
            {
                return false;
            }
        }
    }

    static void ZetAuto(bool aan)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(AUTO))
        {
            string nu = k.GetValue(AUTO_NAAM) as string ?? "", rest = Regex.Replace(nu, "AutoHDREnable=[^;]*;", "");
            k.SetValue(AUTO_NAAM, rest + "AutoHDREnable=" + (aan ? "1" : "0") + ";", RegistryValueKind.String);
        }
    }

    static bool KalibratieApp
    {
        get
        {
            try
            {
                using (var k =
                    Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repositor"
                        + @"y\Packages"))
                    return k != null
                        && k.GetSubKeyNames().Any(x =>
                            x.StartsWith("Microsoft.WindowsHDRCalibration_", StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }
    }

    // ---- Berichten van het scherm ----
    public void Vraag(string wat, string scherm, double waarde, bool klaar)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                lock (slot) Doe(wat, scherm, waarde, klaar);
            }
            catch (Exception e)
            {
                Log.Schrijf("HDR: " + e.Message);
            }
        });
    }

    void Doe(string wat, string scherm, double waarde, bool klaar)
    {
        Scherm s;
        switch (wat)
        {
            case "aan":
                if (!Koppel().TryGetValue(scherm, out s) || !s.kan) return;
                if (!ZetAan(s, waarde > 0))
                {
                    kern.Meld("HDR omschakelen lukt niet op dit scherm");
                    Log.Schrijf("HDR omschakelen mislukt: " + s.naam);
                }
                else Log.Schrijf("HDR " + (waarde > 0 ? "aan" : "uit") + " op " + s.naam);
                Thread.Sleep(1200);
                if (kern.Sch != null) kern.Sch.Opnieuw();
                break; // het scherm heeft even nodig om te wisselen
            case "sdr":
                if (!Koppel().TryGetValue(scherm, out s) || !s.aan) return;
                ZetSdr(s, (int)Math.Round(waarde));
                if (!klaar) return;
                break;
            case "auto":
                ZetAuto(waarde > 0);
                Log.Schrijf("Auto HDR " + (waarde > 0 ? "aan" : "uit"));
                break;
            case "kalibreer":
                Open(KalibratieApp
                    ? "shell:AppsFolder\\" + KALIBRATIE + "!App"
                    : "ms-windows-store://pdp/?productid=9N7F2SM5D1LR");
                return;
            case "instellingen":
                Open("ms-settings:display-hdr");
                return;
        }
        Stuur();
    }

    static void Open(string doel)
    {
        using (Process.Start(new ProcessStartInfo("explorer.exe", "\"" + doel + "\"") { UseShellExecute = false })) { }
    }

    public void Stuur()
    {
        var k = Koppel();
        kern.Stuur(
            "hdr",
            new
            {
                t = "hdr",
                schermen = k.ToDictionary(
                    x => x.Key,
                    x => (object)new { naam = x.Value.naam, kan = x.Value.kan, aan = x.Value.aan, sdr = x.Value.sdr }),
                auto = AutoAan,
                kalibratie = KalibratieApp
            });
    }
}
