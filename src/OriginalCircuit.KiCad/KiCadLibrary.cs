using OriginalCircuit.Eda.Models;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Models.Sch;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Models.Sch;
using OriginalCircuit.KiCad.Serialization;

namespace OriginalCircuit.KiCad;

/// <summary>
/// Main entry point for opening and creating KiCad files.
/// </summary>
/// <remarks>
/// This static facade dispatches on file extension so callers do not need to know the individual
/// reader classes. The typed <c>Open*</c> helpers return the shared
/// <see cref="OriginalCircuit.Eda.Models"/> interfaces (which every KiCad model already implements),
/// so a consumer can code against the abstraction layer. The concrete KiCad classes remain available
/// via the reader/writer classes directly when KiCad-specific members are needed.
/// </remarks>
public static class KiCadLibrary
{
    /// <summary>
    /// The newest KiCad file-format version this library is validated to round-trip, stamped onto
    /// documents produced by the <c>Create*</c> factories. See <c>docs/adr/0002-create-factory-defaults.md</c>.
    /// </summary>
    public const int DefaultFormatVersion = 20231120;

    private const string DefaultGeneratorVersion = "8.0";

    /// <summary>
    /// Opens a KiCad file, automatically detecting the type from its extension. A <c>.pretty</c>
    /// directory is opened as a footprint library.
    /// </summary>
    /// <param name="path">Path to the file (or <c>.pretty</c> directory).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// One of <see cref="IPcbDocument"/>, <see cref="ISchDocument"/>, <see cref="ISchLibrary"/>,
    /// <see cref="IPcbComponent"/>, or <see cref="IPcbLibrary"/> depending on the file type. Callers that
    /// know the expected type should prefer the typed <c>Open*</c> helpers.
    /// </returns>
    /// <exception cref="NotSupportedException">If the file type is not recognized or not yet supported.</exception>
    public static async ValueTask<object> OpenAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);

        var extension = Path.GetExtension(path).ToLowerInvariant();

        // Library tables are extension-less files with fixed names.
        var fileName = Path.GetFileName(path);
        if (fileName is "sym-lib-table" or "fp-lib-table")
            return await OpenLibraryTableAsync(path, cancellationToken).ConfigureAwait(false);

        // A footprint library is a .pretty directory; also accept any existing directory.
        if (extension == ".pretty" || (extension.Length == 0 && Directory.Exists(path)))
            return await OpenFootprintLibAsync(path, cancellationToken).ConfigureAwait(false);

        return extension switch
        {
            ".kicad_pcb" => await OpenPcbAsync(path, cancellationToken).ConfigureAwait(false),
            ".kicad_sch" => await OpenSchAsync(path, cancellationToken).ConfigureAwait(false),
            ".kicad_sym" => await OpenSymLibAsync(path, cancellationToken).ConfigureAwait(false),
            ".kicad_mod" => await OpenFootprintAsync(path, cancellationToken).ConfigureAwait(false),
            ".kicad_pro" or ".kicad_prl" => throw new NotSupportedException(
                $"A KiCad project ({extension}) is not a single document. Project loading is planned; " +
                "in the meantime open its .kicad_sch / .kicad_pcb members directly."),
            ".kicad_wks" or ".kicad_dru" or ".net" => throw new NotSupportedException(
                $"Reading '{extension}' files is not yet supported."),
            _ => throw new NotSupportedException(
                $"Unsupported KiCad file type: '{extension}'. Expected one of .kicad_pcb, .kicad_sch, " +
                ".kicad_sym, .kicad_mod, or a .pretty directory.")
        };
    }

    // ── PCB document (.kicad_pcb) ─────────────────────────────────────────────

    /// <summary>Opens a PCB layout document (<c>.kicad_pcb</c>).</summary>
    public static async ValueTask<IPcbDocument> OpenPcbAsync(string path, CancellationToken cancellationToken = default)
        => await PcbReader.ReadAsync(path, cancellationToken).ConfigureAwait(false);

    /// <summary>Opens a PCB layout document from a stream.</summary>
    public static async ValueTask<IPcbDocument> OpenPcbAsync(Stream stream, CancellationToken cancellationToken = default)
        => await PcbReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false);

    // ── Schematic document (.kicad_sch) ───────────────────────────────────────

    /// <summary>Opens a schematic document (<c>.kicad_sch</c>).</summary>
    public static async ValueTask<ISchDocument> OpenSchAsync(string path, CancellationToken cancellationToken = default)
        => await SchReader.ReadAsync(path, cancellationToken).ConfigureAwait(false);

    /// <summary>Opens a schematic document from a stream.</summary>
    public static async ValueTask<ISchDocument> OpenSchAsync(Stream stream, CancellationToken cancellationToken = default)
        => await SchReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false);

    // ── Symbol library (.kicad_sym) ───────────────────────────────────────────

    /// <summary>Opens a schematic symbol library (<c>.kicad_sym</c>).</summary>
    public static async ValueTask<ISchLibrary> OpenSymLibAsync(string path, CancellationToken cancellationToken = default)
        => await SymLibReader.ReadAsync(path, cancellationToken).ConfigureAwait(false);

    /// <summary>Opens a schematic symbol library from a stream.</summary>
    public static async ValueTask<ISchLibrary> OpenSymLibAsync(Stream stream, CancellationToken cancellationToken = default)
        => await SymLibReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false);

    // ── Footprint (.kicad_mod) ────────────────────────────────────────────────

    /// <summary>Opens a single footprint (<c>.kicad_mod</c>).</summary>
    public static async ValueTask<IPcbComponent> OpenFootprintAsync(string path, CancellationToken cancellationToken = default)
        => await FootprintReader.ReadAsync(path, cancellationToken).ConfigureAwait(false);

    /// <summary>Opens a single footprint from a stream.</summary>
    public static async ValueTask<IPcbComponent> OpenFootprintAsync(Stream stream, CancellationToken cancellationToken = default)
        => await FootprintReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false);

    // ── Footprint library (.pretty directory) ─────────────────────────────────

    /// <summary>Opens a footprint library from a <c>.pretty</c> directory.</summary>
    public static async ValueTask<IPcbLibrary> OpenFootprintLibAsync(string directory, CancellationToken cancellationToken = default)
        => await KiCadFootprintLibrary.LoadAsync(directory, cancellationToken).ConfigureAwait(false);

    /// <summary>Opens a KiCad library table (<c>sym-lib-table</c> / <c>fp-lib-table</c>).</summary>
    public static async ValueTask<Models.KiCadLibraryTable> OpenLibraryTableAsync(string path, CancellationToken cancellationToken = default)
        => await LibraryTableReader.ReadAsync(path, cancellationToken).ConfigureAwait(false);

    // ── Create factories ──────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new, empty PCB document seeded with KiCad defaults (format version, generator, the
    /// canonical 2-layer copper + technical layer table, A4 paper, 1.6 mm thickness, and net 0).
    /// See <c>docs/adr/0002-create-factory-defaults.md</c>.
    /// </summary>
    public static IPcbDocument CreatePcb()
    {
        var pcb = new KiCadPcb
        {
            Version = DefaultFormatVersion,
            Generator = "pcbnew",
            GeneratorVersion = DefaultGeneratorVersion,
            BoardThickness = Coord.FromMm(1.6),
            Paper = "A4",
        };
        foreach (var layer in DefaultLayerTable())
            pcb.LayerDefinitionList.Add(layer);
        pcb.AddNet(0, "");
        return pcb;
    }

    /// <summary>
    /// Creates a new, empty schematic document seeded with KiCad defaults (format version, generator,
    /// A4 paper, and a fresh document UUID).
    /// </summary>
    public static ISchDocument CreateSch() => new KiCadSch
    {
        Version = DefaultFormatVersion,
        Generator = "eeschema",
        GeneratorVersion = DefaultGeneratorVersion,
        Paper = "A4",
        Uuid = Guid.NewGuid().ToString("D"),
    };

    /// <summary>
    /// Creates a new, empty symbol library seeded with KiCad defaults (format version and generator).
    /// </summary>
    public static ISchLibrary CreateSymLib() => new KiCadSymLib
    {
        Version = DefaultFormatVersion,
        Generator = "kicad_symbol_editor",
        GeneratorVersion = DefaultGeneratorVersion,
    };

    /// <summary>
    /// Creates a new, empty footprint seeded with KiCad defaults.
    /// </summary>
    /// <param name="name">The footprint name (its first-token identifier).</param>
    public static IPcbComponent CreateFootprint(string name = "NewFootprint") => new KiCadPcbComponent
    {
        Name = name,
        Version = DefaultFormatVersion,
        Generator = "pcbnew",
        GeneratorVersion = DefaultGeneratorVersion,
        LayerName = "F.Cu",
    };

    /// <summary>
    /// Creates a new, empty footprint library (a not-yet-persisted <c>.pretty</c> directory model).
    /// </summary>
    public static IPcbLibrary CreateFootprintLib() => new KiCadFootprintLibrary();

    // ── WriteToString convenience (mirrors the per-writer WriteToString) ──────

    /// <summary>Serializes a PCB document to its <c>.kicad_pcb</c> S-expression text.</summary>
    public static string WriteToString(KiCadPcb pcb) => PcbWriter.WriteToString(pcb);

    /// <summary>Serializes a schematic to its <c>.kicad_sch</c> S-expression text.</summary>
    public static string WriteToString(KiCadSch sch) => SchWriter.WriteToString(sch);

    /// <summary>Serializes a symbol library to its <c>.kicad_sym</c> S-expression text.</summary>
    public static string WriteToString(KiCadSymLib lib) => SymLibWriter.WriteToString(lib);

    /// <summary>Serializes a footprint to its <c>.kicad_mod</c> S-expression text.</summary>
    public static string WriteToString(KiCadPcbComponent footprint) => FootprintWriter.WriteToString(footprint);

    /// <summary>
    /// The canonical KiCad 2-layer board layer table (copper as signal, plus the standard technical
    /// and user layers), matching what pcbnew writes for a new 2-layer board.
    /// </summary>
    private static IEnumerable<KiCadPcbLayerDefinition> DefaultLayerTable()
    {
        (int Ordinal, string Name, string Type, string? User)[] layers =
        [
            (0, "F.Cu", "signal", null),
            (2, "B.Cu", "signal", null),
            (9, "F.Adhes", "user", "F.Adhesive"),
            (11, "B.Adhes", "user", "B.Adhesive"),
            (13, "F.Paste", "user", null),
            (15, "B.Paste", "user", null),
            (5, "F.SilkS", "user", "F.Silkscreen"),
            (7, "B.SilkS", "user", "B.Silkscreen"),
            (1, "F.Mask", "user", null),
            (3, "B.Mask", "user", null),
            (17, "Dwgs.User", "user", "User.Drawings"),
            (19, "Cmts.User", "user", "User.Comments"),
            (21, "Eco1.User", "user", "User.Eco1"),
            (23, "Eco2.User", "user", "User.Eco2"),
            (25, "Edge.Cuts", "user", null),
            (27, "Margin", "user", null),
            (31, "F.CrtYd", "user", "F.Courtyard"),
            (29, "B.CrtYd", "user", "B.Courtyard"),
            (35, "F.Fab", "user", null),
            (33, "B.Fab", "user", null),
        ];
        foreach (var (ordinal, canonicalName, layerType, userName) in layers)
            yield return new KiCadPcbLayerDefinition
            {
                Ordinal = ordinal,
                CanonicalName = canonicalName,
                LayerType = layerType,
                UserName = userName,
            };
    }
}
