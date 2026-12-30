using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

// Wat er speelt, met albumhoes. Komt van Windows zelf (dezelfde bron als de volumeknop), dus zonder inloggen bij
// Spotify.
class Muziek
{
    class Speler
    {
        public string id, sleutel = "", hoes;
        public byte[] vinger;
        public long hoesTot, laatstSpeelt;
        public bool speelt;
    }

    readonly Kern kern;
    GlobalSystemMediaTransportControlsSessionManager beheer;
    readonly Dictionary<string, Speler> bekend = new Dictionary<string, Speler>();
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    volatile int snel;
    string vorig = "";
    readonly Dictionary<string, double> plek = new Dictionary<string, double>();
    long plekTijd;
    string fout;
    readonly string map;

    public Muziek(Kern k)
    {
        kern = k;
        map = Path.Combine(Kern.Gegevens, "beeld");
    }

    public void Start() { new Thread(Lus) { IsBackground = true, Name = "Muziek" }.Start(); }
    public void Wek() { wek.Set(); }

    static T Wacht<T>(IAsyncOperation<T> op)
    {
        int n = 0;
        while (op.Status == AsyncStatus.Started)
        {
            if (++n > 600)
            {
                op.Cancel();
                throw new TimeoutException("geen antwoord van de speler");
            }
            Thread.Sleep(5);
        }
        return op.GetResults();
    }

    static long Nu { get { return (long)N.GetTickCount64(); } }

    void Lus()
    {
        Opruimen();
        while (true)
        {
            try
            {
                if (kern.IetsZichtbaar) Kijk();
                fout = null;
            }
            catch (Exception e)
            {
                if (fout != e.Message)
                {
                    fout = e.Message;
                    Log.Schrijf("Muziek: " + e.Message);
                }
                beheer = null;
            }
            int w = snel > 0 ? 220 : 1000;
            if (snel > 0) snel--;
            wek.WaitOne(w);
        }
    }

