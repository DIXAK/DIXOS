using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

// Weer via Open-Meteo (gratis, zonder account). Alleen de afgeronde plek van de gekozen plaats gaat mee. Zolang er geen
// plaats is gekozen, wordt er niets opgehaald.
class Weer
{
    readonly Kern kern;
    readonly AutoResetEvent wek = new AutoResetEvent(false);
    static readonly CultureInfo I = CultureInfo.InvariantCulture;
    public Weer(Kern k) { kern = k; }
    public void Start() { new Thread(Lus) { IsBackground = true, Name = "Weer" }.Start(); }
    public void Nu() { wek.Set(); }

    static string Haal(string url)
    {
        var r = (HttpWebRequest)WebRequest.Create(url);
        r.Timeout = 12000;
        r.ReadWriteTimeout = 12000;
        r.UserAgent = "DixOS/1.0";
        r.AutomaticDecompression = DecompressionMethods.GZip;
        using (var a = r.GetResponse())
        using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
    }

    static Dictionary<string, object> Obj(string j) { return Kern.Js.Deserialize<Dictionary<string, object>>(j); }
    static double D(object o) { return o == null ? 0 : Convert.ToDouble(o, I); }

    void Lus()
    {
        int mis = 0;
        while (true)
        {
            int w;
            try
            {
                Vers();
                mis = 0;
                w = 20 * 60000;
            }
            catch (Exception e)
            {
                if (mis++ == 0) Log.Schrijf("Weer: " + e.Message);
                w = Math.Min(10, mis) * 60000;
                if (mis == 1) w = 15000;
            }
            wek.WaitOne(w);
            Thread.Sleep(300);
        }
    }

    void Vers()
    {
        var p = kern.Alg("plaats") as Dictionary<string, object>;
        if (p == null || !p.ContainsKey("lat"))
        {
            kern.Stuur("weer", new { t = "weer", geen = true });
            return;
        }
        double lat = D(p["lat"]), lon = D(p["lon"]);
        string naam = (p["naam"] ?? "").ToString();
        var j =
            Obj(Haal("https://api.open-meteo.com/v1/forecast?latitude="
                + lat.ToString("0.00", I)
                + "&longitude="
                + lon.ToString("0.00", I)
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10"
                + "m,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_"
                + "max&timezone=auto&forecast_days=6"));
        var n = (Dictionary<string, object>)j["current"];
        var d = (Dictionary<string, object>)j["daily"];
        Func<string, ArrayList> r = k => (ArrayList)d[k];
        var nl = CultureInfo.GetCultureInfo("nl-NL");
        var dagen = new List<object>();
        for (int i = 1; i < r("time").Count; i++)
        {
            var t = DateTime.ParseExact(r("time")[i].ToString(), "yyyy-MM-dd", I);
            dagen.Add(new
            {
                naam = t.ToString("ddd", nl).Trim('.'),
                code = (int)D(r("weather_code")[i]),
                max = D(r("temperature_2m_max")[i]),
                min = D(r("temperature_2m_min")[i]),
                regen = (int)D(r("precipitation_probability_max")[i])
            });
        }
        kern.Stuur(
            "weer",
            new
            {
                t = "weer",
                plaats = naam,
                nu = new
                {
                    temp = D(n["temperature_2m"]),
                    voelt = D(n["apparent_temperature"]),
                    code = (int)D(n["weather_code"]),
                    vocht = D(n["relative_humidity_2m"]),
                    wind = D(n["wind_speed_10m"]),
                    nacht = D(n["is_day"]) < .5
                },
                dagen
            });
    }

    public void ZoekPlaats(string z, Venster v)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var j =
                    Obj(Haal("https://geocoding-api.open-meteo.com/v1/search?count=6&language=nl&format=json&name="
                        + Uri.EscapeDataString(z)));
                object o;
                var l = j.TryGetValue("results", out o) && o is ArrayList
                    ? ((ArrayList)o).Cast<Dictionary<string, object>>().Select(x =>
                    {
                        object s;
                        string st = x.TryGetValue("admin1", out s) && s != null ? s.ToString() : "";
                        object c;
                        if (x.TryGetValue("country_code", out c) && c != null && c.ToString() != "NL")
                        {
                            object cn;
                            st = x.TryGetValue("country", out cn) && cn != null ? cn.ToString() : st;
                        }
                        return (object)new
                        {
                            naam = x["name"],
                            streek = st,
                            lat = D(x["latitude"]),
                            lon = D(x["longitude"])
                        };
                    }).ToArray()
                    : new object[0];
                v.Post(Kern.Js.Serialize(new { t = "plaatsen", lijst = l }));
                if (l.Length == 0) kern.Meld("Geen plaats gevonden");
            }
            catch (Exception e)
            {
                Log.Schrijf("Plaats zoeken: " + e.Message);
                kern.Meld("Zoeken lukt nu niet");
            }
        });
    }
}
