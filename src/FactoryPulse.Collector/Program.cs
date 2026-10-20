using FactoryPulse.Collector.Sinks;
using FactoryPulse.Core.Abstractions;
using FactoryPulse.Core.Models;
using FactoryPulse.Core.Services;
using FactoryPulse.Simulator.Simulation;

// FactoryPulse Collector — Phase 1
// Reads tags every second through ITagReader, evaluates alarms, writes to CSV.
// Usage:
//   dotnet run --project src/FactoryPulse.Collector            (until Ctrl+C)
//   dotnet run --project src/FactoryPulse.Collector -- --seconds 30

var seconds = ParseSeconds(args);

ITagReader reader = new FillingLineSimulator();
var evaluator = new AlarmEvaluator();
var definitions = reader.Tags.ToDictionary(t => t.Name);

var dataDirectory = Path.Combine(Directory.GetCurrentDirectory(), "data");
await using var sink = new CsvReadingSink(dataDirectory);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.WriteLine("=== FactoryPulse Collector ===");
Console.WriteLine($"Source : {reader.SourceName}");
Console.WriteLine($"Tags   : {reader.Tags.Count} | Sink: CSV -> {dataDirectory}");
Console.WriteLine(seconds is null ? "Stop with Ctrl+C.\n" : $"Running for {seconds} seconds.\n");

var activeAlarms = new HashSet<string>();
var startedAt = DateTimeOffset.Now;

try
{
    while (!cts.IsCancellationRequested)
    {
        if (seconds is not null && (DateTimeOffset.Now - startedAt).TotalSeconds >= seconds)
        {
            break;
        }

        var readings = await reader.ReadAllAsync(cts.Token);
        await sink.WriteReadingsAsync(readings, cts.Token);

        foreach (var reading in readings)
        {
            if (!definitions.TryGetValue(reading.TagName, out var definition))
            {
                continue;
            }

            var alarm = evaluator.Evaluate(reading, definition);
            var key = $"{reading.TagName}:{alarm?.Severity}";

            if (alarm is not null && activeAlarms.Add(key))
            {
                await sink.WriteAlarmAsync(alarm, cts.Token);
                var colour = alarm.Severity == AlarmSeverity.Critical ? ConsoleColor.Red : ConsoleColor.Yellow;
                WriteColoured(colour, $"  ALARM [{alarm.Severity}] {alarm.Message}");
            }
            else if (alarm is null)
            {
                // Clear any active alarm for this tag once it returns to normal.
                foreach (var stale in activeAlarms.Where(k => k.StartsWith(reading.TagName + ":", StringComparison.Ordinal)).ToList())
                {
                    activeAlarms.Remove(stale);
                    WriteColoured(ConsoleColor.Green, $"  OK    {definition.DisplayName} normale döndü");
                }
            }
        }

        PrintStatusLine(readings);
        await Task.Delay(1000, cts.Token);
    }
}
catch (OperationCanceledException)
{
    // Ctrl+C — normal shutdown.
}

Console.WriteLine("\nCollector stopped. Data files:");
Console.WriteLine($"  {Path.Combine(dataDirectory, "readings.csv")}");
Console.WriteLine($"  {Path.Combine(dataDirectory, "alarms.csv")}");

static int? ParseSeconds(string[] args)
{
    var index = Array.IndexOf(args, "--seconds");
    return index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var value)
        ? value
        : null;
}

static void PrintStatusLine(IReadOnlyList<TagReading> readings)
{
    double Get(string tag) => readings.First(r => r.TagName == tag).Value;

    var motor = (MachineStatus)Get("LINE01.MotorStatus");
    var status = motor switch
    {
        MachineStatus.Running => "RUNNING",
        MachineStatus.Fault => "FAULT  ",
        _ => "STOPPED",
    };

    Console.WriteLine(
        $"[{DateTimeOffset.Now:HH:mm:ss}] {status} | " +
        $"Temp {Get("LINE01.Temperature"),5:F1} °C | " +
        $"Basınç {Get("LINE01.Pressure"),4:F2} bar | " +
        $"Hız {Get("LINE01.Speed"),3:F0}/dk | " +
        $"Titreşim {Get("LINE01.Vibration"),3:F1} mm/s | " +
        $"Şişe {Get("LINE01.BottleCount"),5:F0} (fire {Get("LINE01.RejectCount"):F0})");
}

static void WriteColoured(ConsoleColor colour, string text)
{
    var previous = Console.ForegroundColor;
    Console.ForegroundColor = colour;
    Console.WriteLine(text);
    Console.ForegroundColor = previous;
}
