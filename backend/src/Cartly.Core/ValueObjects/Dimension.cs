namespace Cartly.Core.ValueObjects;

/// <summary>What a <see cref="MeasurementUnit"/> measures. Prices are only compared within one.</summary>
public enum Dimension
{
    Count,
    Mass,
    Volume,
}
