using FactoryPulse.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Hubs;

/// <summary>
/// Every second: reads the latest tag values + active alarms from the database
/// (written there by the Collector) and pushes them to all connected dashboards.
///
/// Server-side polling of the DB + SignalR push to clients is a common real-world
/// pattern when the data producer (Collector/PLC gateway) is a separate process.
/// </summary>
public sealed class LiveBroadcastService(
    IHubContext<FactoryHub> hub,
    IServiceScopeFactory scopeFactory,
    ILogger<LiveBroadcastService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var update = await BuildUpdateAsync(stoppingToken);
                if (update is not null)
                {
                    await hub.Clients.All.SendAsync("LiveUpdate", update, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Never let one bad tick kill the live feed.
                logger.LogWarning(ex, "Live broadcast tick failed");
            }
        }
    }

    private async Task<LiveUpdate?> BuildUpdateAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FactoryPulseDbContext>();

        var tags = await db.Tags.AsNoTracking().ToListAsync(cancellationToken);
        if (tags.Count == 0)
        {
            return null;
        }

        var values = new Dictionary<string, double>();
        foreach (var tag in tags)
        {
            var latest = await db.SensorReadings.AsNoTracking()
                .Where(r => r.TagId == tag.Id)
                .OrderByDescending(r => r.Timestamp)
                .Select(r => (double?)r.Value)
                .FirstOrDefaultAsync(cancellationToken);
            if (latest is not null)
            {
                values[tag.TagName] = latest.Value;
            }
        }

        if (values.Count == 0)
        {
            return null;
        }

        var activeAlarms = await db.Alarms.AsNoTracking()
            .Include(a => a.Tag)
            .Where(a => a.ResolvedAt == null)
            .OrderByDescending(a => a.TriggeredAt)
            .Take(5)
            .Select(a => new LiveAlarm(a.Id, a.Tag!.TagName, a.Severity, a.Message, a.TriggeredAt))
            .ToListAsync(cancellationToken);

        var critical = activeAlarms.Count(a => a.Severity == "Critical");

        var motor = values.GetValueOrDefault("LINE01.MotorStatus", 0);
        var status = motor switch
        {
            2 => "FAULT",
            1 when critical > 0 => "FAULT",
            1 when activeAlarms.Count > 0 => "WARNING",
            1 => "RUNNING",
            _ => "STOPPED",
        };

        return new LiveUpdate(DateTime.Now, status, values, activeAlarms.Count, critical, activeAlarms);
    }
}
