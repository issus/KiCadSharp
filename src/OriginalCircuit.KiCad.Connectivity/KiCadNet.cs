namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// How a net acquired its name, in KiCad's naming-priority order (highest first). A board read back
/// from a <c>.kicad_pcb</c> reports <see cref="Global"/> for named nets and <see cref="Auto"/> for
/// auto-generated ones; a schematic netlist assigns the specific scope that named the net.
/// </summary>
public enum KiCadNetScope
{
    /// <summary>Auto-generated name (e.g. <c>Net-(U1-Pad3)</c>, <c>unconnected-(...)</c>).</summary>
    Auto,

    /// <summary>Named by a local (sheet-scoped) label.</summary>
    Local,

    /// <summary>Named by a hierarchical label/sheet pin.</summary>
    Hierarchical,

    /// <summary>Named by a global label.</summary>
    Global,

    /// <summary>Named by a power symbol/port (e.g. <c>GND</c>, <c>+3V3</c>).</summary>
    Power,
}

/// <summary>
/// A single electrical net: a named set of connected pins. Mirrors AltiumSharp's <c>SchematicNet</c>.
/// </summary>
public sealed class KiCadNet
{
    internal KiCadNet(string name, KiCadNetScope scope, IReadOnlyList<KiCadNetPin> pins, bool isNamedExplicitly, int? number = null)
    {
        Name = name;
        Scope = scope;
        Pins = pins;
        IsNamedExplicitly = isNamedExplicitly;
        Number = number;
    }

    /// <summary>The net name (e.g. <c>"GND"</c>, <c>"/cpu/D0"</c>, or an auto-generated name).</summary>
    public string Name { get; }

    /// <summary>How the net was named (see <see cref="KiCadNetScope"/>).</summary>
    public KiCadNetScope Scope { get; }

    /// <summary>The pins on this net.</summary>
    public IReadOnlyList<KiCadNetPin> Pins { get; }

    /// <summary>True when a label/power symbol named the net; false when the name was auto-generated.</summary>
    public bool IsNamedExplicitly { get; }

    /// <summary>The KiCad net number when read from a board's net table; null for schematic-only nets.</summary>
    public int? Number { get; }

    /// <inheritdoc />
    public override string ToString() => $"{Name} [{Scope}] ({Pins.Count} pin(s))";
}
