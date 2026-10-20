namespace FactoryPulse.Core.Models;

public enum AlarmSeverity
{
    Warning,
    Critical,
}

/// <summary>An alarm raised when a tag crosses a limit defined in its <see cref="TagDefinition"/>.</summary>
public sealed record Alarm(
    string TagName,
    AlarmSeverity Severity,
    string Message,
    double Value,
    DateTimeOffset Timestamp);
