using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// De onderdelen onder "Snel" op het tweede scherm: geluid, WhatsApp, Mullvad en de schijfopschoner.
class Extra
{
    readonly Kern kern;
    readonly string geluidPad;
    System.Threading.Timer wacht;
    public readonly Delen Deel;

    public Extra(Kern k)
    {
        kern = k;
        Deel = new Delen(k);
        geluidPad = Path.Combine(Kern.Gegevens, "geluid.txt");
        if (Kern.Los) return; // de testversie verandert niets aan het geluid
        try
        {
            if (File.Exists(geluidPad))
            {
                string s = File.ReadAllText(geluidPad).Trim();
                if (s != "") Geluid.Vast = s;
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Geluid: " + e.Message);
        }
        Geluid.VastGewijzigd = Bewaar;
        wacht = new System.Threading.Timer(_ => Bewaak(), null, 3000, 2000);
    }

    void Bewaar()
    {
        try
        {
            File.WriteAllText(geluidPad, Geluid.Vast ?? "");
        }
        catch (Exception e)
        {
            Log.Schrijf("Geluid bewaren: " + e.Message);
        }
    }

    // "Altijd dit apparaat": neemt Windows zelf een ander (een controller die aangaat), dan zetten we het terug
    int bezig;

    void Bewaak()
    {
        string vast = Geluid.Vast;
        if (vast == null || Interlocked.Exchange(ref bezig, 1) == 1) return;
        try
        {
            var l = Geluid.Lijst();
            var nu = l.FirstOrDefault(u => u.aan);
            var wil = l.FirstOrDefault(u => u.id == vast);
            // Tijdens streamen naar de Mac kiest Sunshine zelf "Steam Streaming Speakers"; daar blijven we van af
            if (wil != null
                && nu != null
                && nu.id != vast
                && nu.naam.IndexOf("Steam Streaming Speakers", StringComparison.OrdinalIgnoreCase) < 0
                && nu.bij.IndexOf("Steam Streaming Speakers", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Geluid.Zet(vast);
                Log.Schrijf("Geluid teruggezet: " + wil.naam + " " + wil.bij);
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Geluid bewaken: " + e.Message);
        }
        finally
        {
            bezig = 0;
        }
    }

    public void GeluidVraag(string wat, string id, bool waarde)
    {
        if (!Kern.Los)
        {
            if (wat == "kies" && Geluid.Zet(id))
            {
                if (Geluid.Vast != null)
                {
                    Geluid.Vast = id;
                    Bewaar();
                }
            }
            else if (wat == "toon")
            {
                if (!waarde && Geluid.Vast == id)
                {
                    Geluid.Vast = null;
                    Bewaar();
                }
                if (!Geluid.Zichtbaar(id, waarde)) kern.Meld("Windows laat dit apparaat niet aanpassen");
                Thread.Sleep(400);
            }
            else if (wat == "vast")
            {
                var nu = Geluid.Lijst().FirstOrDefault(u => u.aan);
                Geluid.Vast = waarde && nu != null ? nu.id : null;
                Bewaar();
            }
        }
        kern.Stuur(
            "geluid",
            new
            {
                t = "geluid",
                vast = Geluid.Vast != null,
                uit = Geluid.Alles(0).Select(u => new { u.id, u.naam, u.bij, u.aan, u.zichtbaar }).ToArray(),
                @in = Geluid.Alles(1).Select(u => new { u.id, u.naam, u.bij, u.aan, u.zichtbaar }).ToArray()
            });
    }

    // ---- WhatsApp en Mullvad ----
    const string MULLVAD = @"C:\Program Files\Mullvad VPN\resources\mullvad.exe";

    static string Draai(string arg)
    {
        var i = new ProcessStartInfo(
            MULLVAD,
            arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        using (var p = Process.Start(i))
        {
            string s = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return s;
        }
    }

    static string Mullvad()
    {
        if (!File.Exists(MULLVAD)) return "weg";
        try
        {
            string s = Draai("status").TrimStart();
            return s.StartsWith("Connected", StringComparison.OrdinalIgnoreCase)
                || s.StartsWith("Connecting", StringComparison.OrdinalIgnoreCase)
                ? "aan"
                : "uit";
        }
        catch
        {
            return "uit";
        }
    }

    public void Snel(string wat)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                if (wat == "whatsapp" || wat == "revolut")
                {
                    string brave =
                        new[]
                        {
                            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                        }
                            .Select(m => Path.Combine(m, @"BraveSoftware\Brave-Browser\Application\brave.exe"))
                            .FirstOrDefault(File.Exists);
                    // Eigen venster van de site zelf: inloggen doe je daar, DIXOS ziet je gegevens niet
                    string url = wat == "revolut" ? "https://app.revolut.com" : "https://web.whatsapp.com";
                    N.AllowSetForegroundWindow(-1);
                    if (brave != null) Process.Start(brave, "--app=" + url); else Process.Start(url);
                }
                else if (wat == "mullvad")
                {
                    string s = Mullvad();
                    if (s == "weg")
                    {
                        N.AllowSetForegroundWindow(-1);
                        Process.Start("https://mullvad.net/download/vpn/windows");
                        kern.Meld("Mullvad staat nog niet op deze pc");
                    }
                    else
                    {
                        Draai(s == "aan" ? "disconnect" : "connect");
                        Thread.Sleep(1500);
                        kern.Meld(s == "aan" ? "Mullvad uit" : "Mullvad aan");
                    }
                }
                kern.Stuur("snel", new { t = "snel", mullvad = Mullvad() });
            }
            catch (Exception e)
            {
                Log.Schrijf("Snel " + wat + ": " + e.Message);
                kern.Meld("Dat lukte niet");
            }
        });
    }

