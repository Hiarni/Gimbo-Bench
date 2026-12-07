using System.Text.Json;
using System.Text.Json.Serialization;
using GimboBench.Core.Bench;
using GimboBench.Core.Settings;

namespace GimboBench.Core.Results;

/// <summary>Alle bisherigen Durchläufe, neueste zuerst, als JSON unter %APPDATA%\Gimbo Bench\results.json.</summary>
public sealed class ResultStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly string _file;
    private readonly object _gate = new();

    public ResultStore(string? file = null)
    {
        _file = file ?? Path.Combine(AppSettings.Folder, "results.json");
        Runs = Load();
    }

    public List<BenchRun> Runs { get; }

    public event Action? Changed;

    private List<BenchRun> Load()
    {
        try
        {
            if (File.Exists(_file)) return JsonSerializer.Deserialize<List<BenchRun>>(File.ReadAllText(_file), Json) ?? [];
        }
        catch
        {
            // kaputte Datei beiseitelegen statt Ergebnisse zu überschreiben
            try { File.Move(_file, _file + ".kaputt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
        }
        return [];
    }

    public void Add(BenchRun run, int keep)
    {
        lock (_gate)
        {
            Runs.Insert(0, run);
            while (Runs.Count > keep) Runs.RemoveAt(Runs.Count - 1);
            Save();
        }
        Changed?.Invoke();
    }

    public void Remove(BenchRun run)
    {
        lock (_gate)
        {
            Runs.Remove(run);
            Save();
        }
        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate)
        {
            Runs.Clear();
            Save();
        }
        Changed?.Invoke();
    }

    /// <summary>Bester bisheriger Wert eines Tests (für „neue Bestleistung“).</summary>
    public double Best(string testId, Guid except) =>
        Runs.Where(r => r.Id != except).SelectMany(r => r.Tests).Where(t => t.Id == testId && t.Ok).Select(t => t.Score).DefaultIfEmpty(0).Max();

    /// <summary>Letzter Wert einer Kategorie vor diesem Lauf (für „besser als letztes Mal“).</summary>
    public double Previous(BenchCategory c, Guid except) =>
        Runs.Where(r => r.Id != except).Select(r => r.CategoryScore(c)).FirstOrDefault(s => s > 0);

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Runs, Json));
            File.Move(tmp, _file, true);
        }
        catch
        {
        }
    }

    public static string Export(BenchRun run) => JsonSerializer.Serialize(run, new JsonSerializerOptions(Json) { WriteIndented = true });
}
