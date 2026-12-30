using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Bestanden heen en weer met je iPhone of Mac over je eigen wifi, zonder app: een QR-code scannen opent een pagina in
// Safari.
// Staat alleen aan zolang het venster open is, alleen voor apparaten in je eigen netwerk, met elke keer een nieuwe
// geheime link.
class Delen
{
    readonly Kern kern;
    TcpListener oor;
    string sleutel;
    System.Threading.Timer klok;
    long laatst;
    int bezig;
    public Delen(Kern k) { kern = k; }

    public static string Map
    {
        get
        {
            return Directory.Exists(@"D:\")
                ? @"D:\DIXOS Gedeeld"
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    @"Downloads\DIXOS Gedeeld");
        }
    }

    static long Nu { get { return (long)N.GetTickCount64(); } }

    public void Vraag(string wat)
    {
        try
        {
            if (wat == "aan")
                Aan();
            else if (wat == "uit")
                Uit();
            else if (wat == "map")
            {
                Directory.CreateDirectory(Map);
                N.AllowSetForegroundWindow(-1);
                Process.Start("explorer.exe", "\"" + Map + "\"");
            }
        }
        catch (Exception e)
        {
            Log.Schrijf("Delen: " + e.Message);
            kern.Meld("Delen lukt nu niet");
            Uit();
        }
        Meld();
    }

