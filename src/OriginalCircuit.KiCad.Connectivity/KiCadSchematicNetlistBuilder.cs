using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Connectivity.Internal;
using OriginalCircuit.KiCad.Models.Sch;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>Options for schematic netlist extraction.</summary>
public sealed class KiCadNetlistOptions
{
    /// <summary>Default options.</summary>
    public static KiCadNetlistOptions Default { get; } = new();
}

/// <summary>
/// Builds a netlist from a single-sheet KiCad schematic by resolving each placed symbol against its
/// library definition, transforming the library pins into world space, and grouping pins that share
/// a wire/junction. Net names follow KiCad priority: power &gt; global &gt; hierarchical &gt; local &gt; auto.
/// </summary>
/// <remarks>
/// Placed symbols carry no pin geometry, so pins come from <see cref="KiCadSch.LibSymbols"/> resolved
/// by <c>lib_id</c>, selecting the sub-symbols matching the placed unit/body-style. Symbol rotation is
/// always a multiple of 90°, so the pin transform is exact fixed-point arithmetic (no coincidence error).
/// </remarks>
public static class KiCadSchematicNetlistBuilder
{
    private sealed record PinNode(string Reference, string Pin, CoordPoint At, bool IsPower, string? PowerName, PinElectricalType Type);

    /// <summary>Builds the netlist for a single schematic sheet.</summary>
    public static KiCadNetlist Build(KiCadSch sch, KiCadNetlistOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sch);
        _ = options;
        var diagnostics = new List<KiCadDiagnostic>();

        var libByName = new Dictionary<string, KiCadSchComponent>(StringComparer.Ordinal);
        foreach (var lib in sch.LibSymbols)
            libByName[lib.Name] = lib;

        var uf = new UnionFind();
        var nodeByPoint = new Dictionary<(int X, int Y), int>();

        int NodeAt(CoordPoint p)
        {
            var key = (p.X.ToRaw(), p.Y.ToRaw());
            if (!nodeByPoint.TryGetValue(key, out var id))
                nodeByPoint[key] = id = uf.Add();
            return id;
        }

        // ── Wires: union consecutive vertices; collect segments ───────────────
        var segments = new List<(CoordPoint A, CoordPoint B)>();
        void AddPolyline(IReadOnlyList<CoordPoint> vertices)
        {
            for (int i = 0; i + 1 < vertices.Count; i++)
            {
                var a = vertices[i];
                var b = vertices[i + 1];
                uf.Union(NodeAt(a), NodeAt(b));
                segments.Add((a, b));
            }
        }
        foreach (var wire in sch.Wires.OfType<KiCadSchWire>())
            AddPolyline(wire.Vertices);

        // ── Pins from resolved lib symbols ────────────────────────────────────
        var pins = new List<PinNode>();
        foreach (var comp in sch.Components.OfType<KiCadSchComponent>())
        {
            var reference = GetReference(comp);
            if (string.IsNullOrEmpty(reference))
                continue;

            if (!libByName.TryGetValue(comp.Name, out var lib))
            {
                diagnostics.Add(new KiCadDiagnostic(DiagnosticSeverity.Warning,
                    $"No library symbol '{comp.Name}' for {reference}; its pins are excluded.", comp.Name));
                continue;
            }

            bool isPower = lib.IsPower || comp.IsPower;
            var powerName = isPower ? GetProperty(comp, "Value") : null;

            foreach (var pin in SelectLibPins(lib, comp.Unit, comp.BodyStyle))
            {
                var world = TransformPin(pin.Location, comp.Location, comp.Rotation, comp.IsMirroredX, comp.IsMirroredY);
                var number = pin.Designator ?? pin.Name ?? "";
                var node = new PinNode(reference, number, world, isPower, powerName, pin.ElectricalType);
                pins.Add(node);
                NodeAt(world); // register the pin's connection point
            }
        }

        // ── T-connections: a terminal point on a segment interior connects ────
        var terminals = new List<CoordPoint>();
        terminals.AddRange(pins.Select(p => p.At));
        foreach (var wire in sch.Wires.OfType<KiCadSchWire>())
        {
            if (wire.Vertices.Count > 0)
            {
                terminals.Add(wire.Vertices[0]);
                terminals.Add(wire.Vertices[^1]);
            }
        }
        foreach (var t in terminals)
            foreach (var (a, b) in segments)
                if (OnSegmentInterior(a, b, t))
                    uf.Union(NodeAt(t), NodeAt(a));

