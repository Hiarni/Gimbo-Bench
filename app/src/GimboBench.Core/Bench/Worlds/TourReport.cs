using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench.Worlds;

/// <summary>Eine Zone der Weltenreise im Bericht: Name, Akzentfarbe (#RRGGBB), Punkte (0 = ohne), Bildzeiten in ms, Szenen mit Startsekunde.</summary>
public sealed record TourZone(string Name, string Color, double Score, double[] Ms, (double Start, string Name)[] Scenes);

/// <summary>Kennzahlen eines Abschnitts (ganze Reise, Zone oder Szene). Tiefstwerte unter 20 Bildern sind 0.</summary>
public sealed record TourStats(int Frames, double Seconds, double AvgFps, double Low1Fps, double Low01Fps, double P50Ms, double P90Ms, double P99Ms, double MaxMs, int Stutters);

/// <summary>Eine Szene einer Zone, Start und Ende in Sekunden ab Beginn der Zone.</summary>
public sealed record TourSceneRow(int Zone, string Scene, double Start, TourStats Stats);

/// <summary>Ein Ruckler: Bild (über die ganze Reise gezählt), Zone, Szene, Zeitpunkt (gesamt und in der Zone), Bildzeit und wie viel länger als üblich.</summary>
public sealed record TourStutter(int Frame, int Zone, string Scene, double Time, double ZoneTime, double Ms, double Factor);

/// <summary>
/// Alles für die genaue Auswertung eines Laufs der Weltenreise: Kennzahlen je Reise, Zone und Szene, alle Ruckler, Verteilung der Bildzeiten,
/// dazu der Export als CSV (jedes Bild) und als eigenständige HTML-Seite.
/// </summary>
public sealed class TourReport
{
    public IReadOnlyList<TourZone> Zones { get; }
    public string Settings { get; }
    public string System { get; }
    public string Version { get; }
    public DateTime When { get; }
    public double Total { get; }

    /// <summary>Bildzeiten aller Zonen hintereinander.</summary>
    public double[] All { get; }

    /// <summary>Erstes Bild jeder Zone in <see cref="All"/>, dazu am Ende die Gesamtzahl.</summary>
    public int[] ZoneStart { get; }

    /// <summary>Beginn jedes Bildes in Sekunden ab Start der Reise.</summary>
    public double[] Time { get; }

    /// <summary>Median der Bildzeit je Zone: Maßstab für Ruckler, auch in jeder Szene der Zone.</summary>
    public double[] Median { get; }

    // Sekunden ab Beginn der eigenen Zone, je Zone ab null summiert wie auf der Seite (sonst andere Szene an Grenzen durch Rundung)
    private readonly double[] _zoneTime;

    public TourReport(IReadOnlyList<TourZone> zones, string settings, DateTime when, double total, string system = "", string version = "")
    {
        Zones = zones;
        Settings = settings;
        When = when;
        Total = total;
        System = system;
        Version = version;
        ZoneStart = new int[zones.Count + 1];
        for (int z = 0; z < zones.Count; z++) ZoneStart[z + 1] = ZoneStart[z] + zones[z].Ms.Length;
        All = [.. zones.SelectMany(z => z.Ms)];
        Time = new double[All.Length];
        _zoneTime = new double[All.Length];
        double acc = 0;
        for (int z = 0; z < zones.Count; z++)
        {
            double t = 0;
            for (int i = ZoneStart[z]; i < ZoneStart[z + 1]; i++)
            {
                Time[i] = acc / 1000;
                _zoneTime[i] = t / 1000;
                acc += All[i];
                t += All[i];
            }
        }
        Median = [.. zones.Select(z => MedianOf(z.Ms))];
    }

    public static double MedianOf(IReadOnlyList<double> ms) => ms.Count == 0 ? 0 : ms.OrderBy(x => x).ElementAt(ms.Count / 2);

    /// <summary>Ruckler: mehr als 2,5-mal so lang wie der Median der Zone und über 20 ms.</summary>
    public static bool IsStutter(double ms, double median) => ms > Math.Max(20, median * 2.5);

    /// <summary>Alle Ruckler einer Reihe (Index in der Reihe), gemessen am eigenen Median.</summary>
    public static List<int> StutterIndices(IReadOnlyList<double> ms)
    {
        double med = MedianOf(ms);
        var list = new List<int>();
        for (int i = 0; i < ms.Count; i++)
            if (IsStutter(ms[i], med)) list.Add(i);
        return list;
    }

