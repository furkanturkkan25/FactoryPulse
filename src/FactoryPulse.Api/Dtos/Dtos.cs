namespace FactoryPulse.Api.Dtos;

// Response DTOs — API never exposes EF entities directly.
public sealed record MachineDto(int Id, string Code, string Name, bool IsActive, int TagCount);
public sealed record TagDto(int Id, string TagName, string DisplayName, string Unit,
    double? WarningLow, double? CriticalLow, double? WarningHigh, double? CriticalHigh);
public sealed record ReadingDto(string TagName, string DisplayName, string Unit, double Value, DateTime Timestamp);
public sealed record AlarmDto(int Id, string TagName, string Severity, string Message, double Value,
    DateTime TriggeredAt, DateTime? ResolvedAt, DateTime? AcknowledgedAt, string? AcknowledgedBy, bool IsActive);
public sealed record ProductDto(int Id, string Code, string Name, double IdealCycleTimeSeconds);
public sealed record WorkOrderDto(int Id, string ProductCode, string ProductName, string MachineCode,
    int TargetQty, int ProducedQty, int RejectQty, string Status,
    DateTime? StartTime, DateTime? EndTime, DateTime CreatedAt);

// Request DTOs
public sealed record CreateProductRequest(string Code, string Name, double IdealCycleTimeSeconds);
public sealed record CreateWorkOrderRequest(string ProductCode, string MachineCode, int TargetQty);
public sealed record AcknowledgeRequest(string? By);
public sealed record UpdateProgressRequest(int ProducedQty, int RejectQty);
