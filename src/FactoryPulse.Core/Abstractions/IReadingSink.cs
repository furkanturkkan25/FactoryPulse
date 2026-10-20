using FactoryPulse.Core.Models;

namespace FactoryPulse.Core.Abstractions;

/// <summary>
/// Abstraction over "where readings / alarms go".
/// CSV today; SQL Server (EF Core) in Phase 2 without touching the collector loop.
/// </summary>
public interface IReadingSink
{
    Task WriteReadingsAsync(IReadOnlyList<TagReading> readings, CancellationToken cancellationToken = default);

    Task WriteAlarmAsync(Alarm alarm, CancellationToken cancellationToken = default);
}
