using OriginalCircuit.KiCad.Models.Pcb;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// Builds a bill of materials from a board's placed footprints, grouping components by value,
/// footprint, and populate state.
/// </summary>
public static class KiCadBomBuilder
{
    private static readonly string[] KeyFields = ["Reference", "Value"];

    /// <summary>
    /// Builds a BOM from the footprints on a board. Footprints marked <c>Exclude from BOM</c> or
    /// <c>Board only</c>, and power/flag pseudo-components (<c>#PWR</c>/<c>#FLG</c>), are omitted;
    /// <c>Do Not Populate</c> parts are grouped separately and flagged <see cref="KiCadBomLine.Dnp"/>.
    /// </summary>
    /// <param name="board">The board to summarise.</param>
    /// <returns>The bill of materials.</returns>
    public static KiCadBom FromBoard(KiCadPcb board)
    {
        ArgumentNullException.ThrowIfNull(board);

        // Key groups by value + footprint + populate state; keep the first component's extra fields.
        var groups = new Dictionary<(string Value, string Footprint, bool Dnp), Group>();

        foreach (var component in board.Components.OfType<KiCadPcbComponent>())
        {
            var reference = ConnectivityHelpers.GetProperty(component, "Reference");
            if (string.IsNullOrEmpty(reference) || ConnectivityHelpers.IsPseudoReference(reference))
                continue;
            if (component.Attributes.HasFlag(FootprintAttribute.ExcludeFromBom)
                || component.Attributes.HasFlag(FootprintAttribute.BoardOnly))
                continue;

            var value = ConnectivityHelpers.GetProperty(component, "Value") ?? string.Empty;
            var footprint = component.Name;
            var dnp = component.Attributes.HasFlag(FootprintAttribute.Dnp);

            var key = (value, footprint, dnp);
            if (!groups.TryGetValue(key, out var group))
                groups[key] = group = new Group(CollectFields(component));
            group.References.Add(reference);
        }

        var lines = groups
            .Select(kv => new KiCadBomLine(
                kv.Key.Value,
                string.IsNullOrEmpty(kv.Key.Footprint) ? null : kv.Key.Footprint,
                [.. kv.Value.References.OrderBy(r => r, ConnectivityHelpers.ReferenceComparer)],
                kv.Value.Fields,
                kv.Key.Dnp))
            .OrderBy(l => l.Value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(l => l.Footprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new KiCadBom(lines);
    }

    private static Dictionary<string, string> CollectFields(KiCadPcbComponent component)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in component.Properties)
            if (!KeyFields.Contains(p.Name, StringComparer.OrdinalIgnoreCase) && !fields.ContainsKey(p.Name))
                fields[p.Name] = p.Value;
        return fields;
    }

    private sealed class Group(Dictionary<string, string> fields)
    {
        public List<string> References { get; } = [];
        public Dictionary<string, string> Fields { get; } = fields;
    }
}
