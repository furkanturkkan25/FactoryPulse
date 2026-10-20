namespace FactoryPulse.Core.Models;

/// <summary>
/// Describes one industrial tag (a single measured / status value on a machine).
/// In a real plant this comes from a PLC tag list; alarm limits live here so
/// they can later be edited from a database / admin screen.
/// </summary>
public sealed record TagDefinition(
    string Name,
    string DisplayName,
    string Unit,
    double? WarningLow = null,
    double? CriticalLow = null,
    double? WarningHigh = null,
    double? CriticalHigh = null);
