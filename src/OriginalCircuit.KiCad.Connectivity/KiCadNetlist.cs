using OriginalCircuit.KiCad;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// The result of building a netlist: the nets, any unconnected pins, and diagnostics. Mirrors the
/// shape of AltiumSharp's <c>SchematicNetlist</c>.
/// </summary>
public sealed class KiCadNetlist
{
    internal KiCadNetlist(
        IReadOnlyList<KiCadNet> nets,
        IReadOnlyList<KiCadNetPin> unconnectedPins,
        IReadOnlyList<KiCadDiagnostic> diagnostics)
    {
        Nets = nets;
        UnconnectedPins = unconnectedPins;
        Diagnostics = diagnostics;
    }

    /// <summary>All nets, ordered (boards: by net number; schematics: by name).</summary>
    public IReadOnlyList<KiCadNet> Nets { get; }

    /// <summary>Pins that belong to no net (board pads with net 0, or schematic pins with no connection).</summary>
    public IReadOnlyList<KiCadNetPin> UnconnectedPins { get; }

    /// <summary>Non-fatal diagnostics collected while building the netlist.</summary>
    public IReadOnlyList<KiCadDiagnostic> Diagnostics { get; }

    /// <summary>Finds the net containing the pin <c>"{componentDesignator}.{pinDesignator}"</c>, or null.</summary>
    public KiCadNet? NetForPin(string componentDesignator, string pinDesignator)
    {
        foreach (var net in Nets)
            foreach (var pin in net.Pins)
                if (string.Equals(pin.ComponentDesignator, componentDesignator, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(pin.PinDesignator, pinDesignator, StringComparison.OrdinalIgnoreCase))
                    return net;
        return null;
    }
}
