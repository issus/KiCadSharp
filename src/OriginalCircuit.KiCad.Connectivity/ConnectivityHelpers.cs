using OriginalCircuit.KiCad.Models.Pcb;

namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>Shared helpers for reading component metadata and ordering reference designators.</summary>
internal static class ConnectivityHelpers
{
    /// <summary>Returns the value of a component property by name (case-insensitive), or null.</summary>
    public static string? GetProperty(KiCadPcbComponent component, string name)
    {
        foreach (var p in component.Properties)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                return p.Value;
        return null;
    }

    /// <summary>
    /// True for KiCad power/flag pseudo-references (<c>#PWR</c>, <c>#FLG</c>, …) that must be excluded
    /// from BOMs and netlists.
    /// </summary>
    public static bool IsPseudoReference(string reference) =>
        reference.StartsWith('#');

    /// <summary>True for auto-generated net names (KiCad's <c>Net-(...)</c>/<c>unconnected-(...)</c> forms).</summary>
    public static bool IsAutoNetName(string name) =>
        string.IsNullOrEmpty(name)
        || name.StartsWith("Net-(", StringComparison.Ordinal)
        || name.StartsWith("unconnected-", StringComparison.Ordinal);

    /// <summary>
    /// Orders reference designators the way an engineer expects: by letter prefix, then numerically
    /// (so <c>R2</c> precedes <c>R10</c>).
    /// </summary>
    public static readonly IComparer<string> ReferenceComparer = new ReferenceDesignatorComparer();

    private sealed class ReferenceDesignatorComparer : IComparer<string>
    {
        public int Compare(string? x, string? y)
        {
            x ??= string.Empty;
            y ??= string.Empty;
            var (px, nx) = Split(x);
            var (py, ny) = Split(y);
            int c = string.Compare(px, py, StringComparison.OrdinalIgnoreCase);
            if (c != 0)
                return c;
            if (nx.HasValue && ny.HasValue)
            {
                c = nx.Value.CompareTo(ny.Value);
                if (c != 0)
                    return c;
            }
            return string.Compare(x, y, StringComparison.OrdinalIgnoreCase);
        }

        private static (string Prefix, int? Number) Split(string s)
        {
            int i = 0;
            while (i < s.Length && !char.IsDigit(s[i]))
                i++;
            int j = i;
            while (j < s.Length && char.IsDigit(s[j]))
                j++;
            int? num = j > i && int.TryParse(s.AsSpan(i, j - i), out var n) ? n : null;
            return (s[..i], num);
        }
    }
}
