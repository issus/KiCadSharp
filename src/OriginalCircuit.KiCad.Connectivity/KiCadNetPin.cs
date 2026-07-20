namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// A single pin/pad membership in a net: the component reference plus the pin (pad) designator.
/// Mirrors the shape of AltiumSharp's <c>NetPin</c> so downstream consumers see a uniform surface.
/// </summary>
public sealed class KiCadNetPin : IEquatable<KiCadNetPin>
{
    internal KiCadNetPin(string componentDesignator, string pinDesignator, string? pinName = null)
    {
        ComponentDesignator = componentDesignator;
        PinDesignator = pinDesignator;
        PinName = pinName;
    }

    /// <summary>The owning component's reference designator (e.g. <c>"U1"</c>, <c>"R3"</c>).</summary>
    public string ComponentDesignator { get; }

    /// <summary>The pin (pad) designator within the component (e.g. <c>"3"</c>, <c>"A7"</c>).</summary>
    public string PinDesignator { get; }

    /// <summary>The pin's name where known (e.g. <c>"VCC"</c>); null on boards, where pads have no names.</summary>
    public string? PinName { get; }

    /// <summary>Stable identity of the pin, formatted <c>"Designator.Pin"</c> (e.g. <c>"U1.3"</c>).</summary>
    public string Key => $"{ComponentDesignator}.{PinDesignator}";

    /// <inheritdoc />
    public override string ToString() => Key;

    /// <inheritdoc />
    public bool Equals(KiCadNetPin? other) =>
        other is not null
        && string.Equals(ComponentDesignator, other.ComponentDesignator, StringComparison.OrdinalIgnoreCase)
        && string.Equals(PinDesignator, other.PinDesignator, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as KiCadNetPin);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(
        ComponentDesignator.ToUpperInvariant(),
        PinDesignator.ToUpperInvariant());
}
