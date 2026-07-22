using OriginalCircuit.KiCad.Models;
using OriginalCircuit.KiCad.SExpression;

namespace OriginalCircuit.KiCad.Serialization;

/// <summary>
/// Writes KiCad library tables (<c>sym-lib-table</c> / <c>fp-lib-table</c>).
/// </summary>
public static class LibraryTableWriter
{
    /// <summary>Serializes a library table to its S-expression text.</summary>
    public static string WriteToString(KiCadLibraryTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var b = new SExpressionBuilder(table.RootToken);

        if (table.Version.HasValue)
            b.AddChild("version", v => v.AddValue(table.Version.Value));

        foreach (var e in table.Libraries)
        {
            b.AddChild("lib", lib =>
            {
                lib.AddChild("name", n => n.AddValue(e.Name));
                lib.AddChild("type", n => n.AddValue(e.Type));
                lib.AddChild("uri", n => n.AddValue(e.Uri));
                lib.AddChild("options", n => n.AddValue(e.Options));
                lib.AddChild("descr", n => n.AddValue(e.Description));
                if (e.Disabled)
                    lib.AddChild("disabled", _ => { });
                if (e.Hidden)
                    lib.AddChild("hidden", _ => { });
            });
        }

        return SExpressionWriter.WriteDocument(b.Build());
    }

    /// <summary>Writes a library table to a file.</summary>
    public static async ValueTask WriteAsync(KiCadLibraryTable table, string path, CancellationToken ct = default)
        => await File.WriteAllTextAsync(path, WriteToString(table), new System.Text.UTF8Encoding(false), ct).ConfigureAwait(false);

    /// <summary>Writes a library table to a stream.</summary>
    public static async ValueTask WriteAsync(KiCadLibraryTable table, Stream stream, CancellationToken ct = default)
    {
        var bytes = new System.Text.UTF8Encoding(false).GetBytes(WriteToString(table));
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
    }
}
