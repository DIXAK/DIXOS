using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Storage.Streams;

// Bluetooth: apparaten koppelen, verbinden en loskoppelen, hun accu, en waar het geluid naartoe gaat
class Bluetooth
{
    class Toestel
    {
        public string mac, naam, soort, aep, container, bezig, fout;
        public bool le, verbonden;
        public int vid, pid;
        public long foutTot, accuTijd, accuVraag, wachtTot;
        public int?[] accu;
        public bool[] laadt;
        public int sterkte = -127;

        public bool Geluid
        {
            get { return soort.StartsWith("airpods") || soort == "koptelefoon" || soort == "luidspreker"; }
        }

        public bool AirPods { get { return soort.StartsWith("airpods"); } }
    }

    class Vondst
    {
        public DeviceInformation d;
        public string mac, naam, soort;
        public long tijd;
        public bool le;
    }

    static readonly string[] EIG =
    {
        "System.Devices.Aep.DeviceAddress",
        "System.Devices.Aep.IsConnected",
        "System.Devices.Aep.ContainerId",
        "System.Devices.Aep.Bluetooth.Cod.Major",
        "System.Devices.Aep.Bluetooth.Cod.Minor",
        "System.Devices.Aep.Bluetooth.Le.Appearance",
        "System.Devices.Aep.SignalStrength"
    };

    const string ACCU = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    readonly Kern kern;
    readonly object slot = new object();
    readonly Dictionary<string, Toestel> toestellen = new Dictionary<string, Toestel>();
    readonly Dictionary<string, Vondst> vondsten = new Dictionary<string, Vondst>();
    readonly BlockingCollection<Action> werk = new BlockingCollection<Action>();
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    Radio radio;
    long radioTijd = -99999;
    string radioStand = "zoeken", vorig, klacht, gelukt;
    List<Geluid.Uitgang> uitgangen = new List<Geluid.Uitgang>();
    int kijkers, bezig;
    bool eerste = true;
    readonly List<DeviceWatcher> zoekers = new List<DeviceWatcher>();
    long zoekTot;
    BluetoothLEAdvertisementWatcher accuOor;
    long accuAan = -99999;
    static long Nu { get { return (long)N.GetTickCount64(); } }

    public Bluetooth(Kern k) { kern = k; }