    static string Adres()
    {
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n =>
            n.OperationalStatus == OperationalStatus.Up
                && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                    && !g.Address.Equals(IPAddress.Any))))
            foreach (var a in n.GetIPProperties().UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork
                    && Eigen(a.Address))
                    return a.Address.ToString();
        return null;
    }

    static bool Eigen(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return b.Length == 4
            && (b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32);
    }

    void Meld()
    {
        string url = null;
        string[] qr = null;
        if (oor != null)
        {
            string a = Adres();
            if (a != null)
            {
                url = "http://" + a + ":" + ((IPEndPoint)oor.LocalEndpoint).Port + "/" + sleutel;
                qr = Qr.Maak(url);
            }
        }
        kern.Stuur("delen", new { t = "delen", url, qr, map = Map });
    }

    void Aan()
    {
        laatst = Nu;
        if (oor != null) return;
        Directory.CreateDirectory(Map);
        var r = new byte[9];
        using (var g = RandomNumberGenerator.Create()) g.GetBytes(r);
        sleutel = Convert.ToBase64String(r).Replace('+', 'a').Replace('/', 'b').ToLowerInvariant();
        var t = new TcpListener(Kern.Los ? IPAddress.Loopback : IPAddress.Any, 8788);
        try
        {
            t.Start();
        }
        catch (SocketException)
        {
            t = new TcpListener(Kern.Los ? IPAddress.Loopback : IPAddress.Any, 0);
            t.Start();
        }
        oor = t;
        new Thread(() =>
        {
            try
            {
                while (true)
                {
                    var c = t.AcceptTcpClient();
                    if (bezig >= 8)
                    {
                        c.Close();
                        continue;
                    }
                    Interlocked.Increment(ref bezig);
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            Klant(c);
                        }
                        catch (Exception e)
                        {
                            Log.Schrijf("Delen: " + e.Message);
                        }
                        finally
                        {
                            c.Close();
                            Interlocked.Decrement(ref bezig);
                        }
                    });
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true, Name = "Delen" }.Start();
        klok = new System.Threading.Timer(_ =>
        {
            if (Nu - laatst > 600000 && bezig == 0)
            {
                Uit();
                Meld();
            }
        }, null, 60000, 60000);
    }

    public void Uit()
    {
        var t = oor;
        oor = null;
        sleutel = null;
        if (t != null) t.Stop();
        if (klok != null)
        {
            klok.Dispose();
            klok = null;
        }
    }

    void Klant(TcpClient c)
    {
        if (!Eigen(((IPEndPoint)c.Client.RemoteEndPoint).Address)) return;
        c.ReceiveTimeout = c.SendTimeout = 30000;
        var s = c.GetStream();
        var kop = new StringBuilder();
        int b;
        while (!kop.ToString().EndsWith("\r\n\r\n"))
        {
            b = s.ReadByte();
            if (b < 0 || kop.Length > 16000) return;
            kop.Append((char)b);
        }
        var regels = kop.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        var eerste = regels[0].Split(' ');
        if (eerste.Length < 2) return;
        var deel = eerste[1].Split('?')[0].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        string k = sleutel;
        if (k == null || deel.Length < 1 || deel[0] != k)
        {
            Antwoord(s, "404 Not Found", "text/plain", "niet gevonden");
            return;
        }
        laatst = Nu;
        if (eerste[0] == "GET" && deel.Length == 1)
            Antwoord(s, "200 OK", "text/html", PAGINA.Replace("__K__", k));
        else if (eerste[0] == "GET" && deel.Length == 2 && deel[1] == "lijst")
            Antwoord(
                s,
                "200 OK",
                "application/json",
                Kern.Js.Serialize(new DirectoryInfo(Map)
                    .GetFiles()
                    .Where(f => f.Extension != ".deel" && (f.Attributes & FileAttributes.Hidden) == 0)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Take(100)
                    .Select(f => new { naam = f.Name, maat = f.Length })
                    .ToArray()));
        else if (eerste[0] == "GET" && deel.Length == 3 && deel[1] == "f")
        {
            var pad = Path.Combine(Map, Schoon(Uri.UnescapeDataString(deel[2])));
            if (!File.Exists(pad))
            {
                Antwoord(s, "404 Not Found", "text/plain", "weg");
                return;
            }
            using (var f = new FileStream(pad, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var h =
                    Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: "
                        + "attachment; filename*=UTF-8''"
                        + Uri.EscapeDataString(Path.GetFileName(pad))
                        + "\r\nContent-Length: "
                        + f.Length
                        + "\r\nConnection: close\r\n\r\n");
                s.Write(h, 0, h.Length);
                f.CopyTo(s, 1 << 20);
            }
        }
        else if (eerste[0] == "PUT" && deel.Length == 3 && deel[1] == "op")
        {
            long n;
            var lengte =
                regels.FirstOrDefault(r => r.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
            if (lengte == null || !long.TryParse(lengte.Substring(15).Trim(), out n) || n < 0)
            {
                Antwoord(s, "411 Length Required", "text/plain", "lengte");
                return;
            }
            string naam = Schoon(Uri.UnescapeDataString(deel[2])),
                tijdelijk = Path.Combine(Map, Guid.NewGuid().ToString("N") + ".deel");
            if (new DriveInfo(Path.GetPathRoot(Map)).AvailableFreeSpace < n + (1L << 30))
            {
                Antwoord(s, "507 Insufficient Storage", "text/plain", "vol");
                return;
            }
            try
            {
                using (var f = new FileStream(tijdelijk, FileMode.CreateNew))
                {
                    var buf = new byte[1 << 20];
                    long over = n;
                    while (over > 0)
                    {
                        int g = s.Read(buf, 0, (int)Math.Min(buf.Length, over));
                        if (g <= 0) throw new IOException("verbinding weg");
                        f.Write(buf, 0, g);
                        over -= g;
                        laatst = Nu;
                    }
                }
                // Nooit iets overschrijven
                string doel = Path.Combine(Map, naam);
                for (int i = 2; File.Exists(doel) || Directory.Exists(doel); i++)
                    doel = Path.Combine(
                        Map,
                        Path.GetFileNameWithoutExtension(naam) + " (" + i + ")" + Path.GetExtension(naam));
                File.Move(tijdelijk, doel);
                Antwoord(s, "200 OK", "text/plain", "ok");
                kern.Meld("Ontvangen: " + Path.GetFileName(doel));
            }
            finally
            {
                if (File.Exists(tijdelijk)) File.Delete(tijdelijk);
            }
        }
        else Antwoord(s, "404 Not Found", "text/plain", "niet gevonden");
    }

    static string Schoon(string n)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        n = n.Trim().TrimEnd('.');
        if (n.Length > 150) n = n.Substring(n.Length - 150);
        return n == "" || n.EndsWith(".deel", StringComparison.OrdinalIgnoreCase) ? "bestand" : n;
    }

    static void Antwoord(Stream s, string stand, string soort, string tekst)
    {
        var lijf = Encoding.UTF8.GetBytes(tekst);
        var h =
            Encoding.ASCII.GetBytes("HTTP/1.1 "
                + stand
                + "\r\nContent-Type: "
                + soort
                + "; charset=utf-8\r\nContent-Length: "
                + lijf.Length
                + "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n");
        s.Write(h, 0, h.Length);
        s.Write(lijf, 0, lijf.Length);
    }

    const string PAGINA =
        @"<!doctype html>
