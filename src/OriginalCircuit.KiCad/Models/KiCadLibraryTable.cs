using System.Text.RegularExpressions;

namespace OriginalCircuit.KiCad.Models;

/// <summary>
/// One entry in a KiCad library table (<c>(lib (name ..)(type ..)(uri ..)(options ..)(descr ..))</c>).
/// </summary>
public sealed class KiCadLibraryTableEntry
{
    /// <summary>The nickname the library is referenced by (the prefix in a <c>lib_id</c>).</summary>
    public string Name { get; set; } = "";

    /// <summary>The plugin type (e.g. <c>"KiCad"</c>, <c>"Legacy"</c>).</summary>
    public string Type { get; set; } = "KiCad";

    /// <summary>The library URI, possibly containing path variables (e.g. <c>${KICAD9_SYMBOL_DIR}/Device.kicad_sym</c>).</summary>
    public string Uri { get; set; } = "";

    /// <summary>Plugin-specific options.</summary>
    public string Options { get; set; } = "";

    /// <summary>Human-readable description.</summary>
    public string Description { get; set; } = "";

    /// <summary>True when the entry carries a <c>(disabled)</c> flag.</summary>
    public bool Disabled { get; set; }

    /// <summary>True when the entry carries a <c>(hidden)</c> flag (KiCad 7+).</summary>
    public bool Hidden { get; set; }
}

/// <summary>
/// A KiCad library table (<c>sym-lib-table</c> or <c>fp-lib-table</c>) mapping library nicknames to
/// URIs, so a <c>lib_id</c> like <c>Device:R</c> can be resolved to an actual <c>.kicad_sym</c> file
/// or <c>.pretty</c> directory.
/// </summary>
public sealed class KiCadLibraryTable
{
    /// <summary>The root token: <c>sym_lib_table</c> (symbols) or <c>fp_lib_table</c> (footprints).</summary>
    public string RootToken { get; set; } = "sym_lib_table";

    /// <summary>The table format version, when present.</summary>
    public int? Version { get; set; }

    /// <summary>The library entries, in file order.</summary>
    public List<KiCadLibraryTableEntry> Libraries { get; } = [];

    /// <summary>True for a footprint (<c>fp-lib-table</c>) table.</summary>
    public bool IsFootprintTable => RootToken == "fp_lib_table";

    /// <summary>Finds the entry with the given nickname, or null.</summary>
    public KiCadLibraryTableEntry? this[string name] => Libraries.Find(l => l.Name == name);

    private static readonly Regex PathVar = new(@"\$\{([^}]+)\}|\$\(([^)]+)\)", RegexOptions.Compiled);

    /// <summary>
    /// Expands <c>${VAR}</c>/<c>$(VAR)</c> path variables in a URI using the supplied variables,
    /// falling back to environment variables. Unknown variables are left intact.
    /// </summary>
    /// <param name="uri">The URI to expand.</param>
    /// <param name="variables">Path-variable values (e.g. <c>KIPRJMOD</c>, <c>KICAD9_SYMBOL_DIR</c>).</param>
    public static string ResolveUri(string uri, IReadOnlyDictionary<string, string>? variables = null)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return PathVar.Replace(uri, m =>
        {
            var key = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            if (variables is not null && variables.TryGetValue(key, out var v))
                return v;
            return Environment.GetEnvironmentVariable(key) ?? m.Value;
        });
    }

    /// <summary>Resolves an entry's URI to an absolute path using the supplied path variables.</summary>
    public string? ResolvePath(string nickname, IReadOnlyDictionary<string, string>? variables = null)
        => this[nickname] is { } e ? ResolveUri(e.Uri, variables) : null;
}
