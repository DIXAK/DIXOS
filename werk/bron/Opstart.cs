using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// Starten met Windows, en een snelkoppeling in het Startmenu (die werkt ook als huis-knop: nog eens openen brengt je
// startscherm naar voren)
static class Opstart
{
    const string SLEUTEL = @"Software\Microsoft\Windows\CurrentVersion\Run", NAAM = "DIXOS", INLOG = "--inloggen";

    public static bool Aan
    {
        get
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(SLEUTEL)) return k != null && k.GetValue(NAAM) != null;
            }
            catch
            {
                return false;
            }
        }
    }

    // Windows begint pas een halve minuut tot een minuut na het inloggen aan zijn opstartlijst. Een taak bij het
    // inloggen is er meteen.
    // De opstartlijst blijft als vangnet: staat het startscherm er al, dan doet die tweede start niets.
    public static void Zet(bool aan)
    {
        bool taak = false;
        try
        {
            taak = Taak(aan);
        }
        catch (Exception e)
        {
            Log.Schrijf("Taak bij het inloggen: " + e.Message);
        }
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(SLEUTEL))
            {
                if (aan)
                    k.SetValue(NAAM, "\"" + Application.ExecutablePath + "\" " + INLOG);
                else k.DeleteValue(NAAM, false);
            }
            Log.Schrijf("Starten met Windows: "
                + (!Aan ? "uit" : taak ? "aan, meteen na het inloggen" : "aan, via de opstartlijst"));
        }
        catch (Exception e)
        {
            Log.Schrijf("Starten met Windows: " + e.Message);
        }
    }

    static bool Taak(bool aan)
    {
        dynamic d = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        d.Connect();
        dynamic map = d.GetFolder("\\");
        if (!aan)
        {
            try { map.DeleteTask(NAAM, 0); } catch { }
            return false;
        }
        string wie = WindowsIdentity.GetCurrent().Name;
        dynamic t = d.NewTask(0);
        t.RegistrationInfo.Description = "Laat je startscherm meteen na het inloggen zien";
        t.Principal.UserId = wie;
        t.Principal.LogonType = 3;
        t.Principal.RunLevel = 0;
        t.Settings.Priority = 4;
        t.Settings.ExecutionTimeLimit = "PT0S";
        t.Settings.DisallowStartIfOnBatteries = false;
        t.Settings.StopIfGoingOnBatteries = false;
        t.Settings.MultipleInstances = 2;
        dynamic b = t.Triggers.Create(9);
        b.UserId = wie;
        dynamic a = t.Actions.Create(0);
        a.Path = "\"" + Application.ExecutablePath + "\"";
        a.Arguments = INLOG;
        a.WorkingDirectory = Kern.Map;
        map.RegisterTaskDefinition(NAAM, t, 6, null, null, 3, null);
        return true;
    }

    public static string NaInloggen()
    {
        try
        {
            int s = Process.GetCurrentProcess().SessionId;
            return (DateTime.Now - Process.GetProcessesByName("sihost")
                .Where(p => p.SessionId == s)
                .Min(p => p.StartTime)).TotalSeconds.ToString("0.0")
                + " s";
        }
        catch
        {
            return "? s";
        }
    }

    // Programma's die niet meer zelf met Windows meestarten, maar vlak na het startscherm (instelling naStart,
    // bijvoorbeeld WallpaperEngine en QuickLook). Hun regel staat nog, uitgezet, in de opstartlijst van Windows; is die
    // er niet meer, dan blijven ze uit.
    public static readonly HashSet<string> Na = new HashSet<string>();

    static string[] Regel(string naam)
    {
        if (!Na.Contains(naam)) return null;
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(SLEUTEL))
            {
                var m = Regex.Match(k.GetValue(naam) as string ?? "", "^\\s*\"([^\"]+)\"\\s*(.*)$");
                return m.Success && File.Exists(m.Groups[1].Value)
                    ? new[] { m.Groups[1].Value, m.Groups[2].Value }
                    : null;
            }
        }
        catch
        {
            return null;
        }
    }
#if PROEF
    static readonly DateTime begin = DateTime.Now;

    public static bool Nep
    {
        get
        {
            int z = 0;
            try { z = int.Parse(File.ReadAllText(Path.Combine(Kern.Gegevens, "proef-zonder.txt"))); } catch { }
            return z > 0 && (DateTime.Now - begin).TotalSeconds < z;
        }
    }
