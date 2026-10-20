using FactoryPulse.Core.Abstractions;
using FactoryPulse.Core.Models;
using FactoryPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Infrastructure.Sinks;

/// <summary>
/// Phase 2 sink: writes readings and alarms to SQL (SQLite locally, SQL Server
/// in production — only the EF provider changes).
/// Owns one DbContext for the collector's lifetime; the collector is
/// single-threaded, so no concurrency handling is needed here.
/// </summary>
public sealed class EfReadingSink(FactoryPulseDbContext db) : IReadingSink, IAsyncDisposable
{
    private Dictionary<string, int>? _tagIds;

    public async Task WriteReadingsAsync(IReadOnlyList<TagReading> readings, CancellationToken cancellationToken = default)
    {
        var tagIds = await GetTagIdsAsync(cancellationToken);

        foreach (var reading in readings)
        {
            if (!tagIds.TryGetValue(reading.TagName, out var tagId))
            {
                continue; // Tag not seeded — skip instead of crashing the loop.
            }

            db.SensorReadings.Add(new SensorReadingEntity
            {
                TagId = tagId,
                Value = reading.Value,
                Timestamp = reading.Timestamp.LocalDateTime,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task WriteAlarmAsync(Alarm alarm, CancellationToken cancellationToken = default)
    {
        var tagIds = await GetTagIdsAsync(cancellationToken);
        if (!tagIds.TryGetValue(alarm.TagName, out var tagId))
        {
            return;
        }

        db.Alarms.Add(new AlarmEntity
        {
            TagId = tagId,
            Severity = alarm.Severity.ToString(),
            Message = alarm.Message,
            Value = alarm.Value,
            TriggeredAt = alarm.Timestamp.LocalDateTime,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ResolveAlarmAsync(string tagName, CancellationToken cancellationToken = default)
    {
        var tagIds = await GetTagIdsAsync(cancellationToken);
        if (!tagIds.TryGetValue(tagName, out var tagId))
        {
            return;
        }

        var active = await db.Alarms
            .Where(a => a.TagId == tagId && a.ResolvedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var alarm in active)
        {
            alarm.ResolvedAt = DateTime.Now;
        }

        if (active.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public ValueTask DisposeAsync() => db.DisposeAsync();

    private async Task<Dictionary<string, int>> GetTagIdsAsync(CancellationToken cancellationToken)
    {
        return _tagIds ??= await db.Tags
            .ToDictionaryAsync(t => t.TagName, t => t.Id, cancellationToken);
    }
}
