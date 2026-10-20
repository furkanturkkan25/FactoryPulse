using FactoryPulse.Core.Abstractions;
using FactoryPulse.Core.Models;

namespace FactoryPulse.Simulator.Simulation;

/// <summary>
/// Simulates a filling line on a repeating 60-second scenario so alarms can be
/// demonstrated on demand (no waiting for a random fault):
///
///   0–20s  Normal production
///  20–35s  Tank overheats  -> temperature warning, then critical
///  35–45s  Motor fault     -> line stops, pressure collapses
///  45–60s  Recovery        -> values return to normal
///
/// Implements <see cref="ITagReader"/> exactly like a future OPC UA reader will.
/// </summary>
public sealed class FillingLineSimulator : ITagReader
{
    private readonly DateTimeOffset _startedAt = DateTimeOffset.Now;
    private double _bottleCount;
    private double _rejectCount;

    public string SourceName => "Filling Line Simulator (LINE01)";

    public IReadOnlyList<TagDefinition> Tags { get; } =
    [
        new("LINE01.Temperature", "Tank Sıcaklığı", "°C", WarningHigh: 80, CriticalHigh: 90),
        new("LINE01.Pressure", "Hat Basıncı", "bar", WarningLow: 2.5, CriticalLow: 2.0, WarningHigh: 7.5, CriticalHigh: 8.0),
        new("LINE01.Speed", "Hat Hızı", "adet/dk"),
        new("LINE01.BottleCount", "Üretilen Şişe", "adet"),
        new("LINE01.RejectCount", "Fire Şişe", "adet"),
        new("LINE01.MotorStatus", "Motor Durumu", "", WarningLow: null, CriticalLow: null),
        new("LINE01.Vibration", "Motor Titreşimi", "mm/s", WarningHigh: 7, CriticalHigh: 10),
    ];

    public Task<IReadOnlyList<TagReading>> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.Now;
        var t = (now - _startedAt).TotalSeconds % 60d;
        var noise = (Random.Shared.NextDouble() - 0.5);

        double temperature, pressure, speed, vibration;
        MachineStatus motor;

        if (t < 20) // Normal
        {
            motor = MachineStatus.Running;
            temperature = 68 + Math.Sin(t / 3d) * 2 + noise;
            pressure = 5.2 + noise * 0.3;
            speed = 118 + noise * 6;
            vibration = 3.4 + noise * 0.6;
        }
        else if (t < 35) // Overheating: 72 -> 94 °C
        {
            motor = MachineStatus.Running;
            var progress = (t - 20) / 15d;
            temperature = 72 + progress * 22 + noise;
            pressure = 5.4 + progress * 0.8 + noise * 0.3;
            speed = 116 + noise * 6;
            vibration = 4 + progress * 3.5 + noise * 0.6;
        }
        else if (t < 45) // Fault: motor tripped
        {
            motor = MachineStatus.Fault;
            var progress = (t - 35) / 10d;
            temperature = 94 - progress * 14 + noise;
            pressure = Math.Max(0.6, 5.8 - progress * 5 + noise * 0.2);
            speed = 0;
            vibration = 0;
        }
        else // Recovery
        {
            motor = MachineStatus.Running;
            var progress = (t - 45) / 15d;
            temperature = 80 - progress * 12 + noise;
            pressure = 1 + progress * 4.2 + noise * 0.3;
            speed = 60 + progress * 58 + noise * 6;
            vibration = 3 + noise * 0.6;
        }

        if (motor == MachineStatus.Running && speed > 0)
        {
            // One read = roughly one second of production.
            var produced = speed / 60d;
            _bottleCount += produced;
            if (Random.Shared.NextDouble() < 0.02)
            {
                _rejectCount += 1;
            }
        }

        IReadOnlyList<TagReading> readings =
        [
            new("LINE01.Temperature", Math.Round(temperature, 1), now),
            new("LINE01.Pressure", Math.Round(pressure, 2), now),
            new("LINE01.Speed", Math.Round(speed, 0), now),
            new("LINE01.BottleCount", Math.Floor(_bottleCount), now),
            new("LINE01.RejectCount", _rejectCount, now),
            new("LINE01.MotorStatus", (double)motor, now),
            new("LINE01.Vibration", Math.Round(vibration, 1), now),
        ];

        return Task.FromResult(readings);
    }
}
