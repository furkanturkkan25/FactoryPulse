namespace FactoryPulse.Web.Services;

// Mirrors of the API DTOs (JSON is case-insensitive by default in HttpClient).
public sealed record MachineDto(int Id, string Code, string Name, bool IsActive, int TagCount);
public sealed record ReadingDto(string TagName, string DisplayName, string Unit, double Value, DateTime Timestamp);
public sealed record AlarmDto(int Id, string TagName, string Severity, string Message, double Value,
    DateTime TriggeredAt, DateTime? ResolvedAt, DateTime? AcknowledgedAt, string? AcknowledgedBy, bool IsActive);
public sealed record WorkOrderDto(int Id, string ProductCode, string ProductName, string MachineCode,
    int TargetQty, int ProducedQty, int RejectQty, string Status,
    DateTime? StartTime, DateTime? EndTime, DateTime CreatedAt);
public sealed record StatsDto(int Machines, int TotalReadings, int TotalAlarms, int ActiveAlarms,
    int CriticalActive, int RunningWorkOrders, LatestDto Latest);
public sealed record LatestDto(double? Temperature, double? Pressure, double? Speed, double? BottleCount, double? RejectCount);

public sealed record LoginResponse(string Token, string Username, string Role, DateTime ExpiresAt);

// Phase 4 report models
public sealed record OeeReportDto(string MachineCode, DateTime From, DateTime To,
    double PlannedSeconds, double RunSeconds, double FaultSeconds, double StoppedSeconds,
    double Availability, double Performance, double Quality, double Oee,
    int TotalCount, int RejectCount, int GoodCount, double IdealCycleTimeSeconds);
public sealed record ParetoItemDto(string Reason, string Source, double DurationMinutes, int EventCount, double Percentage);
public sealed record DowntimeDto(int Id, string MachineCode, string Reason, DateTime StartTime, DateTime? EndTime, bool IsActive);
public sealed record DailyReportDto(DateTime Date, int Produced, int Rejects, double QualityPercent,
    int Readings, int Alarms, int CriticalAlarms, double RunMinutes, double FaultMinutes,
    double AvgTemperature, double AvgPressure, double AvgSpeed);

// SignalR payload (matches FactoryPulse.Api.Hubs.LiveUpdate)
public sealed record LiveUpdate(DateTime Timestamp, string Status,
    Dictionary<string, double> Values, int ActiveAlarms, int CriticalAlarms, List<LiveAlarm> Alarms);
public sealed record LiveAlarm(int Id, string TagName, string Severity, string Message, DateTime TriggeredAt);
