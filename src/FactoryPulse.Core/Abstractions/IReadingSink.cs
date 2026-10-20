using FactoryPulse.Core.Models;

namespace FactoryPulse.Core.Abstractions;

/// <summary>
/// Abstraction over "where readings / alarms go".
/// Implementations: CSV (Phase 1) and EF Core / SQL (Phase 2) — the collector
/// loop does not change when the sink changes.
/// </summary>
public interface IReadingSink
{
    Task WriteReadingsAsync(IReadOnlyList<TagReading> readings, CancellationToken cancellationToken = default);

    Task WriteAlarmAsync(Alarm alarm, CancellationToken cancellationToken = default);

    /// <summary>Mark any active alarm for this tag as resolved (value returned to normal).</summary>
    Task ResolveAlarmAsync(string tagName, CancellationToken cancellationToken = default);
}