        // ── Junctions connect every segment passing through them ──────────────
        foreach (var j in sch.Junctions.OfType<KiCadSchJunction>())
        {
            int jn = NodeAt(j.Location);
            foreach (var (a, b) in segments)
                if (OnSegment(a, b, j.Location))
                {
                    uf.Union(jn, NodeAt(a));
                    uf.Union(jn, NodeAt(b));
                }
        }

        // ── Labels attach names to whatever net their location sits on ────────
        var labelsByRoot = new Dictionary<int, List<(KiCadNetScope Scope, string Name)>>();
        void AddLabel(CoordPoint at, KiCadNetScope scope, string name)
        {
            int root = uf.Find(NodeAt(at));
            if (!labelsByRoot.TryGetValue(root, out var list))
                labelsByRoot[root] = list = [];
            list.Add((scope, name));
        }
        foreach (var label in sch.NetLabels.OfType<KiCadSchNetLabel>())
        {
            var scope = label.LabelType switch
            {
                NetLabelType.Global => KiCadNetScope.Global,
                NetLabelType.Hierarchical => KiCadNetScope.Hierarchical,
                _ => KiCadNetScope.Local,
            };
            AddLabel(label.Location, scope, label.Text);
        }

        // ── Group pins into nets by union-find root ───────────────────────────
        var pinsByRoot = new Dictionary<int, List<PinNode>>();
        foreach (var pin in pins)
        {
            int root = uf.Find(NodeAt(pin.At));
            if (!pinsByRoot.TryGetValue(root, out var list))
                pinsByRoot[root] = list = [];
            list.Add(pin);
        }

        // Explicitly-named nets (power/global/hierarchical/local) with the same name are one net;
        // auto-named nets stay separate.
        var named = new Dictionary<string, (KiCadNetScope Scope, List<KiCadNetPin> Pins)>(StringComparer.Ordinal);
        var autoNets = new List<KiCadNet>();
        var unconnected = new List<KiCadNetPin>();

        foreach (var (root, groupPins) in pinsByRoot)
        {
            var netPins = groupPins.Select(p => new KiCadNetPin(p.Reference, p.Pin)).Distinct().ToList();
            labelsByRoot.TryGetValue(root, out var labels);
            var powerName = groupPins.FirstOrDefault(p =>
                p.IsPower && !string.IsNullOrEmpty(p.PowerName) && p.PowerName != "PWR_FLAG")?.PowerName;

            var (name, scope) = ChooseName(groupPins, labels, powerName);

            if (scope == KiCadNetScope.Auto)
            {
                if (netPins.Count <= 1)
                {
                    if (netPins.Count == 1)
                        unconnected.Add(netPins[0]);
                    continue;
                }
                autoNets.Add(new KiCadNet(name, scope, Order(netPins), isNamedExplicitly: false));
            }
            else
            {
                if (!named.TryGetValue(name, out var entry))
                    named[name] = entry = (scope, []);
                entry.Pins.AddRange(netPins);
                if (Priority(scope) > Priority(entry.Scope))
                    named[name] = (scope, entry.Pins);
            }
        }

        var nets = new List<KiCadNet>();
        foreach (var (name, entry) in named)
            nets.Add(new KiCadNet(name, entry.Scope, Order(entry.Pins), isNamedExplicitly: true));
        nets.AddRange(autoNets);