    public void Start()
    {
        new Thread(Lus) { IsBackground = true, Name = "Bluetooth" }.Start();
        new Thread(() =>
        {
            foreach (var a in werk.GetConsumingEnumerable())
            {
                Interlocked.Increment(ref bezig);
                wek.Set();
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    Log.Schrijf("Bluetooth: " + e.Message);
                }
                Interlocked.Decrement(ref bezig);
                wek.Set();
            }
        }) { IsBackground = true, Name = "Bluetooth-werk" }.Start();
    }

    public void Wek() { wek.Set(); }

    // Vragen vanaf het scherm
    public void Vraag(string wat, string id, bool aan)
    {
        if (wat == "kijk")
        {
            kijkers = Math.Max(0, kijkers + (aan ? 1 : -1));
            if (kijkers == 0) werk.Add(StopZoeken);
        }
        else if (wat == "zoek")
            werk.Add(aan ? (Action)StartZoeken : StopZoeken);
        else if (wat == "radio")
            werk.Add(() => ZetRadio(aan));
        else if (wat == "uitgang")
            werk.Add(() =>
            {
                Geluid.Kies(id);
                LeesGeluid();
            });
        else if (wat == "koppel")
            werk.Add(() => Koppel(id));
        else if (wat == "verbind" || wat == "verbreek" || wat == "vergeet")
        {
            Toestel t;
            lock (slot) toestellen.TryGetValue(id, out t);
            if (t == null) return;
            if (t.bezig == "wacht")
            {
                t.bezig = null;
                if (wat == "verbind")
                {
                    Meld();
                    return;
                }
            }
            if (t.bezig != null) return;
            if (wat == "verbind" && !t.Geluid)
            {
                t.fout = null;
                t.wachtTot = Nu + 30000;
                t.bezig = "wacht";
                Meld();
                wek.Set();
                return;
            }
            t.bezig = wat;
            t.fout = null;
            Meld();
            werk.Add(() =>
            {
                try
                {
                    if (wat == "verbind") Verbind(t); else if (wat == "verbreek") Verbreek(t); else Vergeet(t);
                }
                finally
                {
                    t.bezig = null;
                    Meld();
                }
            });
        }
        wek.Set();
    }

    // ---- Volgen ----
    void Lus()
    {
        Thread.Sleep(1200);
        while (true)
        {
            try
            {
                LeesRadio();
                if (radioStand == "aan") LeesGekoppeld();
                LeesGeluid();
                AccuLuisteren();
                if (zoekTot != 0 && Nu > zoekTot) StopZoeken();
                Meld();
                klacht = null;
            }
            catch (Exception e)
            {
                if (klacht != e.Message)
                {
                    klacht = e.Message;
                    Log.Schrijf("Bluetooth volgen: " + e.Message);
                }
            }
            bool wacht;
            lock (slot) wacht = toestellen.Values.Any(t => t.bezig == "wacht");
            wek.WaitOne(bezig > 0 || kijkers > 0 || wacht ? 1000 : kern.IetsZichtbaar ? 3000 : 15000);
        }
    }

    static T Wacht<T>(IAsyncOperation<T> o, int ms = 9000)
    {
        long t = Nu;
        while (o.Status == AsyncStatus.Started)
        {
            if (Nu - t > ms)
            {
                try { o.Cancel(); } catch { }
                throw new TimeoutException("Windows gaf geen antwoord");
            }
            Thread.Sleep(6);
        }
        if (o.Status == AsyncStatus.Error) throw o.ErrorCode;
        return o.GetResults();
    }

    void LeesRadio()
    {
        if (radio == null || Nu - radioTijd > 60000)
        {
            radioTijd = Nu;
            radio = Wacht(Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
        }
        radioStand = radio == null ? "geen" : radio.State == RadioState.On ? "aan" : "uit";
        if (radioStand != "aan")
            lock (slot)
                foreach (var t in toestellen.Values) t.verbonden = false;
    }

    void ZetRadio(bool aan)
    {
        if (radio == null) return;
        if (Wacht(Radio.RequestAccessAsync()) != RadioAccessStatus.Allowed)
        {
            kern.Meld("Windows staat dit niet toe");
            return;
        }
        Log.Schrijf("Bluetooth " + (aan ? "aan" : "uit"));
        Wacht(radio.SetStateAsync(aan ? RadioState.On : RadioState.Off));
        LeesRadio();
    }

    static string E(DeviceInformation d, string k)
    {
        object v;
        return d.Properties.TryGetValue(k, out v) && v != null ? v.ToString() : "";
    }

    static int I(DeviceInformation d, string k)
    {
        int v;
        return int.TryParse(E(d, k), out v) ? v : 0;
    }

    static string Mac(DeviceInformation d)
    {
        string m = E(d, EIG[0]).Replace(":", "").ToUpperInvariant();
        if (m.Length == 12) return m;
        var x = Regex.Match(d.Id, "-([0-9a-fA-F:]{17})$");
        return x.Success ? x.Groups[1].Value.Replace(":", "").ToUpperInvariant() : "";
    }

    void LeesGekoppeld()
    {
        var gezien = new HashSet<string>();
        foreach (bool le in new[] { false, true })
            foreach (var d in Wacht(DeviceInformation.FindAllAsync(
                le
                    ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)
                    : BluetoothDevice.GetDeviceSelectorFromPairingState(true),
                EIG,
                DeviceInformationKind.AssociationEndpoint)))
            {
                string m = Mac(d);
                if (m == "" || !gezien.Add(m)) continue;
                Toestel t;
                bool nieuw = false, ver = E(d, EIG[1]) == "True";
                lock (slot)
                {
                    if (!toestellen.TryGetValue(m, out t))
                    {
                        toestellen[m] = t = new Toestel { mac = m, le = le };
                        nieuw = true;
                        Register(t);
                    }
                    t.naam = string.IsNullOrEmpty(d.Name) ? "Bluetooth-apparaat" : d.Name;
                    t.aep = d.Id;
                    t.container = E(d, EIG[2]).Trim('{', '}').ToLowerInvariant();
                    t.soort = Soort(t.naam, t.vid, t.pid, I(d, EIG[3]), I(d, EIG[4]), I(d, EIG[5]));
                }
                if (t.bezig == "wacht")
                {
                    if (ver)
                        t.bezig = null;
                    else if (Nu > t.wachtTot)
                    {
                        t.bezig = null;
                        Fout(
                            t,
                            t.soort == "dualsense"
                                ? "Geen contact. Ging je PS5 aan? Koppel hem dan opnieuw aan deze pc."
                                : "Geen contact. Staat het apparaat aan?");
                    }
                }
                if (ver != t.verbonden)
                {
                    t.verbonden = ver;
                    if (!eerste || !nieuw)
                    {
                        Log.Schrijf("Bluetooth: " + t.naam + (ver ? " verbonden" : " losgekoppeld"));
                        if (t.bezig == null) kern.Meld(t.naam + (ver ? " verbonden" : " losgekoppeld"));
                    }
                    if (ver)
                    {
                        t.fout = null;
                        if (t.AirPods) accuAan = -99999;
                    }
                    else if (!t.AirPods) t.accu = null;
                }
                if (ver && !t.AirPods && Nu - t.accuVraag > 60000)
                {
                    t.accuVraag = Nu;
                    AccuVanWindows(t);
                }
                else if (ver && t.AirPods && t.accu == null && Nu - t.accuVraag > 30000)
                {
                    t.accuVraag = Nu;
                    AccuVanWindows(t);
                }
            }
        lock (slot)
            foreach (var m in toestellen.Keys.Where(k => !gezien.Contains(k)).ToArray()) toestellen.Remove(m);
        eerste = false;
    }

    static void Register(Toestel t)
    {
        try
        {
            using (var k =
                Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices\"
                    + t.mac.ToLowerInvariant()))
                if (k != null)
                {
                    t.vid = Convert.ToInt32(k.GetValue("VID", 0));
                    t.pid = Convert.ToInt32(k.GetValue("PID", 0));
                }
        }
        catch { }
    }

    static string Soort(string naam, int vid, int pid, int groot, int klein, int le)
    {
        string n = (naam ?? "").ToLowerInvariant();
        if (vid == 0x4C || vid == 0x5AC)
        {
            if (pid == 0x200A || pid == 0x201F) return "airpodsmax";
            if (pid == 0x200E || pid == 0x2014 || pid == 0x2024 || pid == 0x2027) return "airpodspro";
            if (pid == 0x2002 || pid == 0x200F || pid == 0x2013 || pid == 0x2019 || pid == 0x201B) return "airpods";
        }
        if (n.Contains("airpods max")) return "airpodsmax";
        if (n.Contains("airpods pro")) return "airpodspro";
        if (n.Contains("airpods")) return "airpods";
        if (vid == 0x54C && (pid == 0x0CE6 || pid == 0x0DF2) || n.Contains("dualsense")) return "dualsense";
        if (n.Contains("xbox")
            || n.Contains("controller")
            || n.Contains("gamepad")
            || n.Contains("joy-con")
            || le == 963
            || le == 964
            || groot == 5 && (klein & 15) >= 1 && (klein & 15) <= 2)
            return "controller";
        if (groot == 4)
            return klein == 5 || klein == 7 || klein == 10
                ? "luidspreker"
                : klein == 1 || klein == 2 || klein == 6
                ? "koptelefoon"
                : "anders";
        if (groot == 2) return "telefoon";
        if (groot == 1) return "computer";
        if (le == 961 || groot == 5 && (klein & 0x10) != 0) return "toetsenbord";
        if (le == 962 || groot == 5 && (klein & 0x30) == 0x20) return "muis";
        return "anders";
    }

    void AccuVanWindows(Toestel t)
    {
        if (string.IsNullOrEmpty(t.container)) return;
        try
        {
            foreach (var d in Wacht(
                DeviceInformation.FindAllAsync(
                    "System.Devices.ContainerId:=\"{" + t.container + "}\"",
                    new[] { ACCU },
                    DeviceInformationKind.Device),
                4000))
            {
                int v;
                if (int.TryParse(E(d, ACCU), out v) && v > 0 && v <= 100)
                {
                    t.accu = new int?[] { null, null, null, v };
                    t.laadt = new bool[4];
                    t.accuTijd = Nu;
                    return;
                }
            }
        }
        catch { }
    }

    // AirPods zenden zelf hun accustand uit, net als naar een iPhone. Alleen luisteren als het zin heeft.
    void AccuLuisteren()
    {
        bool er, ver;
        lock (slot)
        {
            er = toestellen.Values.Any(t => t.AirPods);
            ver = toestellen.Values.Any(t => t.AirPods && t.verbonden);
        }
        long s = Nu - accuAan;
        bool wil = radioStand == "aan" && er && (kijkers > 0 || ver && kern.IetsZichtbaar && (s < 9000 || s > 60000));
        if (wil && accuOor == null)
        {
            accuAan = Nu;
            accuOor = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Passive };
            accuOor.AdvertisementFilter.Advertisement.ManufacturerData.Add(new BluetoothLEManufacturerData { CompanyId = 0x4C });
            accuOor.Received += Uitzending;
            accuOor.Start();
        }
        else if (!wil && accuOor != null)
        {
            var o = accuOor;
            accuOor = null;
            o.Received -= Uitzending;
            try { o.Stop(); } catch { }
        }
        lock (slot)
            foreach (var t in toestellen.Values)
                if (t.AirPods && t.accu != null && Nu - t.accuTijd > (t.verbonden ? 600000 : 45000)) t.accu = null;
    }

    void Uitzending(BluetoothLEAdvertisementWatcher w, BluetoothLEAdvertisementReceivedEventArgs e)
    {
        try
        {
            foreach (var m in e.Advertisement.ManufacturerData)
            {
                if (m.CompanyId != 0x4C || m.Data.Length < 11) continue;
                var b = new byte[m.Data.Length];
                DataReader.FromBuffer(m.Data).ReadBytes(b);
                AirPodsAccu(b, e.RawSignalStrengthInDBm);
            }
        }
        catch { }
    }

    internal void AirPodsAccu(byte[] b, int dbm)
    {
        if (b[0] != 7 || b[1] != 25 || dbm < -82) return;
        int pid = b[3] | b[4] << 8;
        Toestel t;
        lock (slot)
            t = toestellen.Values
                .Where(q => q.AirPods && (q.pid == pid || q.pid == 0 && q.soort == Soort("", 0x4C, pid, 0, 0, 0)))
                .OrderByDescending(q => q.verbonden)
                .FirstOrDefault();
        if (t == null) return;
        // zwakker signaal: waarschijnlijk van iemand anders
        if (t.accu != null && Nu - t.accuTijd < 12000 && dbm < t.sterkte - 14) return;
        bool om = (b[5] >> 4 & 2) == 0;
        int hoog = b[6] >> 4, laag = b[6] & 15, l = b[7] >> 4;
        Func<int, int?> p = v => v <= 10 ? v * 10 : (int?)null;
        int?[] a;
        bool[] c;
        if (t.soort == "airpodsmax")
        {
            a = new int?[] { null, null, null, p(laag) };
            c = new[] { false, false, false, (l & 1) != 0 };
        }
        else
        {
            a = new int?[] { p(om ? hoog : laag), p(om ? laag : hoog), p(b[7] & 15), null };
            c = new[] { (l & (om ? 2 : 1)) != 0, (l & (om ? 1 : 2)) != 0, (l & 4) != 0, false };
        }
        if (a.All(v => v == null)) return;
        if (t.accu != null && t.soort != "airpodsmax" && a[2] == null && Nu - t.accuTijd < 600000)
        {
            a[2] = t.accu[2];
            c[2] = t.laadt[2];
        }
        t.accu = a;
        t.laadt = c;
        t.accuTijd = Nu;
        t.sterkte = dbm;
    }