    public static TourStats StatsOf(IReadOnlyList<double> ms, double median)
    {
        if (ms.Count == 0) return new TourStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        return new TourStats(ms.Count, ms.Sum() / 1000, WorldRunResult.AvgFpsOf(ms), WorldRunResult.LowFps(ms, 0.01), WorldRunResult.LowFps(ms, 0.001),
            WorldRunResult.PercentileMs(ms, 0.50), WorldRunResult.PercentileMs(ms, 0.90), WorldRunResult.PercentileMs(ms, 0.99),
            ms.Max(), ms.Count(x => IsStutter(x, median)));
    }

    /// <summary>Kennzahlen einer Zone, mit zone = -1 der ganzen Reise (Ruckler je Zone gezählt).</summary>
    public TourStats Stats(int zone)
    {
        if (zone >= 0) return StatsOf(Zones[zone].Ms, Median[zone]);
        var all = StatsOf(All, 0);
        return all with { Stutters = Enumerable.Range(0, Zones.Count).Sum(z => Zones[z].Ms.Count(x => IsStutter(x, Median[z]))) };
    }

    /// <summary>Zone des Bildes (über die ganze Reise gezählt).</summary>
    public int ZoneOf(int frame)
    {
        for (int z = Zones.Count - 1; z >= 0; z--)
            if (frame >= ZoneStart[z]) return z;
        return 0;
    }

    /// <summary>Sekunden seit Beginn der Zone.</summary>
    public double ZoneTime(int frame) => _zoneTime[frame];

    /// <summary>Szene zum Zeitpunkt (Sekunden ab Beginn der Zone); vor der ersten Szene zählt die erste.</summary>
    public static string SceneAt((double Start, string Name)[] scenes, double seconds)
    {
        if (scenes.Length == 0) return "";
        // ohne Sortieren (läuft für jedes Bild): späteste Szene, die schon begonnen hat; bei gleichem Start die spätere wie in Scenes()
        var best = scenes.MinBy(s => s.Start);
        bool started = false;
        foreach (var s in scenes)
            if (s.Start <= seconds && (!started || s.Start >= best.Start))
            {
                best = s;
                started = true;
            }
        return best.Name;
    }

    public string SceneOf(int frame) => SceneAt(Zones[ZoneOf(frame)].Scenes, ZoneTime(frame));

    /// <summary>Kennzahlen je Szene, für eine Zone oder (zone = -1) für alle.</summary>
    public List<TourSceneRow> Scenes(int zone = -1)
    {
        var rows = new List<TourSceneRow>();
        for (int z = 0; z < Zones.Count; z++)
        {
            if (zone >= 0 && z != zone) continue;
            var zd = Zones[z];
            var times = _zoneTime.AsSpan(ZoneStart[z], zd.Ms.Length).ToArray();
            var scenes = zd.Scenes.OrderBy(s => s.Start).ToArray();
            if (scenes.Length == 0) scenes = [(0, L.T("ganze Zone", "whole zone"))];
            for (int k = 0; k < scenes.Length; k++)
            {
                double a = k == 0 ? 0 : scenes[k].Start, b = k + 1 < scenes.Length ? scenes[k + 1].Start : double.MaxValue;
                var ms = new List<double>();
                for (int i = 0; i < times.Length; i++)
                    if (times[i] >= a && times[i] < b) ms.Add(zd.Ms[i]);
                rows.Add(new TourSceneRow(z, scenes[k].Name, a, StatsOf(ms, Median[z])));
            }
        }
        return rows;
    }

    /// <summary>Alle Ruckler einer Zone oder (zone = -1) der ganzen Reise, in zeitlicher Folge.</summary>
    public List<TourStutter> Stutters(int zone = -1)
    {
        var list = new List<TourStutter>();
        for (int z = 0; z < Zones.Count; z++)
        {
            if (zone >= 0 && z != zone) continue;
            for (int i = ZoneStart[z]; i < ZoneStart[z + 1]; i++)
                if (IsStutter(All[i], Median[z]))
                    list.Add(new TourStutter(i, z, SceneOf(i), Time[i], ZoneTime(i), All[i], Median[z] > 0 ? All[i] / Median[z] : 0));
        }
        return list;
    }

