using FactoryPulse.Core.Abstractions;
using FactoryPulse.Core.Models;
using FactoryPulse.Core.Services;
using FactoryPulse.Infrastructure.Data;
using FactoryPulse.Infrastructure.Sinks;
using FactoryPulse.Simulator.Simulation;

namespace FactoryPulse.Desktop.Services;

/// <summary>
/// Gömülü üretim hattı: simülatör + alarm motoru + veritabanı kaydı tek süreçte.
/// Web sürümündeki Collector'ın masaüstü içine gömülmüş hâli — ayrıca API veya
/// Collector çalıştırmak gerekmez. Veriler, web sürümüyle aynı SQLite dosyasına
/// (çözüm kökündeki data/factorypulse.db) yazılır.
/// </summary>
public sealed class EmbeddedEngine
{
    private readonly ITagReader _reader = new FillingLineSimulator();
    private readonly AlarmEvaluator _evaluator = new();
    private readonly Dictionary<string, TagDefinition> _definitions;
    private readonly HashSet<string> _activeAlarms = [];
    private readonly object _lock = new();
    private readonly List<double> _temperatureHistory = [];

    private CancellationTokenSource? _cts;
    private Task? _loop;
    private EfReadingSink? _sink;

    public EmbeddedEngine()
    {
        _definitions = _reader.Tags.ToDictionary(t => t.Name);
        DatabasePath = Path.Combine(FindSolutionRoot(), "data", "factorypulse.db");
    }

    public string DatabasePath { get; }
    public bool IsRunning => _cts is not null;
    public IReadOnlyDictionary<string, double> Latest { get; private set; } = new Dictionary<string, double>();
    public DateTimeOffset? LastUpdate { get; private set; }
    public string? LastError { get; private set; }

    public IReadOnlyList<double> TemperatureHistory
    {
        get { lock (_lock) { return _temperatureHistory.ToList(); } }
    }

    public async Task StartAsync()
    {
        if (IsRunning)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
            var db = DbContextFactory.Create("Sqlite", $"Data Source={DatabasePath}");
            await DatabaseSeeder.SeedAsync(db);
            _sink = new EfReadingSink(db);
            LastError = null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return;
        }

        _cts = new CancellationTokenSource();
        _loop = RunLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        await _cts.CancelAsync();
        try
        {
            if (_loop is not null)
            {
                await _loop;
            }
        }
        catch (OperationCanceledException)
        {
            // Normal kapanış.
        }

        if (_sink is not null)
        {
            await _sink.DisposeAsync();
            _sink = null;
        }

        _cts.Dispose();
        _cts = null;
        _loop = null;
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var readings = await _reader.ReadAllAsync(token);
                if (_sink is not null)
                {
                    await _sink.WriteReadingsAsync(readings, token);
                }

                foreach (var reading in readings)
                {
                    if (!_definitions.TryGetValue(reading.TagName, out var definition))
                    {
                        continue;
                    }

                    var alarm = _evaluator.Evaluate(reading, definition);
                    var key = $"{reading.TagName}:{alarm?.Severity}";

                    if (alarm is not null && _activeAlarms.Add(key))
                    {
                        if (_sink is not null)
                        {
                            await _sink.WriteAlarmAsync(alarm, token);
                        }
                    }
                    else if (alarm is null)
                    {
                        var stale = _activeAlarms
                            .Where(k => k.StartsWith(reading.TagName + ":", StringComparison.Ordinal))
                            .ToList();
                        if (stale.Count > 0)
                        {
                            foreach (var s in stale)
                            {
                                _activeAlarms.Remove(s);
                            }

                            if (_sink is not null)
                            {
                                await _sink.ResolveAlarmAsync(reading.TagName, token);
                            }
                        }
                    }
                }

                var snapshot = readings.ToDictionary(r => r.TagName, r => r.Value);
                lock (_lock)
                {
                    Latest = snapshot;
                    LastUpdate = DateTimeOffset.Now;
                    if (snapshot.TryGetValue("LINE01.Temperature", out var temp))
                    {
                        _temperatureHistory.Add(temp);
                        if (_temperatureHistory.Count > 90)
                        {
                            _temperatureHistory.RemoveAt(0);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }

            try
            {
                await Task.Delay(1000, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Çözüm kökünü (FactoryPulse.slnx) yukarı doğru arar; bulamazsa çalışma dizinini kullanır.</summary>
    private static string FindSolutionRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "FactoryPulse.slnx")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}