#if PROEF
    // Test zonder iets te veranderen: mag de schakelaar, werkt de geluidskeuze (dezelfde uitgang nog eens kiezen) en
    // klopt het uitlezen van de AirPods-accu
    public void Proef()
    {
        werk.Add(() =>
        {
            Log.Schrijf("PROEF schakelaar mag: " + Wacht(Radio.RequestAccessAsync()));
            var nu = Geluid.Lijst().FirstOrDefault(u => u.aan);
            Log.Schrijf("PROEF zelfde uitgang opnieuw kiezen: "
                + (nu == null ? "geen" : nu.naam + " " + Geluid.Kies(nu.id)));
            Action<string, int, string, byte[]> toets = (soort, pid, wacht, b) =>
            {
                var t = new Toestel
                {
                    mac = "0000000000FF",
                    naam = "Proef",
                    soort = soort,
                    pid = pid,
                    verbonden = true
                };
                lock (slot) toestellen[t.mac] = t;
                AirPodsAccu(b, -50);
                var a = t.accu ?? new int?[4];
                var c = t.laadt ?? new bool[4];
                lock (slot) toestellen.Remove(t.mac);
                Log.Schrijf("PROEF accu "
                    + soort
                    + ": L"
                    + a[0]
                    + (c[0] ? "+" : "")
                    + " R"
                    + a[1]
                    + (c[1] ? "+" : "")
                    + " D"
                    + a[2]
                    + (c[2] ? "+" : "")
                    + " een"
                    + a[3]
                    + (c[3] ? "+" : "")
                    + "  verwacht "
                    + wacht);
            };
            toets(
                "airpodspro",
                0x2014,
                "L80 R70+ D40",
                new byte[] { 7, 25, 1, 0x14, 0x20, 0x2B, 0x78, 0x24, 0, 0, 0, 0 });
            toets(
                "airpodspro",
                0x2024,
                "L80 R70 D40+ (omgekeerd)",
                new byte[] { 7, 25, 1, 0x24, 0x20, 0x0B, 0x87, 0x44, 0, 0, 0, 0 });
            toets(
                "airpodspro",
                0x2014,
                "L R90 D (een oortje)",
                new byte[] { 7, 25, 1, 0x14, 0x20, 0x2B, 0x9F, 0x0F, 0, 0, 0, 0 });
            toets("airpodsmax", 0x200A, "een60+", new byte[] { 7, 25, 1, 0x0A, 0x20, 0x2B, 0xF6, 0x1F, 0, 0, 0, 0 });
            toets(
                "airpodsmax",
                0x200A,
                "niets (ander model)",
                new byte[] { 7, 25, 1, 0x02, 0x20, 0x2B, 0x88, 0x05, 0, 0, 0, 0 });
        });
    }