    /// <summary>
    /// Tiefste Stellen einer Zone: 2-Sekunden-Fenster mit der niedrigsten Bildrate, mindestens 6 s auseinander, nur echte Einbrüche
    /// (mindestens 1 % unter dem Schnitt). Fenster ab jeder ganzen Sekunde und zusätzlich bündig am Ende, sonst bliebe der Rest ungeprüft.
    /// </summary>
    public static List<(double Start, double Fps, double Drop)> Dips(IReadOnlyList<double> ms, double seconds, double avgFps, int count = 2)
    {
        var t = new double[ms.Count];
        double acc = 0;
        for (int i = 0; i < ms.Count; i++)
        {
            t[i] = acc / 1000;
            acc += ms[i];
        }
        var starts = new List<double>();
        for (int w = 0; w + 2 <= seconds; w++) starts.Add(w);
        if (seconds >= 2 && (starts.Count == 0 || starts[^1] < seconds - 2)) starts.Add(seconds - 2);
        var windows = new List<(double Start, double Fps)>();
        for (int k = 0, a = 0, b = 0; k < starts.Count; k++)
        {
            double s = starts[k];
            while (a < t.Length && t[a] < s) a++;
            while (b < t.Length && t[b] < s + 2) b++;
            if (b > a) windows.Add((s, (b - a) / 2.0));
        }
        var found = new List<(double Start, double Fps, double Drop)>();
        if (avgFps <= 0) return found;
        foreach (var w in windows.OrderBy(x => x.Fps))
        {
            double drop = (1 - w.Fps / avgFps) * 100;
            if (drop < 1 || found.Count == count) break;
            if (found.Any(f => Math.Abs(f.Start - w.Start) < 6)) continue;
            found.Add((w.Start, w.Fps, drop));
        }
        return found;
    }

    /// <summary>Fachbreite der Verteilung: <paramref name="bins"/> Fächer bis etwa zum 1,5-fachen von P99, in Viertel-Millisekunden.
    /// Fest 2 ms passten weder zu 12 noch zu 250 Bildern/s.</summary>
    public static double BinFor(double p99Ms, int bins) => Math.Max(0.25, Math.Ceiling(p99Ms * 1.5 / bins * 4) / 4);

    /// <summary>Obere Grenze des Verlaufs: nach den üblichen Bildzeiten (99,5 %), nicht nach dem größten Ruckler, in 5-ms-Schritten.
    /// Ausreißer stoßen oben an und sind markiert.</summary>
    public static double ScaleMs(IReadOnlyList<double> ms, double floor)
    {
        if (ms.Count == 0) return floor;
        var sorted = ms.OrderBy(x => x).ToArray();
        return Math.Max(floor, Math.Ceiling(sorted[(int)Math.Min(sorted.Length - 1, sorted.Length * 0.995)] * 1.45 / 5) * 5);
    }

    /// <summary>Häufigkeit der Bildzeiten in Stufen von binMs; das letzte Fach nimmt alles darüber auf.</summary>
    public int[] Histogram(int zone, double binMs, int bins)
    {
        var h = new int[bins];
        IEnumerable<double> ms = zone >= 0 ? Zones[zone].Ms : All;
        foreach (var v in ms) h[Math.Clamp((int)(v / binMs), 0, bins - 1)]++;
        return h;
    }

    // ------------------------------------------------------------------ Export

    /// <summary>
    /// Jedes Bild eine Zeile. Zahlen und Trennzeichen nach den Regionseinstellungen von Windows (nicht nach der Sprache der App),
    /// denn danach öffnet Excel die Datei; Überschriften in der Sprache der App.
    /// </summary>
    public string ToCsv() => ToCsv(L.Region);

    public string ToCsv(CultureInfo c)
    {
        string sep = c.TextInfo.ListSeparator is { Length: > 0 } ls && ls != c.NumberFormat.NumberDecimalSeparator ? ls : c.NumberFormat.NumberDecimalSeparator == "," ? ";" : ",";
        string F(double v, string f) => v.ToString(f, c);
        string Q(string s) => s.Contains(sep) || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendJoin(sep, L.T("Bild", "Frame"), L.T("Zeit (s)", "Time (s)"), "Zone", L.T("Zeit in der Zone (s)", "Time in zone (s)"),
            L.T("Szene", "Scene"), L.T("Bildzeit (ms)", "Frame time (ms)"), "FPS", L.T("Ruckler", "Stutter")).AppendLine();
        for (int i = 0; i < All.Length; i++)
        {
            int z = ZoneOf(i);
            sb.AppendJoin(sep, (i + 1).ToString(CultureInfo.InvariantCulture), F(Time[i], "0.000"), Q(Zones[z].Name), F(ZoneTime(i), "0.000"),
                Q(SceneOf(i)), F(All[i], "0.000"), F(All[i] > 0 ? 1000 / All[i] : 0, "0.0"), IsStutter(All[i], Median[z]) ? "1" : "0").AppendLine();
        }
        return sb.ToString();
    }

