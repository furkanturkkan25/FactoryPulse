namespace FactoryPulse.Core.Models;

/// <summary>One sampled value of a tag at a point in time.</summary>
public sealed record TagReading(string TagName, double Value, DateTimeOffset Timestamp);