        nets.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return new KiCadNetlist(nets, unconnected, diagnostics);
    }

    private static IReadOnlyList<KiCadNetPin> Order(IEnumerable<KiCadNetPin> pins)
        => pins.Distinct().OrderBy(p => p.Key, StringComparer.Ordinal).ToList();

    private static int Priority(KiCadNetScope scope) => scope switch
    {
        KiCadNetScope.Power => 4,
        KiCadNetScope.Global => 3,
        KiCadNetScope.Hierarchical => 2,
        KiCadNetScope.Local => 1,
        _ => 0,
    };

    private static (string Name, KiCadNetScope Scope) ChooseName(
        List<PinNode> pins, List<(KiCadNetScope Scope, string Name)>? labels, string? powerName)
    {
        if (powerName is not null)
            return (powerName, KiCadNetScope.Power);
        if (labels is { Count: > 0 })
        {
            foreach (var scope in new[] { KiCadNetScope.Global, KiCadNetScope.Hierarchical, KiCadNetScope.Local })
                if (labels.FirstOrDefault(l => l.Scope == scope) is { Name: { } n } && !string.IsNullOrEmpty(n))
                    return (n, scope);
        }
        // Auto: Net-(<lowest ref>-Pad<pin>)
        var lead = pins.OrderBy(p => p.Reference, StringComparer.Ordinal).ThenBy(p => p.Pin, StringComparer.Ordinal).First();
        return ($"Net-({lead.Reference}-Pad{lead.Pin})", KiCadNetScope.Auto);
    }

    // ── Symbol / pin resolution ──────────────────────────────────────────────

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

    private static IEnumerable<KiCadSchPin> SelectLibPins(KiCadSchComponent lib, int unit, int bodyStyle)
    {
        if (lib.SubSymbols.Count == 0)
            return lib.Pins.OfType<KiCadSchPin>();

        // A placed symbol without an explicit unit/body-style leaves them at 0; KiCad's default is 1.
        int effUnit = unit <= 0 ? 1 : unit;
        int effBody = bodyStyle <= 0 ? 1 : bodyStyle;

        var result = new List<KiCadSchPin>();
        foreach (var sub in lib.SubSymbols)
        {
            var (u, b) = ParseUnitBodyStyle(sub.Name);
            // Unit 0 = common to all units; body 0 = common to all body styles.
            if ((u == 0 || u == effUnit) && (b == 0 || b == effBody))
                result.AddRange(sub.Pins.OfType<KiCadSchPin>());
        }
        return result;
    }

    private static (int Unit, int BodyStyle) ParseUnitBodyStyle(string subName)
    {
        // "<name>_<unit>_<bodyStyle>" — take the last two underscore-separated integer fields.
        var parts = subName.Split('_');
        int unit = 0, body = 1;
        if (parts.Length >= 2 && int.TryParse(parts[^1], out var b))
        {
            body = b;
            if (int.TryParse(parts[^2], out var u))
                unit = u;
        }
        return (unit, body);
    }

    // ── Geometry ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Transforms a library pin's connection point into schematic world space using the placed symbol's
    /// position, rotation (a multiple of 90°), and mirror. Library Y is up; schematic Y is down.
    /// </summary>
    internal static CoordPoint TransformPin(CoordPoint pin, CoordPoint symbolPos, double rotationDeg, bool mirrorX, bool mirrorY)
    {
        // Library-to-local: flip Y (lib Y-up -> schematic Y-down).
        Coord x = pin.X;
        Coord y = -pin.Y;

        // Mirror in local space: (mirror x) flips Y, (mirror y) flips X.
        if (mirrorY) x = -x;
        if (mirrorX) y = -y;

        // Rotate by a multiple of 90° (KiCad rotation is counter-clockwise on screen; in Y-down
        // world coordinates that is a clockwise mathematical rotation).
        int r = (((int)Math.Round(rotationDeg) % 360) + 360) % 360;
        (Coord rx, Coord ry) = r switch
        {
            90 => (y, -x),
            180 => (-x, -y),
            270 => (-y, x),
            _ => (x, y),
        };

        return new CoordPoint(symbolPos.X + rx, symbolPos.Y + ry);
    }

    private static bool OnSegment(CoordPoint a, CoordPoint b, CoordPoint p)
    {
        long abx = (long)b.X.ToRaw() - a.X.ToRaw();
        long aby = (long)b.Y.ToRaw() - a.Y.ToRaw();
        long apx = (long)p.X.ToRaw() - a.X.ToRaw();
        long apy = (long)p.Y.ToRaw() - a.Y.ToRaw();
        if (abx * apy - aby * apx != 0)
            return false; // not collinear
        // within bounding box
        return Math.Min(a.X.ToRaw(), b.X.ToRaw()) <= p.X.ToRaw() && p.X.ToRaw() <= Math.Max(a.X.ToRaw(), b.X.ToRaw())
            && Math.Min(a.Y.ToRaw(), b.Y.ToRaw()) <= p.Y.ToRaw() && p.Y.ToRaw() <= Math.Max(a.Y.ToRaw(), b.Y.ToRaw());
    }

    private static bool OnSegmentInterior(CoordPoint a, CoordPoint b, CoordPoint p)
    {
        if (p.X == a.X && p.Y == a.Y) return false;
        if (p.X == b.X && p.Y == b.Y) return false;
        return OnSegment(a, b, p);
    }
}
