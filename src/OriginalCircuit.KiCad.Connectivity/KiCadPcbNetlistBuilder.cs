using OriginalCircuit.Eda.Enums;
using OriginalCircuit.KiCad.Models.Pcb;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// Builds a netlist directly from a routed board's copper connectivity. KiCad boards carry an explicit
/// per-pad net assignment plus a net-number→name table, so this is an authoritative, immediate readback
/// (no geometric solving needed — unlike the schematic netlist).
/// </summary>
public static class KiCadPcbNetlistBuilder
{
    /// <summary>
    /// Groups every board pad by its net into a <see cref="KiCadNetlist"/>. Pads with net 0 (no net)
    /// become <see cref="KiCadNetlist.UnconnectedPins"/>. Power/flag pseudo-components (<c>#PWR</c>,
    /// <c>#FLG</c>) are skipped.
    /// </summary>
    /// <param name="board">The board to read.</param>
    /// <returns>The board's netlist.</returns>
    public static KiCadNetlist Build(KiCadPcb board)
    {
        ArgumentNullException.ThrowIfNull(board);

        var diagnostics = new List<KiCadDiagnostic>();
        var pinsByNet = new Dictionary<int, List<KiCadNetPin>>();
        var nameByNet = new Dictionary<int, string>();
        var unconnected = new List<KiCadNetPin>();

        // Seed names from the board's net table so numbers with no pads still resolve a name.
        foreach (var (number, name) in board.Nets)
            nameByNet[number] = name;

        foreach (var component in board.Components.OfType<KiCadPcbComponent>())
        {
            var reference = ConnectivityHelpers.GetProperty(component, "Reference");
            if (string.IsNullOrEmpty(reference))
            {
                diagnostics.Add(new KiCadDiagnostic(DiagnosticSeverity.Warning,
                    $"Footprint '{component.Name}' has no Reference property; its pads are excluded from the netlist.",
                    component.Name));
                continue;
            }
            if (ConnectivityHelpers.IsPseudoReference(reference))
                continue;

            foreach (var pad in component.Pads.OfType<KiCadPcbPad>())
            {
                if (string.IsNullOrEmpty(pad.Designator))
                    continue;

                var pin = new KiCadNetPin(reference, pad.Designator);
                if (pad.Net == 0)
                {
                    unconnected.Add(pin);
                    continue;
                }

                if (!pinsByNet.TryGetValue(pad.Net, out var list))
                    pinsByNet[pad.Net] = list = [];
                list.Add(pin);

                if (!nameByNet.ContainsKey(pad.Net) && !string.IsNullOrEmpty(pad.NetName))
                    nameByNet[pad.Net] = pad.NetName;
            }
        }

        var nets = new List<KiCadNet>(pinsByNet.Count);
        foreach (var (number, pins) in pinsByNet.OrderBy(kv => kv.Key))
        {
            var name = nameByNet.TryGetValue(number, out var n) && !string.IsNullOrEmpty(n) ? n : $"Net-{number}";
            var isAuto = ConnectivityHelpers.IsAutoNetName(name);
            nets.Add(new KiCadNet(name, isAuto ? KiCadNetScope.Auto : KiCadNetScope.Global, pins, !isAuto, number));
        }

        return new KiCadNetlist(nets, unconnected, diagnostics);
    }
}
