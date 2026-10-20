using FactoryPulse.Simulator.Simulation;

// Standalone demo: run the simulator on its own and watch raw tag values.
// The Collector project uses the same simulator through ITagReader.
var simulator = new FillingLineSimulator();

Console.WriteLine($"Source: {simulator.SourceName}");
Console.WriteLine("Press Ctrl+C to stop.\n");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

while (!cts.IsCancellationRequested)
{
    var readings = await simulator.ReadAllAsync(cts.Token);
    Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] " +
        string.Join("  ", readings.Select(r => $"{r.TagName.Split('.')[^1]}={r.Value}")));
    await Task.Delay(1000, cts.Token).ConfigureAwait(false);
}