    void Kijk()
    {
        if (beheer == null) beheer = Wacht(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
        long nu = Nu;
        var uit = new List<Dictionary<string, object>>();
        var gezien = new HashSet<string>();
        bool sprong = false;
        foreach (var s in beheer.GetSessions())
        {
            string id = s.SourceAppUserModelId ?? "";
            if (!gezien.Add(id)) continue;
            GlobalSystemMediaTransportControlsSessionMediaProperties p;
            try
            {
                p = Wacht(s.TryGetMediaPropertiesAsync());
            }
            catch
            {
                continue;
            }
            if (p == null || string.IsNullOrEmpty(p.Title)) continue;
            Speler sp;
            if (!bekend.TryGetValue(id, out sp)) bekend[id] = sp = new Speler { id = id };
            var info = s.GetPlaybackInfo();
            var lijn = s.GetTimelineProperties();
            bool speelt = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (speelt) sp.laatstSpeelt = nu;
            sp.speelt = speelt;
            bool spotify = id.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0;
            // oude, stille browserpagina's niet tonen
            if (!spotify && !speelt && nu - sp.laatstSpeelt > 180000) continue;
            string sl = p.Title + "\u0001" + p.Artist + "\u0001" + p.AlbumTitle;
            if (sl != sp.sleutel)
            {
                sp.sleutel = sl;
                sp.hoesTot = nu + 3200;
                snel = Math.Max(snel, 6);
            }
            if (nu < sp.hoesTot || sp.hoes == null) Hoes(sp, p.Thumbnail, spotify);
            double duur = (lijn.EndTime - lijn.StartTime).TotalSeconds, pos = lijn.Position.TotalSeconds;
            if (speelt && duur > 0)
            {
                var sinds = DateTimeOffset.Now - lijn.LastUpdatedTime;
                if (sinds.TotalSeconds > 0 && sinds.TotalHours < 12) pos += sinds.TotalSeconds;
            }
            pos = Math.Max(0, Math.Min(pos, Math.Max(0, duur)));
            double oud;
            if (plek.TryGetValue(id, out oud))
            {
                if (Math.Abs(oud + (speelt ? (nu - plekTijd) / 1000.0 : 0) - pos) > 1.6) sprong = true;
            }
            plek[id] = pos;
            uit.Add(new Dictionary<string, object>
            {
            { "id", id },
            { "app", Naam(id) },
            { "titel", p.Title },
            { "artiest", p.Artist },
            { "album", p.AlbumTitle },
            { "hoes", sp.hoes },
            { "speelt", speelt },
            { "positie", Math.Round(pos, 2) },
            { "duur", duur > 1 ? Math.Round(duur, 2) : 0 },
            { "_s", (speelt ? 0 : 2) + (spotify ? 0 : 1) }
            });
        }
        plekTijd = nu;
        foreach (var weg in bekend.Keys.Where(x => !gezien.Contains(x)).ToArray())
        {
            bekend.Remove(weg);
            plek.Remove(weg);
        }
        var lijst = uit.OrderBy(x => (int)x["_s"]).ToList();
        string tek = string.Join(
            "|",
            lijst.Select(x =>
                x["id"]
                    + "~"
                    + x["titel"]
                    + "~"
                    + x["artiest"]
                    + "~"
                    + x["hoes"]
                    + "~"
                    + x["speelt"]
                    + "~"
                    + x["duur"]));
        foreach (var x in lijst) x.Remove("_s");
        if (tek != vorig || sprong)
        {
            vorig = tek;
            kern.Stuur("muziek", new { t = "muziek", spelers = lijst });
        }
    }

    string Naam(string id)
    {
        string l = id.ToLowerInvariant();
        foreach (var q in new[]
        {
            "spotify:Spotify",
            "brave:Brave",
            "chrome:Chrome",
            "msedge:Edge",
            "edge:Edge",
            "firefox:Firefox",
            "vlc:VLC",
            "applemusic:Apple Music",
            "appletv:Apple TV",
            "itunes:iTunes",
            "discord:Discord",
            "netflix:Netflix",
            "zunemusic:Mediaspeler",
            "zunevideo:Films en tv"
        })
        {
            var d = q.Split(':');
            if (l.Contains(d[0])) return d[1];
        }
        string n = kern.Progs.NaamVan(id);
        if (n != null) return n;
        n = id.Contains("!")
            ? id.Substring(0, id.IndexOf('!')).Split('_')[0].Split('.').Last()
            : Path.GetFileNameWithoutExtension(id);
        return string.IsNullOrEmpty(n) ? "Muziek" : char.ToUpper(n[0]) + n.Substring(1);
    }

    void Hoes(Speler sp, IRandomAccessStreamReference bron, bool spotify)
    {
        if (bron == null)
        {
            sp.hoes = null;
            sp.vinger = null;
            return;
        }
        try
        {
            byte[] b;
            using (var st = Wacht(bron.OpenReadAsync()))
            using (var lezer = new DataReader(st.GetInputStreamAt(0)))
            {
                uint n = (uint)st.Size;
                if (n == 0 || n > 20000000) return;
                Wacht<uint>(lezer.LoadAsync(n));
                b = new byte[n];
                lezer.ReadBytes(b);
            }
            byte[] v;
            using (var m = MD5.Create()) v = m.ComputeHash(b);
            if (sp.vinger != null && v.SequenceEqual(sp.vinger)) return;
            string naam = "hoes-"
                + BitConverter.ToString(v).Replace("-", "").Substring(0, 16).ToLowerInvariant()
                + ".jpg",
                pad = Path.Combine(map, naam);
            if (!File.Exists(pad)) Bewaar(b, pad, spotify);
            sp.vinger = v;
            sp.hoes = "https://beeld.example/" + naam;
        }
        catch (Exception e)
        {
            if (fout != e.Message)
            {
                fout = e.Message;
                Log.Schrijf("Hoes: " + e.Message);
            }
        }
    }

    static void Bewaar(byte[] b, string pad, bool spotify)
    {
        using (var ms = new MemoryStream(b))
        using (var i = new Bitmap(ms))
        {
            var r = new Rectangle(0, 0, i.Width, i.Height);
            // Spotify zet een rand en zijn eigen logo om de hoes; alleen de hoes zelf overhouden
            if (spotify && i.Width == 300 && i.Height == 300 && Leeg(i, 6, 150) && Leeg(i, 20, 60) && Leeg(i, 292, 150))
                r = new Rectangle(34, 1, 233, 233);
            else if (i.Width > i.Height * 1.2)
            {
                int k = i.Height;
                r = new Rectangle((i.Width - k) / 2, 0, k, k);
            }
            int m = Math.Min(600, Math.Max(r.Width, 64)), h = (int)Math.Round(m * r.Height / (double)r.Width);
            using (var o = new Bitmap(m, h, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(o))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    using (var a = new ImageAttributes())
                    {
                        a.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                        g.DrawImage(i, new Rectangle(0, 0, m, h), r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel, a);
                    }
                }
                var c = ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid);
                using (var p = new EncoderParameters(1))
                {
                    p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L);
                    o.Save(pad, c, p);
                }
            }
        }
    }

    static bool Leeg(Bitmap b, int x, int y)
    {
        var c = b.GetPixel(x, y);
        return c.A < 20 || (c.R < 6 && c.G < 6 && c.B < 6);
    }

    void Opruimen()
    {
        try
        {
            foreach (var f in new DirectoryInfo(map)
                .GetFiles("hoes-*.jpg")
                .OrderByDescending(f => f.LastWriteTime)
                .Skip(60))
                f.Delete();
        }
        catch { }
    }

    public void Doe(string id, string wat, double waarde)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var m = Wacht(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                var s = m.GetSessions().FirstOrDefault(x => x.SourceAppUserModelId == id);
                if (s == null) return;
                if (wat == "speel")
                    Wacht<bool>(s.TryTogglePlayPauseAsync());
                else if (wat == "vorige")
                    Wacht<bool>(s.TrySkipPreviousAsync());
                else if (wat == "volgende")
                    Wacht<bool>(s.TrySkipNextAsync());
                else if (wat == "naar")
                    Wacht<bool>(s.TryChangePlaybackPositionAsync((long)(waarde * TimeSpan.TicksPerSecond)));
            }
            catch (Exception e)
            {
                Log.Schrijf("Muziekknop: " + e.Message);
            }
            snel = 8;
            wek.Set();
        });
    }
}
