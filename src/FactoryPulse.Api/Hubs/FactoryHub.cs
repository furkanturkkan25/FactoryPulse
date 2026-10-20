using Microsoft.AspNetCore.SignalR;

namespace FactoryPulse.Api.Hubs;

/// <summary>
/// SignalR hub for live factory data. Clients only listen — the server pushes
/// a "LiveUpdate" message every second (see <see cref="LiveBroadcastService"/>).
/// This is how SCADA screens stay live without the browser polling.
/// </summary>
public sealed class FactoryHub : Hub
{
}

/// <summary>Payload pushed to dashboards every second.</summary>
public sealed record LiveUpdate(
    DateTime Timestamp,
    string Status,
    IReadOnlyDictionary<string, double> Values,
    int ActiveAlarms,
    int CriticalAlarms,
    IReadOnlyList<LiveAlarm> Alarms);

public sealed record LiveAlarm(int Id, string TagName, string Severity, string Message, DateTime TriggeredAt);
