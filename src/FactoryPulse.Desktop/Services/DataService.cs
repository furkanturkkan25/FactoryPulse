using FactoryPulse.Core.Services;
using FactoryPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Desktop.Services;

public sealed record AlarmRow(int Id, string Message, string Severity, DateTime TriggeredAt, DateTime? ResolvedAt, string? AcknowledgedBy)
{
    public bool IsActive => ResolvedAt is null;
}

public sealed record ReportData(double Oee, double Availability, double Performance, double Quality,
    int ProducedToday, int RejectsToday, int ActiveAlarms, long TotalReadings);

/// <summary>Ekranların veritabanından okuduğu rapor/alarm sorguları (her çağrıda taze context).</summary>
public sealed class DataService(string databasePath)
{
    private FactoryPulseDbContext CreateDb() =>
        DbContextFactory.Create("Sqlite", $"Data Source={databasePath}");

    public async Task<List<AlarmRow>> GetAlarmsAsync(int limit = 30)
    {
        await using var db = CreateDb();
        return await db.Alarms.AsNoTracking()
            .OrderByDescending(a => a.TriggeredAt)
            .Take(limit)
            .Select(a => new AlarmRow(a.Id, a.Message, a.Severity, a.TriggeredAt, a.ResolvedAt, a.AcknowledgedBy))
            .ToListAsync();
    }

    public async Task AcknowledgeAsync(int alarmId, string by)
    {
        await using var db = CreateDb();
        var alarm = await db.Alarms.FirstOrDefaultAsync(a => a.Id == alarmId);
        if (alarm is not null && alarm.AcknowledgedAt is null)
        {
            alarm.AcknowledgedAt = DateTime.Now;
            alarm.AcknowledgedBy = by;
            await db.SaveChangesAsync();
        }
    }

    public async Task<ReportData?> GetReportAsync()
    {
        await using var db = CreateDb();
        var latest = await db.SensorReadings.MaxAsync(r => (DateTime?)r.Timestamp);
        if (latest is null)
        {
            return null;
        }

        // OEE penceresi: son 4 saat (veri daha eskiyse son kaydın günü kullanılır).
        var to = latest.Value;
        var from = to.AddHours(-4);
        var dayStart = to.Date;

        var motor = await ReadTagAsync(db, "LINE01.MotorStatus", from, to);
        var bottles = await ReadTagAsync(db, "LINE01.BottleCount", from, to);
        var rejects = await ReadTagAsync(db, "LINE01.RejectCount", from, to);
        var dayBottles = await ReadTagAsync(db, "LINE01.BottleCount", dayStart, dayStart.AddDays(1));
        var dayRejects = await ReadTagAsync(db, "LINE01.RejectCount", dayStart, dayStart.AddDays(1));

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Code == "PRD-500ML");
        var idealCycle = product?.IdealCycleTimeSeconds ?? 0.5;

        var runSeconds = motor.Count(v => v == 1);          // ~1 Hz örnekleme: adet ≈ saniye
        var plannedSeconds = Math.Max(1, motor.Count);       // veri olan süre planlı sayılır
        var result = OeeCalculator.Calculate(new OeeInput(
            plannedSeconds, runSeconds, idealCycle,
            Delta(bottles), Delta(rejects)));

        return new ReportData(
            result.Oee, result.Availability, result.Performance, result.Quality,
            Delta(dayBottles), Delta(dayRejects),
            await db.Alarms.CountAsync(a => a.ResolvedAt == null),
            await db.SensorReadings.LongCountAsync());
    }

    private static async Task<List<double>> ReadTagAsync(FactoryPulseDbContext db, string tagName, DateTime from, DateTime to)
    {
        var tag = await db.Tags.AsNoTracking().FirstOrDefaultAsync(t => t.TagName == tagName);
        if (tag is null)
        {
            return [];
        }

        return await db.SensorReadings.AsNoTracking()
            .Where(r => r.TagId == tag.Id && r.Timestamp >= from && r.Timestamp <= to)
            .OrderBy(r => r.Timestamp)
            .Select(r => r.Value)
            .ToListAsync();
    }

    /// <summary>Sayaç sıfırlanmalarını atlayarak toplam artışı toplar (Collector yeniden başlasa bile doğru sayar).</summary>
    private static int Delta(List<double> values)
    {
        var total = 0d;
        for (var i = 1; i < values.Count; i++)
        {
            var diff = values[i] - values[i - 1];
            if (diff > 0)
            {
                total += diff;
            }
        }

        return (int)Math.Round(total);
    }
}
