using FactoryPulse.Core.Models;

namespace FactoryPulse.Core.Abstractions;

/// <summary>
/// Abstraction over "where tag values come from".
///
/// Today the implementation is a simulator. In a real Oskon project the same
/// interface is implemented by an OPC UA client reading a Siemens S7-1500 PLC —
/// the collector, alarm engine and API do not change.
/// </summary>
public interface ITagReader
{
    /// <summary>Human readable source name, e.g. "Filling Line Simulator" or "OPC UA 192.168.0.10".</summary>
    string SourceName { get; }

    /// <summary>Tags this source can provide, including their alarm limits.</summary>
    IReadOnlyList<TagDefinition> Tags { get; }

    /// <summary>Read the current value of every tag once.</summary>
    Task<IReadOnlyList<TagReading>> ReadAllAsync(CancellationToken cancellationToken = default);
}
