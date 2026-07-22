using OriginalCircuit.KiCad.Models.Sch;
using OriginalCircuit.KiCad.SExpression;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// Exports a schematic's netlist to the eeschema <c>.net</c> file format
/// (<c>(export (version)(design)(components)(nets))</c>), for interchange with external CAM,
/// simulation, and BOM tools.
/// </summary>
public static class KiCadNetlistExporter
{
    /// <summary>Builds the netlist for <paramref name="sch"/> and exports it to <c>.net</c> text.</summary>
    public static string Export(KiCadSch sch, string? sourceName = null)
    {
        ArgumentNullException.ThrowIfNull(sch);
        return Export(sch, KiCadSchematicNetlistBuilder.Build(sch), sourceName);
    }

    /// <summary>Exports a pre-built netlist to <c>.net</c> text.</summary>
    public static string Export(KiCadSch sch, KiCadNetlist netlist, string? sourceName = null)
    {
        ArgumentNullException.ThrowIfNull(sch);
        ArgumentNullException.ThrowIfNull(netlist);

        var b = new SExpressionBuilder("export");
        b.AddChild("version", v => v.AddValue("E"));

        b.AddChild("design", d =>
        {
            d.AddChild("source", s => s.AddValue(sourceName ?? "schematic"));
            d.AddChild("tool", t => t.AddValue("OriginalCircuit.KiCad"));
        });

        b.AddChild("components", comps =>
        {
            foreach (var comp in sch.Components.OfType<KiCadSchComponent>())
            {
                var reference = GetReference(comp);
                if (string.IsNullOrEmpty(reference))
                    continue;
                comps.AddChild("comp", c =>
                {
                    c.AddChild("ref", r => r.AddValue(reference));
                    c.AddChild("value", v => v.AddValue(GetProperty(comp, "Value") ?? ""));
                    var footprint = GetProperty(comp, "Footprint");
                    if (!string.IsNullOrEmpty(footprint))
                        c.AddChild("footprint", f => f.AddValue(footprint));
                    if (comp.Uuid is { Length: > 0 } uuid)
                        c.AddChild("tstamps", t => t.AddValue(uuid));
                });
            }
        });

        b.AddChild("nets", nets =>
        {
            int code = 1;
            foreach (var net in netlist.Nets)
            {
                nets.AddChild("net", n =>
                {
                    n.AddChild("code", c => c.AddValue(code));
                    n.AddChild("name", nm => nm.AddValue(net.Name));
                    foreach (var pin in net.Pins)
                        n.AddChild("node", node =>
                        {
                            node.AddChild("ref", r => r.AddValue(pin.ComponentDesignator));
                            node.AddChild("pin", p => p.AddValue(pin.PinDesignator));
                        });
                });
                code++;
            }
        });

        return SExpressionWriter.WriteDocument(b.Build());
    }

    private static string? GetReference(KiCadSchComponent comp)
    {
        foreach (var inst in comp.Instances)
            if (!string.IsNullOrEmpty(inst.Reference) && inst.Reference != "?")
                return inst.Reference;
        return GetProperty(comp, "Reference");
    }

    private static string? GetProperty(KiCadSchComponent comp, string name)
    {
        foreach (var p in comp.Parameters)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                return p.Value;
        return null;
    }
}
