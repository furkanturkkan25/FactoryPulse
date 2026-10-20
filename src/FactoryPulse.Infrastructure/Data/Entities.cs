namespace FactoryPulse.Infrastructure.Data;

// EF Core entities — these map 1:1 to tables (see database/schema.sql).
// Core models (TagReading, Alarm...) stay persistence-free; entities live here.

public sealed class MachineEntity
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<TagEntity> Tags { get; set; } = [];
}

public sealed class TagEntity
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public MachineEntity? Machine { get; set; }
    public string TagName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Unit { get; set; } = "";
    public double? WarningLow { get; set; }
    public double? CriticalLow { get; set; }
    public double? WarningHigh { get; set; }
    public double? CriticalHigh { get; set; }
}

public sealed class SensorReadingEntity
{
    public long Id { get; set; }
    public int TagId { get; set; }
    public TagEntity? Tag { get; set; }
    public double Value { get; set; }
    public DateTime Timestamp { get; set; }
}

public sealed class AlarmEntity
{
    public int Id { get; set; }
    public int TagId { get; set; }
    public TagEntity? Tag { get; set; }
    public string Severity { get; set; } = ""; // Warning | Critical
    public string Message { get; set; } = "";
    public double Value { get; set; }
    public DateTime TriggeredAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public string? AcknowledgedBy { get; set; }
    public bool IsActive => ResolvedAt is null;
}

public sealed class ProductEntity
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public double IdealCycleTimeSeconds { get; set; }
}

public sealed class WorkOrderEntity
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public ProductEntity? Product { get; set; }
    public int MachineId { get; set; }
    public MachineEntity? Machine { get; set; }
    public int TargetQty { get; set; }
    public int ProducedQty { get; set; }
    public int RejectQty { get; set; }
    public string Status { get; set; } = "Planned"; // Planned | Running | Completed | Cancelled
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class DowntimeEntity
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public string Reason { get; set; } = "";
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
}

public sealed class UserEntity
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    /// <summary>PBKDF2 hash (see Infrastructure/Auth/PasswordHasher). Never store plain passwords.</summary>
    public string PasswordHash { get; set; } = "";
    /// <summary>Operator | Engineer | Admin</summary>
    public string Role { get; set; } = "Operator";
    public bool IsActive { get; set; } = true;
}