#else
    static bool Nep { get { return false; } }
#endif
    public static bool WallpaperDraait
    {
        get
        {
            return !Nep
                && Process.GetProcessesByName("wallpaper32").Length
                    + Process.GetProcessesByName("wallpaper64").Length > 0;
        }
    }

    public static bool WallpaperKomt { get { return !WallpaperDraait && Regel("WallpaperEngine") != null; } }

    public static void Straks()
    {
        if (!WallpaperDraait) Start("WallpaperEngine", "Wallpaper Engine");
        if (Process.GetProcessesByName("QuickLook").Length == 0)
            Kern.Later(12000, () =>
            {
                if (Process.GetProcessesByName("QuickLook").Length == 0) Start("QuickLook", "QuickLook");
            });
    }

    static void Start(string regel, string naam)
    {
        var w = Regel(regel);
        if (w == null) return;
        if (Nep)
        {
            Log.Schrijf("Proef: hier zou " + naam + " starten");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(
                w[0],
                w[1]) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(w[0]) });
            Log.Schrijf(naam + " gestart");
        }
        catch (Exception e)
        {
            Log.Schrijf(naam + " starten: " + e.Message);
        }
    }

    // De tweede is voor de balk bovenin: een klik op DIXOS wisselt tussen Big Picture en je bureaublad
    public static void Snelkoppeling()
    {
        Taal.Lees(Kern.Gegevens);
        string m = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        if (!File.Exists(Path.Combine(m, NAAM + ".lnk")))
            Maak(Path.Combine(m, "DIXOS.lnk"), "", "Startscherm van je pc");
        Maak(Path.Combine(m, "DIXOS wizard.lnk"), "--wizard", Taal.T("Kies opnieuw wat je wel en niet wilt", "Choose again what you do and do not want"));
        Maak(Path.Combine(Kern.Gegevens, "DIXOS.lnk"), "--wissel", "Wissel tussen Big Picture en je bureaublad");
    }

    // Bij het verwijderen: alles terugzetten wat dit programma in Windows heeft veranderd. Alleen wat van deze map is,
    // niet van een tweede exemplaar
    public static void Opruimen()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(SLEUTEL))
                if ((k.GetValue(NAAM) as string ?? "").IndexOf(
                    Application.ExecutablePath,
                    StringComparison.OrdinalIgnoreCase) >= 0
                    || TaakVanMij())
                    Zet(false);
        }
        catch (Exception e)
        {
            Log.Schrijf("Opruimen: " + e.Message);
        }
        try
        {
            Wizard.Terugzetten();
        }
        catch (Exception e)
        {
            Log.Schrijf("Opruimen: " + e.Message);
        }
        if (Muispijl.Aan) Muispijl.Zet(false);
        new WindowsKleur(null).Herstel();
        foreach (var p in new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DIXOS.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), NAAM + ".lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DIXOS wizard.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DIXOS.lnk")
        })
            try
            {
                if (File.Exists(p)
                    && string.Equals(Doel(p), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    File.Delete(p);
            }
            catch (Exception e)
            {
                Log.Schrijf("Snelkoppeling: " + e.Message);
            }
    }

    static bool TaakVanMij()
    {
        try
        {
            dynamic d = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            d.Connect();
            string x = d.GetFolder("\\").GetTask(NAAM).Xml;
            return x.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        catch
        {
            return false;
        }
    }

    static string Doel(string p)
    {
        dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        return (string)w.CreateShortcut(p).TargetPath;
    }

    static void Maak(string p, string opdracht, string uitleg)
    {
        try
        {
            if (File.Exists(p)) return;
            dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic s = w.CreateShortcut(p);
            s.TargetPath = Application.ExecutablePath;
            s.Arguments = opdracht;
            s.WorkingDirectory = Kern.Map;
            s.Description = uitleg;
            s.Save();
            Log.Schrijf("Snelkoppeling gemaakt: " + Path.GetFileName(p));
        }
        catch (Exception e)
        {
            Log.Schrijf("Snelkoppeling: " + e.Message);
        }
    }
}
