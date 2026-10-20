using System.Globalization;
using FactoryPulse.Core.Abstractions;
using FactoryPulse.Core.Models;

namespace FactoryPulse.Collector.Sinks;

/// <summary>
/// Phase 1 sink: appends readings and alarms to CSV files.
/// Phase 2 replaces this with a SQL Server sink (EF Core) — same interface.
/// </summary>
public sealed class CsvReadingSink : IReadingSink, IAsyncDisposable
{
    private readonly StreamWriter _readingsWriter;
    private readonly StreamWriter _alarmsWriter;

    public CsvReadingSink(string directory)
    {
        Directory.CreateDirectory(directory);

        var readingsPath = Path.Combine(directory, "readings.csv");
        var alarmsPath = Path.Combine(directory, "alarms.csv");

        _readingsWriter = CreateWriter(readingsPath, "Timestamp,TagName,Value");
        _alarmsWriter = CreateWriter(alarmsPath, "Timestamp,TagName,Severity,Value,Message");
    }

    public async Task WriteReadingsAsync(IReadOnlyList<TagReading> readings, CancellationToken cancellationToken = default)
    {
        foreach (var reading in readings)
        {
            await _readingsWriter.WriteLineAsync(
                $"{reading.Timestamp:O},{reading.TagName},{reading.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        await _readingsWriter.FlushAsync(cancellationToken);
    }

    public async Task WriteAlarmAsync(Alarm alarm, CancellationToken cancellationToken = default)
    {
        var message = alarm.Message.Replace(',', ';');
        await _alarmsWriter.WriteLineAsync(
            $"{alarm.Timestamp:O},{alarm.TagName},{alarm.Severity},{alarm.Value.ToString(CultureInfo.InvariantCulture)},{message}");
        await _alarmsWriter.FlushAsync(cancellationToken);
    }

    public Task ResolveAlarmAsync(string tagName, CancellationToken cancellationToken = default)
    {
        // CSV is append-only history; "resolved" is visible in the console and,
        // with the SQL sink, as ResolvedAt. Nothing extra to write here.
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await _readingsWriter.DisposeAsync();
        await _alarmsWriter.DisposeAsync();
    }

    private static StreamWriter CreateWriter(string path, string header)
    {
        var exists = File.Exists(path) && new FileInfo(path).Length > 0;
        var writer = new StreamWriter(path, append: true);
        if (!exists)
        {
            writer.WriteLine(header);
        }

        return writer;
    }
}
