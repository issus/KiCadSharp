using OriginalCircuit.KiCad.Models;
using OriginalCircuit.KiCad.SExpression;
using SExpr = OriginalCircuit.KiCad.SExpression.SExpression;

namespace OriginalCircuit.KiCad.Serialization;

/// <summary>
/// Reads KiCad library tables (<c>sym-lib-table</c> / <c>fp-lib-table</c>).
/// </summary>
public static class LibraryTableReader
{
    /// <summary>Reads a library table from a file.</summary>
    public static async ValueTask<KiCadLibraryTable> ReadAsync(string path, CancellationToken ct = default)
        => Parse(await SExpressionReader.ReadAsync(path, ct).ConfigureAwait(false));

    /// <summary>Reads a library table from a stream.</summary>
    public static async ValueTask<KiCadLibraryTable> ReadAsync(Stream stream, CancellationToken ct = default)
        => Parse(await SExpressionReader.ReadAsync(stream, ct).ConfigureAwait(false));

    /// <summary>Parses a library table from a parsed S-expression tree.</summary>
    public static KiCadLibraryTable Parse(SExpr root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var table = new KiCadLibraryTable { RootToken = root.Token };

        if (root.GetChild("version")?.GetInt() is { } version)
            table.Version = version;

        foreach (var lib in root.GetChildren("lib"))
        {
            table.Libraries.Add(new KiCadLibraryTableEntry
            {
                Name = lib.GetChild("name")?.GetString() ?? "",
                Type = lib.GetChild("type")?.GetString() ?? "KiCad",
                Uri = lib.GetChild("uri")?.GetString() ?? "",
                Options = lib.GetChild("options")?.GetString() ?? "",
                Description = lib.GetChild("descr")?.GetString() ?? "",
                Disabled = lib.GetChild("disabled") is not null,
                Hidden = lib.GetChild("hidden") is not null,
            });
        }

        return table;
    }
}
