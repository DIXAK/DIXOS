using System;
using System.IO;

// Nederlands of Engels, voor de vragenlijst en het installatieprogramma. De keuze staat in gegevens\taal.txt
static class Taal
{
    public static bool En;

    public static string T(string nl, string en) { return En ? en : nl; }

    // false als er nog niets gekozen is; dan blijft de taal zoals hij was
    public static bool Lees(string gegevens)
    {
        try
        {
            string p = Path.Combine(gegevens, "taal.txt");
            if (!File.Exists(p)) return false;
            En = File.ReadAllText(p).Trim() == "en";
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void Bewaar(string gegevens)
    {
        try
        {
            Directory.CreateDirectory(gegevens);
            File.WriteAllText(Path.Combine(gegevens, "taal.txt"), En ? "en" : "nl");
        }
        catch { }
    }
}