    private static string H(string s) => WebUtility.HtmlEncode(s);

    /// <summary>Text als JSON-Zeichenkette für das Skript der Seite; &lt;, &gt;, &amp; und ' werden maskiert, damit nichts aus dem Skript ausbricht.</summary>
    private static string J(string s) => "\"" + JsonEncodedText.Encode(s) + "\"";

    public static string Fps(double v) => v <= 0 ? "–" : Fmt.N0(v);

    public static string Ms(double v) => v <= 0 ? "–" : Fmt.N1(v) + " ms";

    /// <summary>Zeit als m:ss, für Bericht, Kurve und Übersicht.</summary>
    public static string Clock(double s) => $"{(int)(s / 60)}:{(int)(s % 60):00}";

    /// <summary>Eigenständige HTML-Seite im Stil der App: Kennzahlen, Verlauf mit Positionslinie, Zonen, Szenen, Verteilung und alle Ruckler.</summary>
    public string ToHtml()
    {
        var inv = CultureInfo.InvariantCulture;
        var all = Stats(-1);
        var sb = new StringBuilder();
        string lang = L.German ? "de" : "en";
        sb.Append($"<!DOCTYPE html><html lang=\"{lang}\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.Append($"<title>{H(L.T("Gimbo Bench · Weltenreise", "Gimbo Bench · World tour"))} {H(When.ToString("yyyy-MM-dd HH:mm", inv))}</title><style>");
        sb.Append("""
            :root{color-scheme:dark;--bg:#07080c;--card:#12151e;--inset:#0c0e14;--line:#1f2433;--t1:#f2f4f8;--t2:#aeb5c6;--t3:#717a92;--accent:#8b5cf6;--warn:#f5b83d;--err:#f87171}
            *{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--t1);font:14px/1.5 "Segoe UI Variable Text","Segoe UI",system-ui,sans-serif}
            main{max-width:1480px;margin:0 auto;padding:32px 24px 48px}h1{font-size:26px;margin:0 0 4px;font-weight:600}h2{font-size:12px;letter-spacing:.08em;text-transform:uppercase;color:var(--t3);margin:28px 0 10px;font-weight:600}
            .sub{color:var(--t2)}.muted{color:var(--t3);font-size:12.5px}.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:20px}
            .kpis{display:grid;grid-template-columns:repeat(auto-fit,minmax(130px,1fr));gap:12px;margin-top:18px}.kpi{background:var(--inset);border:1px solid var(--line);border-radius:10px;padding:12px 14px}
            .kpi b{display:block;font:600 26px/1.2 Bahnschrift,"Segoe UI",sans-serif}.kpi span{font-size:11px;letter-spacing:.06em;text-transform:uppercase;color:var(--t3)}
            .total b{color:var(--accent);font-size:34px}.chart{position:relative;background:var(--inset);border:1px solid var(--line);border-radius:10px;padding:10px 12px;margin-top:18px}
            svg{display:block;width:100%}#tip{position:absolute;pointer-events:none;display:none;background:#1a1e2a;border:1px solid #2c3346;border-radius:8px;padding:8px 10px;font-size:12.5px;line-height:1.55;min-width:200px;box-shadow:0 8px 24px #0008}
            table{width:100%;border-collapse:collapse;font-size:13px}th{text-align:left;font-weight:600;color:var(--t3);font-size:11px;letter-spacing:.06em;text-transform:uppercase;padding:6px 8px;border-bottom:1px solid var(--line)}
            td{padding:7px 8px;border-bottom:1px solid var(--line)}td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}.dot{display:inline-block;width:8px;height:8px;border-radius:4px;margin-right:8px}
            .grid2{display:grid;grid-template-columns:minmax(0,1.4fr) minmax(0,1fr);gap:16px}@media(max-width:900px){.grid2{grid-template-columns:1fr}}.warn{color:var(--warn)}.err{color:var(--err)}
            dl{display:grid;grid-template-columns:max-content 1fr;gap:4px 16px;margin:0;font-size:13px}dt{color:var(--t3)}dd{margin:0}
            """);
        sb.Append("</style></head><body><main>");

        // Kopf
        sb.Append($"<div class=\"muted\">GIMBO BENCH · {H(L.T("BERICHT DER WELTENREISE", "WORLD TOUR REPORT"))}</div>");
        sb.Append($"<h1>{H(Settings)}</h1><div class=\"sub\">{H(Fmt.DayTime(When))}");
        if (System.Length > 0) sb.Append($" · {H(System)}");
        sb.Append("</div>");

        // Kennzahlen
        sb.Append("<div class=\"kpis\">");
        void Kpi(string cap, string val, string cls = "") => sb.Append($"<div class=\"kpi {cls}\"><span>{H(cap)}</span><b>{H(val)}</b></div>");
        Kpi(L.T("Punkte gesamt", "Total points"), Fmt.Score(Total), "total");
        Kpi(L.T("FPS im Schnitt", "Avg FPS"), Fps(all.AvgFps));
        Kpi(L.T("1 % tief", "1% low"), Fps(all.Low1Fps));
        Kpi(L.T("0,1 % tief", "0.1% low"), Fps(all.Low01Fps));
        Kpi(L.T("Bildzeit P99", "Frame time P99"), Ms(all.P99Ms));
        Kpi(L.T("Ruckler", "Stutters"), Fmt.N0(all.Stutters));
        Kpi(L.T("Dauer", "Duration"), Clock(all.Seconds));
        Kpi(L.T("Bilder", "Frames"), Fmt.N0(all.Frames));
        sb.Append("</div>");

        // Verlauf: je Spalte Schnitt und Spitze, Daten für die Positionslinie
        const int Cols = 1200;
        const double W = 1200, Hh = 240, Top = 26, Bottom = 232;
        int n = All.Length;
        double max = ScaleMs(All, 30);
        double Y(double ms) => Bottom - Math.Min(1, ms / max) * (Bottom - Top);
        var cols = new List<string>();
        var svg = new StringBuilder();
        svg.Append($"<svg viewBox=\"0 0 {W.ToString(inv)} {Hh.ToString(inv)}\" id=\"chart\">");
        foreach (var (ms, label) in new[] { (1000 / 60.0, "60 FPS"), (1000 / 30.0, "30 FPS") })
            if (ms <= max)
                svg.Append($"<line x1=\"0\" x2=\"{W.ToString(inv)}\" y1=\"{Y(ms).ToString("0.#", inv)}\" y2=\"{Y(ms).ToString("0.#", inv)}\" stroke=\"#ffffff1c\"/><text x=\"{(W - 6).ToString(inv)}\" y=\"{(Y(ms) - 4).ToString("0.#", inv)}\" fill=\"#ffffff80\" font-size=\"11\" text-anchor=\"end\">{label}</text>");
        if (n > 1)
        {
            for (int z = 0; z < Zones.Count; z++)
            {
                int c0 = (int)Math.Floor((double)ZoneStart[z] / n * Cols), c1 = (int)Math.Ceiling((double)ZoneStart[z + 1] / n * Cols);
                var line = new StringBuilder();
                var area = new StringBuilder();
                var ups = new List<string>();
                if (ZoneStart[z] == ZoneStart[z + 1]) continue; // Zone ohne Bilder
                for (int col = c0; col < c1; col++)
                {
                    int i0 = Math.Clamp((int)((double)col / Cols * n), ZoneStart[z], ZoneStart[z + 1] - 1);
                    int i1 = Math.Clamp((int)((double)(col + 1) / Cols * n) - 1, i0, ZoneStart[z + 1] - 1);
                    if (i0 > i1 || i0 < ZoneStart[z]) continue;
                    double sum = 0, hi = 0;
                    for (int i = i0; i <= i1; i++)
                    {
                        sum += All[i];
                        hi = Math.Max(hi, All[i]);
                    }
                    double avg = sum / (i1 - i0 + 1), x = col + 0.5;
                    line.Append(line.Length == 0 ? "M" : "L").Append(x.ToString("0.#", inv)).Append(' ').Append(Y(avg).ToString("0.#", inv));
                    if (area.Length == 0) area.Append("M").Append(x.ToString("0.#", inv)).Append(' ').Append(Bottom.ToString(inv));
                    ups.Add($"L{x.ToString("0.#", inv)} {Y(hi).ToString("0.#", inv)}");
                    cols.Add(string.Create(inv, $"{{\"t\":{Time[i0]:0.##},\"z\":{z},\"s\":{J(SceneOf(i0))},\"zt\":{ZoneTime(i0):0.#},\"a\":{avg:0.##},\"m\":{hi:0.##},\"f\":{i1 - i0 + 1},\"x\":{col}}}"));
                }
                if (line.Length == 0) continue;
                string color = H(Zones[z].Color);
                area.Append(string.Concat(ups)).Append($"L{(c1 - 0.5).ToString("0.#", inv)} {Bottom.ToString(inv)}Z");
                svg.Append($"<path d=\"{area}\" fill=\"{color}\" fill-opacity=\".18\"/><path d=\"{line}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"1.6\" vector-effect=\"non-scaling-stroke\"/>");
                double sx = (double)ZoneStart[z] / n * Cols;
                if (z > 0) svg.Append($"<line x1=\"{sx.ToString("0.#", inv)}\" x2=\"{sx.ToString("0.#", inv)}\" y1=\"{(Top - 6).ToString(inv)}\" y2=\"{Bottom.ToString(inv)}\" stroke=\"#ffffff30\"/>");
                svg.Append($"<text x=\"{(sx + 6).ToString("0.#", inv)}\" y=\"14\" fill=\"{color}\" font-size=\"11\" font-weight=\"600\">{H(Zones[z].Name.ToUpper(L.Culture))}</text>");
            }
            foreach (var s in Stutters())
            {
                double x = (double)s.Frame / n * Cols + 0.5;
                svg.Append($"<circle cx=\"{x.ToString("0.#", inv)}\" cy=\"{Y(s.Ms).ToString("0.#", inv)}\" r=\"3\" fill=\"#f87171\"/>");
            }
        }
        svg.Append("<line id=\"pos\" x1=\"0\" x2=\"0\" y1=\"0\" y2=\"240\" stroke=\"#f2f4f8\" stroke-dasharray=\"3 3\" vector-effect=\"non-scaling-stroke\" visibility=\"hidden\"/></svg>");
        sb.Append($"<div class=\"chart\"><div class=\"muted\" style=\"margin-bottom:6px\">{H(L.T("Bildzeit in ms, Linie = Schnitt, Fläche = Spitzen, rote Punkte = Ruckler. Unten ist besser. Maus darüber für Details.", "Frame time in ms, line = average, area = peaks, red dots = stutters. Lower is better. Hover for details."))}</div>");
        sb.Append(svg).Append("<div id=\"tip\"></div></div>");

        // Zonen
        sb.Append($"<h2>{H(L.T("Jede Zone", "Every zone"))}</h2><div class=\"card\"><table><tr><th>Zone</th><th class=\"n\">{H(L.T("Punkte", "Points"))}</th><th class=\"n\">FPS</th><th class=\"n\">{H(L.T("1 % tief", "1% low"))}</th><th class=\"n\">{H(L.T("0,1 % tief", "0.1% low"))}</th><th class=\"n\">P50</th><th class=\"n\">P99</th><th class=\"n\">Max</th><th class=\"n\">{H(L.T("Ruckler", "Stutters"))}</th><th class=\"n\">{H(L.T("Dauer", "Duration"))}</th></tr>");
        for (int z = 0; z < Zones.Count; z++)
        {
            var st = Stats(z);
            sb.Append($"<tr><td><span class=\"dot\" style=\"background:{H(Zones[z].Color)}\"></span>{H(Zones[z].Name)}</td><td class=\"n\">{Fmt.Score(Zones[z].Score)}</td><td class=\"n\">{Fps(st.AvgFps)}</td><td class=\"n\">{Fps(st.Low1Fps)}</td><td class=\"n\">{Fps(st.Low01Fps)}</td><td class=\"n\">{Ms(st.P50Ms)}</td><td class=\"n\">{Ms(st.P99Ms)}</td><td class=\"n\">{Ms(st.MaxMs)}</td><td class=\"n{(st.Stutters > 0 ? " warn" : "")}\">{Fmt.N0(st.Stutters)}</td><td class=\"n\">{Clock(st.Seconds)}</td></tr>");
        }
        sb.Append("</table></div>");

        // Szenen und Verteilung
        sb.Append($"<div class=\"grid2\"><div><h2>{H(L.T("Jede Szene", "Every scene"))}</h2><div class=\"card\"><table><tr><th>Zone · {H(L.T("Szene", "Scene"))}</th><th class=\"n\">{H(L.T("ab", "from"))}</th><th class=\"n\">FPS</th><th class=\"n\">{H(L.T("1 % tief", "1% low"))}</th><th class=\"n\">P99</th><th class=\"n\">Max</th><th class=\"n\">{H(L.T("Ruckler", "Stutters"))}</th></tr>");
        foreach (var r in Scenes())
            sb.Append($"<tr><td><span class=\"dot\" style=\"background:{H(Zones[r.Zone].Color)}\"></span>{H(Zones[r.Zone].Name)} · {H(r.Scene)}</td><td class=\"n\">{Clock(r.Start)}</td><td class=\"n\">{Fps(r.Stats.AvgFps)}</td><td class=\"n\">{Fps(r.Stats.Low1Fps)}</td><td class=\"n\">{Ms(r.Stats.P99Ms)}</td><td class=\"n\">{Ms(r.Stats.MaxMs)}</td><td class=\"n{(r.Stats.Stutters > 0 ? " warn" : "")}\">{Fmt.N0(r.Stats.Stutters)}</td></tr>");
        sb.Append("</table></div></div>");

        const int Bins = 30;
        double Bin = BinFor(all.P99Ms, Bins);
        string BinMs(double v) => v.ToString("0.##", L.Culture);
        var hist = Histogram(-1, Bin, Bins);
        int hmax = Math.Max(1, hist.Max());
        sb.Append($"<div><h2>{H(L.T("Verteilung der Bildzeiten", "Frame time distribution"))}</h2><div class=\"card\"><svg viewBox=\"0 0 300 130\" style=\"height:170px\">");
        for (int b = 0; b < Bins; b++)
        {
            double hgt = (double)hist[b] / hmax * 100;
            sb.Append($"<rect x=\"{(b * 10 + 1).ToString(inv)}\" y=\"{(110 - hgt).ToString("0.#", inv)}\" width=\"8\" height=\"{hgt.ToString("0.#", inv)}\" rx=\"1.5\" fill=\"#8b5cf6\"><title>{BinMs(b * Bin)}–{(b == Bins - 1 ? "∞" : BinMs((b + 1) * Bin))} ms: {Fmt.N0(hist[b])} {H(L.T("Bilder", "frames"))}</title></rect>");
        }
        sb.Append($"<text x=\"0\" y=\"126\" fill=\"#717a92\" font-size=\"10\">0 ms</text><text x=\"150\" y=\"126\" fill=\"#717a92\" font-size=\"10\" text-anchor=\"middle\">{BinMs(Bins * Bin / 2)} ms</text><text x=\"300\" y=\"126\" fill=\"#717a92\" font-size=\"10\" text-anchor=\"end\">≥ {BinMs((Bins - 1) * Bin)} ms</text></svg>");
        sb.Append($"<dl style=\"margin-top:10px\"><dt>P50</dt><dd>{Ms(all.P50Ms)}</dd><dt>P90</dt><dd>{Ms(all.P90Ms)}</dd><dt>P99</dt><dd>{Ms(all.P99Ms)}</dd><dt>Max</dt><dd>{Ms(all.MaxMs)}</dd></dl></div></div></div>");

        // Ruckler
        var stutters = Stutters();
        sb.Append($"<h2>{H(L.T("Alle Ruckler", "All stutters"))} ({Fmt.N0(stutters.Count)})</h2><div class=\"card\">");
        if (stutters.Count == 0) sb.Append($"<div class=\"sub\">{H(L.T("Keine Ruckler. Sehr gut.", "No stutters. Very good."))}</div>");
        else
        {
            sb.Append($"<table><tr><th class=\"n\">{H(L.T("Zeit", "Time"))}</th><th>Zone · {H(L.T("Szene", "Scene"))}</th><th class=\"n\">{H(L.T("in der Zone", "in zone"))}</th><th class=\"n\">{H(L.T("Bildzeit", "Frame time"))}</th><th class=\"n\">{H(L.T("üblich", "usual"))}</th><th class=\"n\">{H(L.T("Faktor", "Factor"))}</th></tr>");
            foreach (var s in stutters)
                sb.Append($"<tr><td class=\"n\">{Clock(s.Time)}</td><td><span class=\"dot\" style=\"background:{H(Zones[s.Zone].Color)}\"></span>{H(Zones[s.Zone].Name)} · {H(s.Scene)}</td><td class=\"n\">{Fmt.N1(s.ZoneTime)} s</td><td class=\"n err\">{Ms(s.Ms)}</td><td class=\"n\">{Ms(Median[s.Zone])}</td><td class=\"n\">{Fmt.N1(s.Factor)} ×</td></tr>");
            sb.Append("</table>");
        }
        sb.Append("</div>");

        // Begriffe
        sb.Append($"<h2>{H(L.T("Begriffe", "Terms"))}</h2><div class=\"card\"><dl>");
        foreach (var (t, d) in new[]
        {
            (L.T("FPS im Schnitt", "Avg FPS"), L.T("Bilder pro Sekunde über den ganzen Abschnitt. Mehr ist besser.", "Frames per second over the whole section. Higher is better.")),
            (L.T("1 % / 0,1 % tief", "1% / 0.1% low"), L.T("Bildrate der langsamsten 1 % bzw. 0,1 % der Bilder (ihr Schnitt). Je näher am Schnitt, desto ruhiger.", "Frame rate of the slowest 1% or 0.1% of frames (their average). The closer to the average, the smoother.")),
            ("P50 / P90 / P99", L.T("So lange brauchen 50, 90 bzw. 99 % der Bilder höchstens. Weniger ist besser.", "50, 90 or 99% of frames take at most this long. Lower is better.")),
            (L.T("Ruckler", "Stutter"), L.T("Ein Bild, das mehr als 2,5-mal so lang braucht wie üblich in seiner Zone und über 20 ms. Man spürt es als kurzes Hängen.", "A frame that takes more than 2.5 times as long as usual in its zone and over 20 ms. You feel it as a short hitch.")),
            (L.T("Punkte", "Points"), L.T("10 000 = so schnell wie der Referenz-PC, 20 000 = doppelt so schnell. Nur in der Referenzeinstellung.", "10,000 = as fast as the reference PC, 20,000 = twice as fast. Only in the reference settings.")),
        })
            sb.Append($"<dt>{H(t)}</dt><dd>{H(d)}</dd>");
        sb.Append("</dl></div>");
        sb.Append($"<p class=\"muted\" style=\"margin-top:24px\">{H(L.T("Erstellt mit Gimbo Bench", "Created with Gimbo Bench"))}{(Version.Length > 0 ? " " + H(Version) : "")}</p></main>");

        // Positionslinie und Detailkarte
        string zonesJson = "[" + string.Join(",", Zones.Select(z => $"{{\"n\":{J(z.Name)},\"c\":{J(z.Color)}}}")) + "]";
        string colsJson = "[" + string.Join(",", cols) + "]";
        string tz = J(L.T("in der Zone", "in zone"));
        string tf = J(L.T("Bilder", "frames"));
        string tp = J(L.T("Spitze", "peak"));
        string dec = J(L.Culture.NumberFormat.NumberDecimalSeparator);
        sb.Append($$"""
            <script>
            const Z={{zonesJson}},C={{colsJson}},svg=document.getElementById('chart'),tip=document.getElementById('tip'),pos=document.getElementById('pos');
            const f=(v,d)=>v.toFixed(d).replace('.',{{dec}}),clk=s=>Math.floor(s/60)+':'+String(Math.floor(s%60)).padStart(2,'0');
            const esc=s=>s.replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            svg.addEventListener('mousemove',e=>{const b=svg.getBoundingClientRect(),x=(e.clientX-b.left)/b.width*1200;let best=null;
            for(const c of C){if(best===null||Math.abs(c.x+.5-x)<Math.abs(best.x+.5-x))best=c}if(!best)return;const z=Z[best.z];
            pos.setAttribute('x1',best.x+.5);pos.setAttribute('x2',best.x+.5);pos.setAttribute('visibility','visible');
            tip.innerHTML='<div style="font-weight:600;color:'+z.c+'">'+esc(z.n)+(best.s?' · '+esc(best.s):'')+'</div><div>'+clk(best.t)+' · '+f(best.zt,1)+' s '+{{tz}}+'</div><div>Ø '+f(best.a,1)+' ms · '+f(1000/best.a,0)+' FPS</div><div style="color:#aeb5c6">'+{{tp}}+' '+f(best.m,1)+' ms · '+best.f+' '+{{tf}}+'</div>';
            tip.style.display='block';const px=e.clientX-b.left;tip.style.left=Math.min(px+14,b.width-tip.offsetWidth)+'px';tip.style.top='34px'});
            svg.addEventListener('mouseleave',()=>{tip.style.display='none';pos.setAttribute('visibility','hidden')});
            </script></body></html>
            """);
        return sb.ToString();
    }
}
