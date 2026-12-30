using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

// Processor, videokaart, geheugen, netwerk, schijven en de drukste programma's. Leest alleen.
class Systeem
{
    [StructLayout(LayoutKind.Sequential)] class GEHEUGEN
    {
        public uint n = 64, druk;
        public ulong totaal, vrij, a, b, c, d, e;
    }

    [StructLayout(LayoutKind.Sequential)] struct GEBRUIK
    {
        public uint gpu, geheugen;
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int soort, IntPtr b, int n, out int nodig);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long rust, out long kern, out long gebr);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] GEHEUGEN g);
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out GEBRUIK g);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int s, out uint t);

    // Andere videokaarten dan NVIDIA: de tellers van Windows zelf, dezelfde als in Taakbeheer
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string bron, IntPtr u, out IntPtr q);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr q, string pad, IntPtr u, out IntPtr c);

    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr c, uint soort, ref uint maat, out uint n, IntPtr b);

    IntPtr vraag, teller, tBuf;
    uint tMaat;
    bool tWeg;
    double tVorig;

    double Teller()
    {
        if (tWeg) return 0;
        if (vraag == IntPtr.Zero)
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out vraag) != 0
                || PdhAddEnglishCounter(vraag, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out teller) != 0)
            {
                tWeg = true;
                Log.Schrijf("Videokaart: Windows geeft geen drukte door");
                return 0;
            }
            PdhCollectQueryData(vraag);
            return 0;
        }
        if (PdhCollectQueryData(vraag) != 0) return tVorig;
        uint maat = 0, n;
        PdhGetFormattedCounterArray(teller, 0x200, ref maat, out n, IntPtr.Zero);
        if (maat == 0) return tVorig = 0;
        if (maat > tMaat)
        {
            tMaat = maat * 2;
            tBuf = tBuf == IntPtr.Zero
                ? Marshal.AllocHGlobal((int)tMaat)
                : Marshal.ReAllocHGlobal(tBuf, new IntPtr(tMaat));
        }
        maat = tMaat;
        if (PdhGetFormattedCounterArray(teller, 0x200, ref maat, out n, tBuf) != 0) return tVorig;
        var som = new Dictionary<string, double>();
        for (int i = 0; i < n; i++)
        {
            var p = tBuf + i * 24;
            if (Marshal.ReadInt32(p, 8) > 1 || Marshal.ReadInt32(p, 8) < 0) continue;
            string s = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p));
            int k = s.IndexOf("_luid", StringComparison.Ordinal);
            if (k < 0) continue;
            s = s.Substring(k);
            double o;
            som.TryGetValue(s, out o);
            som[s] = o + BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16));
        } // per onderdeel alle programma's bij elkaar; het drukste onderdeel telt
        return tVorig = som.Count == 0 ? 0 : Math.Min(100, Math.Round(som.Values.Max()));
    }

    // Alleen op een laptop: hoe vol de accu is
    static object Accu()
    {
        var p = System.Windows.Forms.SystemInformation.PowerStatus;
        if ((p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0
            || p.BatteryLifePercent > 1)
            return null;
        return new
        {
            p = (int)Math.Round(p.BatteryLifePercent * 100),
            laadt = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online
        };
    }

    readonly Kern kern;
    IntPtr kaart;
    long oR, oK, oG;
    double cpu;
    IntPtr buf;
    int bufN = 1 << 20;
    Dictionary<uint, long> oudCpu = new Dictionary<uint, long>();
    long oudCpuTijd;
    long inlog;
    List<object> top = new List<object>();
    NetworkInterface[] kaarten = new NetworkInterface[0];
    long kaartTijd = -999999, oIn, oUit, netTijd, schijfTijd = -999999;
    string schijfTekst;
    double sIn, sUit;
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    public Systeem(Kern k) { kern = k; }

    public void Start()
    {
        new Thread(Lus) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Systeem" }.Start();
    }

    public void Wek() { wek.Set(); }
    static long Nu { get { return (long)N.GetTickCount64(); } }

    void Lus()
    {
        try
        {
            if (nvmlInit_v2() == 0) nvmlDeviceGetHandleByIndex_v2(0, out kaart);
        }
        catch { }
#if PROEF
        if (Kern.Los && File.Exists(Path.Combine(Kern.Gegevens, "geen-nvidia.txt"))) kaart = IntPtr.Zero;
#endif
        buf = Marshal.AllocHGlobal(bufN);
        GetSystemTimes(out oR, out oK, out oG);
        int beurt = 0;
        string fout = null;
        wek.WaitOne(700);
        while (true)
        {
            try
            {
                if (kern.IetsZichtbaar)
                {
                    Meet(beurt++);
                    fout = null;
                }
            }
            catch (Exception e)
            {
                if (fout != e.Message)
                {
                    fout = e.Message;
                    Log.Schrijf("Systeem: " + e.Message);
                }
            }
            wek.WaitOne(2000);
        }
    }

    void Meet(int beurt)
    {
        long r, k, g;
        GetSystemTimes(out r, out k, out g);
        long tot = (k - oK) + (g - oG);
        if (tot > 0) cpu = 100.0 * (tot - (r - oR)) / tot;
        oR = r;
        oK = k;
        oG = g;
        var m = new GEHEUGEN();
        GlobalMemoryStatusEx(m);
        double gpu = 0;
        uint temp = 0;
        if (kaart != IntPtr.Zero)
        {
            GEBRUIK u;
            if (nvmlDeviceGetUtilizationRates(kaart, out u) == 0) gpu = u.gpu;
            nvmlDeviceGetTemperature(kaart, 0, out temp);
        }
        else gpu = Teller();
        if (beurt % 2 == 0)
            try
            {
                Drukste();
            }
            catch (Exception e)
            {
                Log.Schrijf("Drukste: " + e.Message);
            }
        Net();
        long aan = inlog > 0 ? (DateTime.UtcNow.ToFileTimeUtc() - inlog) / 10000000 : Nu / 1000;
        kern.Stuur(
            "systeem",
            new
            {
                t = "systeem",
                cpu = Math.Round(cpu, 1),
                gpu,
                gpuTemp = temp,
                ram = m.druk,
                @in = Math.Round(sIn),
                uit = Math.Round(sUit),
                aan,
                top,
                accu = Accu()
            });
        if (Nu - schijfTijd > 45000)
        {
            schijfTijd = Nu;
            Schijven();
        }
    }

    void Net()
    {
        long nu = Nu;
        if (nu - kaartTijd > 60000)
        {
            kaartTijd = nu;
            kaarten = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                    && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel
                    && n.GetIPProperties().GatewayAddresses.Count > 0)
                .ToArray();
            oIn = -1;
        }
        long i = 0, u = 0;
        foreach (var n in kaarten)
        {
            var s = n.GetIPStatistics();
            i += s.BytesReceived;
            u += s.BytesSent;
        }
        double dt = (nu - netTijd) / 1000.0;
        if (oIn >= 0 && dt > .2 && i >= oIn && u >= oUit)
        {
            sIn = (i - oIn) / dt;
            sUit = (u - oUit) / dt;
        }
        oIn = i;
        oUit = u;
        netTijd = nu;
    }

    void Schijven()
    {
        var l = DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => new { letter = d.Name.Substring(0, 2), vrij = d.AvailableFreeSpace, totaal = d.TotalSize })
            .ToArray();
        string t = string.Join("|", l.Select(x => x.letter + (x.vrij >> 26)));
        if (t == schijfTekst) return;
        schijfTekst = t;
        kern.Stuur("schijven", new { t = "schijven", lijst = l });
    }

    static readonly Dictionary<string, string> NAMEN = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
    { "brave", "Brave" },
    { "chrome", "Chrome" },
    { "msedge", "Edge" },
    { "firefox", "Firefox" },
    { "discord", "Discord" },
    { "spotify", "Spotify" },
    { "steam", "Steam" },
    { "steamwebhelper", "Steam" },
    { "steamservice", "Steam" },
    { "wallpaper32", "Wallpaper Engine" },
    { "wallpaper64", "Wallpaper Engine" },
    { "webwallpaper32", "Wallpaper Engine" },
    { "seelen-ui", "Seelen" },
    { "slu-service", "Seelen" },
    { "claude", "Claude" },
    { "explorer", "Verkenner" },
    { "dwm", "Windows-beeld" },
    { "system", "Windows" },
    { "svchost", "Windows" },
    { "csrss", "Windows" },
    { "services", "Windows" },
    { "lsass", "Windows" },
    { "wininit", "Windows" },
    { "winlogon", "Windows" },
    { "registry", "Windows" },
    { "memory compression", "Windows" },
    { "runtimebroker", "Windows" },
    { "searchapp", "Windows zoeken" },
    { "searchindexer", "Windows zoeken" },
    { "searchhost", "Windows zoeken" },
    { "audiodg", "Geluid" },
    { "msmpeng", "Virusscanner" },
    { "photoshop", "Photoshop" },
    { "dixos", "DIXOS" },
    { "rainmeter", "Rainmeter" },
    { "epicgameslauncher", "Epic Games" },
    { "epicwebhelper", "Epic Games" },
    { "fortniteclient-win64-shipping", "Fortnite" },
    { "rocketleague", "Rocket League" },
    { "obs64", "OBS Studio" },
    { "nvcontainer", "NVIDIA" },
    { "nvidia overlay", "NVIDIA" },
    { "nvdisplay.container", "NVIDIA" },
    { "icloudservices", "iCloud" },
    { "iclouddrive", "iCloud" },
    { "icloudphotos", "iCloud" },
    { "python", "Python" },
    { "taskmgr", "Taakbeheer" },
    { "wmiprvse", "Windows" },
    { "powershell", "PowerShell" },
    { "quicklook", "QuickLook" }
    };

    unsafe void Drukste()
    {
        int nodig, st;
        while ((st = NtQuerySystemInformation(5, buf, bufN, out nodig)) == unchecked((int)0xC0000004))
        {
            bufN = nodig + 131072;
            buf = Marshal.ReAllocHGlobal(buf, new IntPtr(bufN));
        }
        if (st != 0) return;
        long nu = DateTime.UtcNow.Ticks;
        var nieuw = new Dictionary<uint, long>();
        var naam = new Dictionary<uint, string>();
        var ouder = new Dictionary<uint, uint>();
        long in1 = 0;
        byte* p = (byte*)buf;
        while (true)
        {
            uint pid = (uint)*(long*)(p + 80);
            long t = *(long*)(p + 40) + *(long*)(p + 48);
            int n = *(ushort*)(p + 56) / 2;
            char* s = *(char**)(p + 64);
            string nm = n > 0 && s != null ? new string(s, 0, n) : pid == 0 ? "" : "System";
            if (nm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nm = nm.Substring(0, nm.Length - 4);
            if (pid != 0)
            {
                nieuw[pid] = t;
                naam[pid] = nm;
                ouder[pid] = (uint)*(long*)(p + 88);
                if (nm.Equals("winlogon", StringComparison.OrdinalIgnoreCase))
                {
                    long c = *(long*)(p + 32);
                    if (in1 == 0 || c < in1) in1 = c;
                }
            }
            uint v = *(uint*)p;
            if (v == 0) break;
            p += v;
        }
        inlog = in1;
        double dt = nu - oudCpuTijd;
        if (oudCpuTijd > 0 && dt > 0 && dt < 300000000)
        {
            var som = new Dictionary<string, double>();
            foreach (var q in nieuw)
            {
                long o;
                if (!oudCpu.TryGetValue(q.Key, out o) || q.Value <= o) continue;
                string nm = naam[q.Key];
                uint k = q.Key;
                int d = 0; // webonderdelen tellen bij het programma waar ze bij horen
                while (nm.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase) && d++ < 6)
                {
                    uint o2;
                    string n2;
                    if (!ouder.TryGetValue(k, out o2) || !naam.TryGetValue(o2, out n2)) break;
                    k = o2;
                    nm = n2;
                }
                string f;
                if (!NAMEN.TryGetValue(nm, out f)) f = nm.Length > 1 ? char.ToUpper(nm[0]) + nm.Substring(1) : nm;
                double pr = (q.Value - o) / dt * 100 / Environment.ProcessorCount;
                double h;
                som.TryGetValue(f, out h);
                som[f] = h + pr;
            }
            top = som.OrderByDescending(x => x.Value)
                .Take(6)
                .Select(x => (object)new { naam = x.Key, cpu = Math.Round(x.Value, 1) })
                .ToList();
        }
        oudCpu = nieuw;
        oudCpuTijd = nu;
    }
}