    // ---- Schijfopschoner ----
    [StructLayout(LayoutKind.Sequential)] struct PRULLEN
    {
        public int cb;
        public long maat, aantal;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHQueryRecycleBin(string pad, ref PRULLEN p);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHEmptyRecycleBin(IntPtr h, string pad, int vlag);

    class Soort
    {
        public string id, naam, uitleg;
        public bool aan;
        public int uren;
        public string[] mappen;
    }

    static Soort[] Soorten()
    {
        string l = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            w = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            b = Path.Combine(l, @"BraveSoftware\Brave-Browser\User Data");
        var brave = new List<string>();
        try
        {
            if (Directory.Exists(b))
                foreach (var p in Directory.GetDirectories(b))
                    foreach (var n in new[] { "Cache", "Code Cache", "GPUCache" }) brave.Add(Path.Combine(p, n));
        }
        catch (Exception e)
        {
            Log.Schrijf("Brave-cache: " + e.Message);
        }
        return new[] {
            new Soort
            {
                id = "temp",
                naam = "Tijdelijke bestanden",
                uitleg = "Ouder dan een dag",
                aan = true,
                uren = 24,
                mappen = new[] { Path.GetTempPath(), Path.Combine(w, "Temp") }
            },
            new Soort
            {
                id = "brave",
                naam = "Brave-cache",
                uitleg = "Websites laden daarna één keer wat trager; je blijft ingelogd",
                aan = true,
                mappen = brave.ToArray()
            },
            new Soort
            {
                id = "crash",
                naam = "Crashverslagen",
                uitleg = "Alleen nuttig bij foutzoeken",
                aan = true,
                mappen = new[] { Path.Combine(l, "CrashDumps") }
            },
            new Soort
            {
                id = "shader",
                naam = "Shadercache",
                uitleg = "Games bouwen dit opnieuw op en haperen dan even",
                mappen = new[] { Path.Combine(l, @"NVIDIA\DXCache"), Path.Combine(l, "D3DSCache") }
            }
        };
    }

    // Volgt nooit een koppeling binnen een map, zodat er niets buiten die map geraakt wordt
    static IEnumerable<FileInfo> Bestanden(string map)
    {
        var rij = new Stack<DirectoryInfo>();
        rij.Push(new DirectoryInfo(map));
        while (rij.Count > 0)
        {
            FileSystemInfo[] l;
            try
            {
                l = rij.Pop().GetFileSystemInfos();
            }
            catch
            {
                continue;
            }
            foreach (var x in l)
            {
                var d = x as DirectoryInfo;
                if (d != null)
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) == 0) rij.Push(d);
                }
                else
                    yield return (FileInfo)x;
            }
        }
    }

    static bool Koppeling(string map)
    {
        try
        {
            return (File.GetAttributes(map) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    int opruimt;

    public void Opschonen(string wat, string keuze)
    {
        if (Interlocked.Exchange(ref opruimt, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                long gewist = -1;
                var gekozen = (keuze ?? "").Split(',');
                if (wat == "wis" && !Kern.Los)
                {
                    gewist = 0;
                    foreach (var s in Soorten().Where(q => gekozen.Contains(q.id)))
                        foreach (var m in s.mappen.Where(Directory.Exists))
                            foreach (var f in Bestanden(m).ToArray())
                            {
                                try
                                {
                                    if (s.uren > 0 && f.LastWriteTimeUtc > DateTime.UtcNow.AddHours(-s.uren)) continue;
                                    long n = f.Length;
                                    f.Delete();
                                    gewist += n;
                                }
                                catch { }
                            }
                    if (gekozen.Contains("prullenbak"))
                    {
                        var p = new PRULLEN { cb = Marshal.SizeOf(typeof(PRULLEN)) };
                        SHQueryRecycleBin(null, ref p);
                        if (SHEmptyRecycleBin(IntPtr.Zero, null, 7) == 0) gewist += p.maat;
                    }
                    Log.Schrijf("Opgeschoond (" + keuze + "): " + (gewist >> 20) + " MB");
                }
                var uit = new List<object>();
                foreach (var s in Soorten())
                {
                    long n = 0;
                    foreach (var m in s.mappen.Where(Directory.Exists))
                        foreach (var f in Bestanden(m))
                        {
                            try
                            {
                                if (s.uren == 0
                                    || f.LastWriteTimeUtc <= DateTime.UtcNow.AddHours(-s.uren))
                                    n += f.Length;
                            }
                            catch { }
                        }
                    bool elders = s.mappen.Any(Koppeling);
                    uit.Add(new
                    {
                        s.id,
                        s.naam,
                        uitleg = elders ? s.uitleg + " · staat niet op C:" : s.uitleg,
                        maat = n,
                        s.aan
                    });
                }
                var pb = new PRULLEN { cb = Marshal.SizeOf(typeof(PRULLEN)) };
                SHQueryRecycleBin(null, ref pb);
                uit.Add(new
                {
                    id = "prullenbak",
                    naam = "Prullenbak",
                    uitleg = "Leegmaken kun je niet terugdraaien",
                    maat = pb.maat,
                    aan = false
                });
                kern.Stuur("opschonen", new { t = "opschonen", lijst = uit, gewist });
            }
            catch (Exception e)
            {
                Log.Schrijf("Opschonen: " + e.Message);
                kern.Meld("Opschonen lukte niet");
            }
            finally
            {
                opruimt = 0;
            }
        });
    }
}