#endif
    // ---- Geluid ----
    void LeesGeluid() { uitgangen = Geluid.Lijst(); }

    // ---- Verbinden ----
    bool Tot(Func<bool> f, int ms)
    {
        long t = Nu;
        while (Nu - t < ms)
        {
            if (f()) return true;
            Thread.Sleep(250);
        }
        return f();
    }

    bool Verbonden(Toestel t)
    {
        try
        {
            return E(
                Wacht(DeviceInformation.CreateFromIdAsync(t.aep, EIG, DeviceInformationKind.AssociationEndpoint), 3000),
                EIG[1]) == "True";
        }
        catch
        {
            return t.verbonden;
        }
    }

    void Fout(Toestel t, string tekst)
    {
        t.fout = tekst;
        t.foutTot = Nu + (t.Geluid ? 12000 : 40000);
        Log.Schrijf("Bluetooth: " + t.naam + ": " + tekst);
    }

    void Verbind(Toestel t)
    {
        Log.Schrijf("Bluetooth: verbinden met " + t.naam);
        for (int ronde = 0; ronde < 2; ronde++)
        {
            int lijnen;
            bool ok = Geluid.Lijn(t.container, t.mac, 0, out lijnen);
            if (!ok || ronde > 0)
            {
                Aanraken(t);
                if (lijnen == 0) Diensten(t); else Geluid.Lijn(t.container, t.mac, 0, out lijnen);
            }
            if (Tot(() => Geluid.Actief(t.container, t.mac) != null, ronde == 0 ? 8000 : 10000)) break;
        }
        string uit = Geluid.Actief(t.container, t.mac);
        if (uit != null)
        {
            t.verbonden = true;
            Thread.Sleep(350);
            Geluid.Kies(uit);
            LeesGeluid();
            kern.Meld(t.naam + " verbonden");
            Log.Schrijf("Bluetooth: " + t.naam + " verbonden, geluid staat erop");
            accuAan = -99999;
        }
        else if (Verbonden(t))
        {
            t.verbonden = true;
            Fout(t, "Verbonden, maar nog zonder geluid");
        }
        else
            Fout(
                t,
                t.soort == "airpodsmax"
                    ? "Geen contact. Zet ze op en probeer het nog eens."
                    : t.AirPods
                    ? "Geen contact. Doe ze in en probeer het nog eens."
                    : "Geen contact. Staat het apparaat aan?");
    }

    // Even aankloppen: dwingt een radiocontact af, zodat het apparaat wakker wordt
    void Aanraken(Toestel t)
    {
        try
        {
            using (var d = Wacht(BluetoothDevice.FromIdAsync(t.aep), 5000))
                if (d != null) Wacht(d.GetRfcommServicesAsync(BluetoothCacheMode.Uncached), 9000);
        }
        catch (Exception e)
        {
            Log.Schrijf("Bluetooth aankloppen: " + e.Message);
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct TIJD
    {
        public ushort a, b, c, d, e, f, g, h;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TOESTEL
    {
        public int cb;
        public ulong adres;
        public uint klasse;
        public int verbonden, onthouden, gekoppeld;
        public TIJD gezien, gebruikt;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string naam;
    }

    [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)]
    static extern int BluetoothGetDeviceInfo(IntPtr radio, ref TOESTEL t);

    [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)]
    static extern int BluetoothSetServiceState(
        IntPtr radio,
        ref TOESTEL t,
        [MarshalAs(UnmanagedType.LPStruct)] Guid dienst,
        uint vlag);

    [StructLayout(LayoutKind.Sequential)] struct ZOEK
    {
        public int cb;
    }

    [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref ZOEK z, out IntPtr radio);
    [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr h);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(
        IntPtr h,
        uint code,
        ref ulong inn,
        int n,
        IntPtr uit,
        int un,
        out int terug,
        IntPtr o);

    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static readonly Guid A2DP = new Guid("0000110b-0000-1000-8000-00805f9b34fb"),
        HANDSFREE = new Guid("0000111e-0000-1000-8000-00805f9b34fb");

    // Geluidsdienst (opnieuw) aanzetten; nodig als Windows het apparaat kent maar er nog geen geluidsuitgang van heeft
    // gemaakt
    void Diensten(Toestel t)
    {
        var i = new TOESTEL { adres = Convert.ToUInt64(t.mac, 16) };
        i.cb = Marshal.SizeOf(i);
        int r = BluetoothGetDeviceInfo(IntPtr.Zero, ref i);
        if (r != 0)
        {
            Log.Schrijf("Bluetooth-gegevens: fout " + r);
            return;
        }
        int a = BluetoothSetServiceState(IntPtr.Zero, ref i, A2DP, 1),
            b = BluetoothSetServiceState(IntPtr.Zero, ref i, HANDSFREE, 1);
        Log.Schrijf("Bluetooth-diensten aanzetten: " + a + " " + b);
    }

    bool Afbreken(string mac)
    {
        var z = new ZOEK { cb = 4 };
        IntPtr r;
        var f = BluetoothFindFirstRadio(ref z, out r);
        if (f == IntPtr.Zero) return false;
        try
        {
            ulong a = Convert.ToUInt64(mac, 16);
            int n;
            return DeviceIoControl(r, 0x41000C, ref a, 8, IntPtr.Zero, 0, out n, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(r);
            BluetoothFindRadioClose(f);
        }
    }

    void Verbreek(Toestel t)
    {
        Log.Schrijf("Bluetooth: verbreken van " + t.naam);
        if (t.Geluid)
        {
            int n;
            if (Geluid.Lijn(t.container, t.mac, 1, out n)) Tot(() => !Verbonden(t), 3500);
        }
        if (Verbonden(t))
        {
            Afbreken(t.mac);
            Tot(() => !Verbonden(t), 5000);
        }
        bool nog = Verbonden(t);
        t.verbonden = nog;
        if (nog)
            Fout(t, "Loskoppelen lukt nu niet");
        else kern.Meld(t.naam + (t.soort == "dualsense" || t.soort == "controller" ? " uitgezet" : " losgekoppeld"));
    }

    void Vergeet(Toestel t)
    {
        Log.Schrijf("Bluetooth: vergeten " + t.naam);
        var r = Wacht(
            Wacht(DeviceInformation.CreateFromIdAsync(
                t.aep,
                EIG,
                DeviceInformationKind.AssociationEndpoint)).Pairing.UnpairAsync(),
            20000);
        if (r.Status == DeviceUnpairingResultStatus.Unpaired || r.Status == DeviceUnpairingResultStatus.AlreadyUnpaired)
            lock (slot) toestellen.Remove(t.mac);
        else Fout(t, "Vergeten lukt nu niet (" + r.Status + ")");
    }

    // ---- Nieuwe apparaten ----
    void StartZoeken()
    {
        if (radioStand != "aan") return;
        zoekTot = Nu + 120000;
        gelukt = null;
        if (zoekers.Count > 0) return;
        lock (slot) vondsten.Clear();
        foreach (bool le in new[] { false, true })
        {
            bool l = le;
            var z = DeviceInformation.CreateWatcher(
                le
                    ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(false)
                    : BluetoothDevice.GetDeviceSelectorFromPairingState(false),
                EIG,
                DeviceInformationKind.AssociationEndpoint);
            z.Added += (s, d) => Gevonden(d, l);
            z.Updated += (s, u) =>
            {
                Vondst v;
                lock (slot)
                    if (!vondsten.TryGetValue(u.Id, out v)) return;
                try { v.d.Update(u); } catch { }
                Gevonden(v.d, l);
            };
            z.Removed += (s, u) =>
            {
                lock (slot) vondsten.Remove(u.Id);
                wek.Set();
            };
            z.EnumerationCompleted += (s, o) => { };
            z.Start();
            lock (zoekers) zoekers.Add(z);
        }
    }

    void StopZoeken()
    {
        zoekTot = 0;
        DeviceWatcher[] l;
        lock (zoekers)
        {
            l = zoekers.ToArray();
            zoekers.Clear();
        }
        foreach (var z in l)
            try { z.Stop(); } catch { }
        lock (slot) vondsten.Clear();
    }

    void Gevonden(DeviceInformation d, bool le)
    {
        lock (slot)
        {
            Vondst v;
            if (!vondsten.TryGetValue(d.Id, out v)) vondsten[d.Id] = v = new Vondst { le = le, tijd = Nu };
            v.d = d;
            v.mac = Mac(d);
            v.naam = d.Name;
            v.soort = Soort(d.Name, 0, 0, I(d, EIG[3]), I(d, EIG[4]), I(d, EIG[5]));
        }
        wek.Set();
    }

    string koppelt, koppelFout;

    void Koppel(string mac)
    {
        Vondst v;
        lock (slot) v = vondsten.Values.Where(q => q.mac == mac).OrderBy(q => q.le).FirstOrDefault();
        if (v == null) return;
        koppelt = mac;
        koppelFout = null;
        gelukt = null;
        Meld();
        Log.Schrijf("Bluetooth: koppelen met " + v.naam);
        try
        {
            bool code = false;
            var p = v.d.Pairing.Custom;
            TypedEventHandler<DeviceInformationCustomPairing, DevicePairingRequestedEventArgs> ja = (s, e) =>
            {
                if (e.PairingKind == DevicePairingKinds.ConfirmOnly)
                    e.Accept();
                else if (e.PairingKind == DevicePairingKinds.ProvidePin) e.Accept("0000"); else code = true;
            };
            p.PairingRequested += ja;
            DevicePairingResult r;
            try
            {
                r = Wacht(
                    p.PairAsync(
                        DevicePairingKinds.ConfirmOnly | DevicePairingKinds.ProvidePin,
                        DevicePairingProtectionLevel.None),
                    45000);
            }
            finally
            {
                p.PairingRequested -= ja;
            }
            Log.Schrijf("Bluetooth: koppelen " + v.naam + " gaf " + r.Status);
            if (r.Status != DevicePairingResultStatus.Paired && r.Status != DevicePairingResultStatus.AlreadyPaired)
            {
                koppelFout = code || r.Status == DevicePairingResultStatus.RequiredHandlerNotRegistered
                    ? "Dit apparaat vraagt om een code. Koppel het via de instellingen van Windows."
                    : r.Status == DevicePairingResultStatus.ConnectionRejected
                        || r.Status == DevicePairingResultStatus.NotReadyToPair
                    ? "Het apparaat staat niet meer in koppelstand. Probeer de stappen opnieuw."
                    : "Koppelen is niet gelukt. Probeer de stappen opnieuw.";
                return;
            }
            Thread.Sleep(800);
            LeesGekoppeld();
            Toestel t;
            lock (slot) toestellen.TryGetValue(mac, out t);
            gelukt = mac;
            if (t != null && t.Geluid)
            {
                t.bezig = "verbind";
                Meld();
                try
                {
                    if (Tot(() => Geluid.Actief(t.container, t.mac) != null, 9000))
                    {
                        string u = Geluid.Actief(t.container, t.mac);
                        Geluid.Kies(u);
                        t.verbonden = true;
                        kern.Meld(t.naam + " gekoppeld en verbonden");
                    }
                    else Verbind(t);
                }
                finally
                {
                    t.bezig = null;
                }
            }
            else kern.Meld(v.naam + " gekoppeld");
        }
        catch (Exception e)
        {
            koppelFout = "Koppelen is niet gelukt. Probeer de stappen opnieuw.";
            Log.Schrijf("Bluetooth koppelen: " + e.Message);
        }
        finally
        {
            koppelt = null;
            Meld();
        }
    }

    // ---- Doorgeven aan de schermen ----
    void Meld()
    {
        object[] l, g;
        lock (slot)
        {
            l = toestellen.Values.OrderBy(t => t.naam, StringComparer.CurrentCultureIgnoreCase).Select(t =>
            {
                if (t.fout != null && Nu > t.foutTot) t.fout = null;
                var a = t.accu;
                var c = t.laadt;
                bool ds = t.soort == "dualsense";
                int? ps = ds ? kern.Ctl.AccuPs : null;
                return (object)new
                {
                    id = t.mac,
                    t.naam,
                    t.soort,
                    t.verbonden,
                    t.bezig,
                    t.fout,
                    kabel = ds && kern.Ctl.PsKabel,
                    accu = ps != null
                        ? new
                        {
                            l = (int?)null,
                            r = (int?)null,
                            d = (int?)null,
                            een = ps,
                            laadt = kern.Ctl.PsLaadt,
                            dLaadt = false
                        }
                        : a == null
                        ? null
                        : new { l = a[0], r = a[1], d = a[2], een = a[3], laadt = c[0] || c[1] || c[3], dLaadt = c[2] }
                };
            }).ToArray();
            g = vondsten.Values
                .Where(v => !string.IsNullOrEmpty(v.naam) && v.d.Pairing.CanPair)
                .GroupBy(v => v.naam + v.soort)
                .Select(q => q.OrderBy(v => v.le).First())
                .OrderBy(v => v.tijd)
                .Select(v => (object)new { id = v.mac, v.naam, v.soort })
                .ToArray();
        }
        bool kabel = kern.Ctl.PsKabel;
        string j =
            Kern.Js.Serialize(new
            {
                t = "bluetooth",
                radio = radioStand,
                zoekt = zoekTot != 0,
                toestellen = l,
                gevonden = g,
                uit = uitgangen.Select(u => new { u.id, u.naam, u.bij, u.aan }).ToArray(),
                koppelt,
                koppelFout,
                gelukt,
                kabel
            });
        if (j == vorig) return;
        vorig = j;
        kern.StuurTekst("bluetooth", j);
    }
}

// Geluidsuitgangen van Windows: opsommen, kiezen, en bij Bluetooth de verbinding aanvragen of verbreken
static class Geluid
{
    public class Uitgang
    {
        public string id, naam, bij;
        public bool aan, zichtbaar = true;
    }

    public static volatile string Vast;
    public static Action VastGewijzigd;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class LezerC
    {
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILezer
    {
        [PreserveSig] int EnumAudioEndpoints(int stroom, int stand, out ILijst l);
        [PreserveSig] int GetDefaultAudioEndpoint(int stroom, int rol, out IPunt p);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IPunt p);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILijst
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int Item(uint i, out IPunt p);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPunt
    {
        [PreserveSig]
        int Activate(
            [MarshalAs(UnmanagedType.LPStruct)] Guid iid,
            int ctx,
            IntPtr p,
            [MarshalAs(UnmanagedType.IUnknown)] out object o);

        [PreserveSig] int OpenPropertyStore(int modus, out IGegevens g);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int s);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGegevens
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out SLEUTEL k);
        [PreserveSig] int GetValue(ref SLEUTEL k, out WAARDE v);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOpbouw
    {
        [PreserveSig] int GetConnectorCount(out uint n);
        [PreserveSig] int GetConnector(uint i, out IStekker s);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStekker
    {
        [PreserveSig] int GetSoort(out int s);
        [PreserveSig] int GetDataFlow(out int s);
        [PreserveSig] int ConnectTo(IntPtr s);
        [PreserveSig] int Disconnect();
        [PreserveSig] int IsConnected(out bool b);
        [PreserveSig] int GetConnectedTo(out IStekker s);
        [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKs
    {
        [PreserveSig] int KsProperty(ref KSVRAAG p, int n, IntPtr d, int dn, out int terug);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class BeleidC
    {
    }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBeleid
    {
        void a1();
        void a2();
        void a3();
        void a4();
        void a5();
        void a6();
        void a7();
        void a8();
        void a9();
        void a10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int rol);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int zichtbaar);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct SLEUTEL
    {
        public Guid g;
        public int n;

        public SLEUTEL(string s, int i)
        {
            g = new Guid(s);
            n = i;
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)] struct WAARDE
    {
        [FieldOffset(0)] public ushort soort;
        [FieldOffset(8)] public IntPtr p;
        [FieldOffset(8)] public int i;
    }

    [StructLayout(LayoutKind.Sequential)] struct KSVRAAG
    {
        public Guid groep;
        public uint id, vlag;
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStroom
    {
        [PreserveSig] int Initialize(int soort, int vlag, long duur, long ritme, IntPtr vorm, IntPtr s);
        void b1();
        void b2();
        void b3();
        void b4();
        [PreserveSig] int GetMixFormat(out IntPtr vorm);
        void b5();
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
    }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref WAARDE v);

    // Sommige geluidskaarten vallen in slaap als er even niets klinkt, en doen er daarna seconden over om wakker te
    // worden. Zolang dit loopt blijven ze wakker; je hoort er niets van
    public static void Wakker(Func<bool> zolang)
    {
        object o = null;
        IntPtr f = IntPtr.Zero;
        try
        {
            IPunt p;
            if (((ILezer)new LezerC()).GetDefaultAudioEndpoint(0, 1, out p) != 0
                || p.Activate(typeof(IStroom).GUID, 23, IntPtr.Zero, out o) != 0)
                return;
            var s = (IStroom)o;
            if (s.GetMixFormat(out f) == 0 && s.Initialize(0, 0, 2000000, 0, f, IntPtr.Zero) == 0 && s.Start() == 0)
            {
                while (zolang()) Thread.Sleep(200);
                s.Stop();
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Geluid wakker houden: " + e.Message);
        }
        finally
        {
            if (f != IntPtr.Zero) Marshal.FreeCoTaskMem(f);
            if (o != null) Marshal.ReleaseComObject(o);
        }
    }

    static readonly SLEUTEL NAAM = new SLEUTEL("a45c254e-df1c-4efd-8020-67d146a850e0", 2),
        BIJ = new SLEUTEL("026e516e-b814-414b-83cd-856d6fef4822", 2),
        BAK = new SLEUTEL("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);

    static readonly Guid BTGELUID = new Guid("7fa06c40-b8f6-4c7e-8556-e8c33a12e54d");

    static string Lees(IGegevens g, SLEUTEL k)
    {
        WAARDE v;
        if (g.GetValue(ref k, out v) != 0) return "";
        try
        {
            return v.soort == 31 && v.p != IntPtr.Zero
                ? Marshal.PtrToStringUni(v.p)
                : v.soort == 72 && v.p != IntPtr.Zero
                ? ((Guid)Marshal.PtrToStructure(v.p, typeof(Guid))).ToString()
                : "";
        }
        finally
        {
            PropVariantClear(ref v);
        }
    }

    static void Los(object o)
    {
        if (o != null) Marshal.ReleaseComObject(o);
    }

    static void Elk(int stroom, int stand, Action<ILezer, IPunt, string, IGegevens> f)
    {
        var e = (ILezer)new LezerC();
        ILijst l = null;
        try
        {
            if (e.EnumAudioEndpoints(stroom, stand, out l) != 0) return;
            uint n;
            l.GetCount(out n);
            for (uint i = 0; i < n; i++)
            {
                IPunt p;
                if (l.Item(i, out p) != 0) continue;
                IGegevens g = null;
                try
                {
                    string id;
                    p.GetId(out id);
                    if (p.OpenPropertyStore(0, out g) == 0) f(e, p, id, g);
                }
                finally
                {
                    Los(g);
                    Los(p);
                }
            }
        }
        finally
        {
            Los(l);
            Los(e);
        }
    }

    public static List<Uitgang> Lijst()
    {
        string nu = null;
        var uit = new List<Uitgang>();
        Elk(0, 1, (e, p, id, g) =>
        {
            if (nu == null)
            {
                IPunt s;
                nu = "";
                if (e.GetDefaultAudioEndpoint(0, 1, out s) == 0)
                {
                    s.GetId(out nu);
                    Los(s);
                }
            }
            uit.Add(new Uitgang { id = id, naam = Lees(g, NAAM), bij = Lees(g, BIJ), aan = id == nu });
        });
        return uit;
    }

    // Alle apparaten, ook de verborgen; stroom 0 = geluid eruit, 1 = microfoons
    public static List<Uitgang> Alles(int stroom)
    {
        string nu = null;
        var uit = new List<Uitgang>();
        Elk(stroom, 3, (e, p, id, g) =>
        {
            if (nu == null)
            {
                IPunt s;
                nu = "";
                if (e.GetDefaultAudioEndpoint(stroom, 1, out s) == 0)
                {
                    s.GetId(out nu);
                    Los(s);
                }
            }
            int stand;
            p.GetState(out stand);
            uit.Add(new Uitgang
            {
                id = id,
                naam = Lees(g, NAAM),
                bij = Lees(g, BIJ),
                aan = id == nu,
                zichtbaar = stand == 1
            });
        });
        return uit;
    }

    public static bool Zichtbaar(string id, bool aan)
    {
        var b = (IBeleid)new BeleidC();
        try
        {
            int r = b.SetEndpointVisibility(id, aan ? 1 : 0);
            if (r != 0) Log.Schrijf("Geluidsapparaat verbergen: fout " + r.ToString("X"));
            return r == 0;
        }
        finally
        {
            Los(b);
        }
    }

    // Een keuze van jou (ook bij het verbinden van een koptelefoon) wordt meteen het vaste apparaat
    public static bool Kies(string id)
    {
        bool ok = Zet(id);
        if (ok && Vast != null)
        {
            Vast = id;
            if (VastGewijzigd != null) VastGewijzigd();
        }
        return ok;
    }

    public static bool Zet(string id)
    {
        var b = (IBeleid)new BeleidC();
        try
        {
            int r = b.SetDefaultEndpoint(id, 0) | b.SetDefaultEndpoint(id, 1);
            if (r != 0) Log.Schrijf("Geluid kiezen: fout " + r.ToString("X"));
            return r == 0;
        }
        finally
        {
            Los(b);
        }
    }

    // Naar welk apparaat loopt deze geluidsuitgang?
    static string Achter(IPunt p)
    {
        object o;
        if (p.Activate(typeof(IOpbouw).GUID, 23, IntPtr.Zero, out o) != 0) return "";
        IStekker s = null;
        try
        {
            string id;
            return ((IOpbouw)o).GetConnector(0, out s) == 0 && s.GetDeviceIdConnectedTo(out id) == 0 && id != null
                ? id
                : "";
        }
        finally
        {
            Los(s);
            Los(o);
        }
    }

    static bool Van(IPunt p, IGegevens g, string bak, string mac, out string achter)
    {
        achter = Achter(p);
        string b = Lees(g, BAK).ToLowerInvariant();
        return !string.IsNullOrEmpty(bak) && b == bak || achter.IndexOf(mac, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // De actieve stereo-uitgang van een Bluetooth-apparaat (niet de telefoonkwaliteit), of null
    public static string Actief(string bak, string mac)
    {
        string beste = null, reserve = null;
        Elk(0, 1, (e, p, id, g) =>
        {
            string a;
            if (!Van(p, g, bak, mac, out a)) return;
            if (a.IndexOf("0000110b", StringComparison.OrdinalIgnoreCase) >= 0) beste = id; else reserve = id;
        });
        return beste ?? (reserve != null && Heeft(bak, mac) ? null : reserve);
    }

    static bool Heeft(string bak, string mac)
    {
        bool er = false;
        Elk(0, 9, (e, p, id, g) =>
        {
            string a;
            if (Van(p, g, bak, mac, out a) && a.IndexOf("0000110b", StringComparison.OrdinalIgnoreCase) >= 0) er = true;
        });
        return er;
    }

    // 0 = verbinden, 1 = verbreken: dezelfde vraag die Windows zelf aan het geluidsstuurprogramma stelt
    public static bool Lijn(string bak, string mac, uint wat, out int lijnen)
    {
        int n = 0;
        bool ok = false;
        Elk(2, 9, (e, p, id, g) =>
        {
            string a;
            if (!Van(p, g, bak, mac, out a) || a == "") return;
            n++;
            IPunt d;
            if (e.GetDevice(a, out d) != 0) return;
            object o = null;
            try
            {
                int r = d.Activate(typeof(IKs).GUID, 23, IntPtr.Zero, out o);
                if (r != 0)
                {
                    Log.Schrijf("Bluetooth-geluid: geen toegang " + r.ToString("X"));
                    return;
                }
                var v = new KSVRAAG { groep = BTGELUID, id = wat, vlag = 1 };
                int t;
                r = ((IKs)o).KsProperty(ref v, Marshal.SizeOf(v), IntPtr.Zero, 0, out t);
                Log.Schrijf("Bluetooth-geluid "
                    + (wat == 0 ? "verbinden" : "verbreken")
                    + " "
                    + Lees(g, NAAM)
                    + ": "
                    + r.ToString("X"));
                if (r == 0) ok = true;
            }
            finally
            {
                Los(o);
                Los(d);
            }
        });
        lijnen = n;
        return ok;
    }
}