<html lang='nl'>
<meta charset='utf-8'>
<meta name='viewport' content='width=device-width,initial-scale=1'>
<title>DIXOS delen</title>
<style>
body { margin: 0; background: #0b0d14; color: #fff; font: 17px -apple-system, system-ui, sans-serif; padding: 28px 20px }
h1 { font-size: 28px; letter-spacing: .2em }
h1 i { font-style: normal; color: #4fe3e0 }
label {
  display: block; text-align: center; background: linear-gradient(92deg, #4fe3e0, #9a6bff);
  color: #06121a; font-weight: 700; border-radius: 18px; padding: 20px
}
input { display: none }
#st { margin: 14px 0; color: #aab }
a {
  display: block; color: #fff; text-decoration: none; background: #1a1e2b;
  border-radius: 14px; padding: 14px 16px; margin: 8px 0; word-break: break-all
}
</style>
<h1>DIX <i>OS</i></h1>
<label>Stuur naar de pc<input type='file' multiple id='in'></label>
<div id='st'></div>
<h3>Van de pc</h3>
<div id='l'></div>
<script>
const K = '/__K__';
const st = document.getElementById('st');

async function lijst() {
  const r = await fetch(K + '/lijst');
  const l = document.getElementById('l');
  l.textContent = '';
  for (const f of await r.json()) {
    const a = document.createElement('a');
    a.href = K + '/f/' + encodeURIComponent(f.naam);
    a.textContent = f.naam;
    l.append(a);
  }
}

document.getElementById('in').onchange = async e => {
  const fs = [...e.target.files];
  let n = 0;
  for (const f of fs) {
    st.textContent = 'Versturen ' + (n + 1) + ' van ' + fs.length + '…';
    try {
      const r = await fetch(K + '/op/' + encodeURIComponent(f.name), { method: 'PUT', body: f });
      if (!r.ok) throw 0;
      n++;
    } catch (x) {
      st.textContent = 'Mislukt bij ' + f.name;
      return;
    }
  }
  st.textContent = n + ' verstuurd';
  lijst();
};
lijst();
</script>
</html>";
}

// Kleine QR-maker: versie 1 t/m 5, foutcorrectie L, masker 0. Genoeg voor een link van 106 tekens.
static class Qr
{
    static readonly int[] DATA = { 19, 34, 55, 80, 108 }, FOUT = { 7, 10, 15, 20, 26 };

    public static string[] Maak(string tekst)
    {
        var t = Encoding.UTF8.GetBytes(tekst);
        int v = 0;
        while (v < 5 && t.Length > DATA[v] - 2) v++;
        if (v == 5) return null;
        var bits = new List<int>();
        Action<int, int> zet = (w, n) =>
        {
            for (int i = n - 1; i >= 0; i--) bits.Add(w >> i & 1);
        };
        zet(4, 4);
        zet(t.Length, 8);
        foreach (var x in t) zet(x, 8);
        zet(0, Math.Min(4, DATA[v] * 8 - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(0);
        var d = new List<byte>();
        for (int i = 0; i < bits.Count; i += 8)
        {
            int w = 0;
            for (int j = 0; j < 8; j++) w = w << 1 | bits[i + j];
            d.Add((byte)w);
        }
        for (int i = 0; d.Count < DATA[v]; i++) d.Add((byte)(i % 2 == 0 ? 0xEC : 0x11));
        var alle = d.Concat(Rs(d, FOUT[v])).ToArray();

        int m = 21 + 4 * v;
        var z = new bool[m, m];
        var vast = new bool[m, m];
        Action<int, int, bool> p = (r, k, aan) =>
        {
            if (r >= 0 && k >= 0 && r < m && k < m)
            {
                z[r, k] = aan;
                vast[r, k] = true;
            }
        };
        foreach (var h in new[] { new[] { 0, 0 }, new[] { 0, m - 7 }, new[] { m - 7, 0 } })
            for (int r = -1; r <= 7; r++)
                for (int k = -1; k <= 7; k++)
                {
                    int a = Math.Max(Math.Abs(r - 3), Math.Abs(k - 3));
                    p(h[0] + r, h[1] + k, a != 2 && a != 4);
                }
        if (v > 0)
            for (int r = -2; r <= 2; r++)
                for (int k = -2; k <= 2; k++) p(m - 7 + r, m - 7 + k, Math.Max(Math.Abs(r), Math.Abs(k)) != 1);
        for (int i = 8; i < m - 8; i++)
        {
            p(6, i, i % 2 == 0);
            p(i, 6, i % 2 == 0);
        }
        const int VORM = 0x77C4; // foutcorrectie L, masker 0
        int[][] een =
        {
            new[] { 8, 0 },
            new[] { 8, 1 },
            new[] { 8, 2 },
            new[] { 8, 3 },
            new[] { 8, 4 },
            new[] { 8, 5 },
            new[] { 8, 7 },
            new[] { 8, 8 },
            new[] { 7, 8 },
            new[] { 5, 8 },
            new[] { 4, 8 },
            new[] { 3, 8 },
            new[] { 2, 8 },
            new[] { 1, 8 },
            new[] { 0, 8 }
        };
        for (int i = 0; i < 15; i++)
        {
            bool aan = (VORM >> (14 - i) & 1) == 1;
            p(een[i][0], een[i][1], aan);
            if (i < 7) p(m - 1 - i, 8, aan); else p(8, m - 15 + i, aan);
        }
        p(m - 8, 8, true);
        int bit = 0;
        bool op = true;
        for (int k = m - 1; k > 0; k -= 2)
        {
            if (k == 6) k--;
            for (int i = 0; i < m; i++)
            {
                int r = op ? m - 1 - i : i;
                for (int j = 0; j < 2; j++)
                {
                    if (vast[r, k - j]) continue;
                    bool aan = bit < alle.Length * 8 && (alle[bit >> 3] >> (7 - (bit & 7)) & 1) == 1;
                    bit++;
                    z[r, k - j] = aan ^ ((r + k - j) % 2 == 0);
                }
            }
            op = !op;
        }
        return Enumerable.Range(0, m)
            .Select(r => new string(Enumerable.Range(0, m).Select(k => z[r, k] ? '1' : '0').ToArray()))
            .ToArray();
    }

    static byte[] Rs(List<byte> d, int n)
    {
        var exp = new int[512];
        var log = new int[256];
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            exp[i] = x;
            log[x] = i;
            x <<= 1;
            if (x > 255) x ^= 0x11D;
        }
        for (int i = 255; i < 512; i++) exp[i] = exp[i - 255];
        Func<int, int, int> maal = (a, b) => a == 0 || b == 0 ? 0 : exp[log[a] + log[b]];
        var g = new int[] { 1 };
        for (int i = 0; i < n; i++)
        {
            var h = new int[g.Length + 1];
            for (int j = 0; j < g.Length; j++)
            {
                h[j] ^= g[j];
                h[j + 1] ^= maal(g[j], exp[i]);
            }
            g = h;
        }
        var rest = new int[n];
        foreach (var b in d)
        {
            int f = b ^ rest[0];
            Array.Copy(rest, 1, rest, 0, n - 1);
            rest[n - 1] = 0;
            for (int j = 0; j < n; j++) rest[j] ^= maal(g[j + 1], f);
        }
        return rest.Select(q => (byte)q).ToArray();
    }
}
