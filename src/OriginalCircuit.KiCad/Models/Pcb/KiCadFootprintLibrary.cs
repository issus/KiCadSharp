using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Models;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;

namespace OriginalCircuit.KiCad.Models.Pcb;

/// <summary>
/// A KiCad footprint library, implementing <see cref="IPcbLibrary"/>.
/// </summary>
/// <remarks>
/// <para>
/// Unlike Altium's single-file <c>.PcbLib</c>, a KiCad footprint library is a <c>.pretty</c>
/// <em>directory</em> containing one <c>.kicad_mod</c> file per footprint. This type models that
/// directory as an in-memory collection of footprints: <see cref="LoadAsync(string, CancellationToken)"/>
/// reads every <c>*.kicad_mod</c> in a directory, and <see cref="SaveAsync(string, SaveOptions?, CancellationToken)"/>
/// writes each footprint back out as an individual file.
/// </para>
/// <para>
/// Because a directory has no single-stream representation, the <see cref="ILibrary.SaveAsync(Stream, SaveOptions?, CancellationToken)"/>
/// overload throws <see cref="NotSupportedException"/> (see <c>docs/adr/0001-pretty-library-stream-save.md</c>).
/// </para>
/// </remarks>
public sealed class KiCadFootprintLibrary : IPcbLibrary
{
    private readonly List<KiCadPcbComponent> _components = [];
    private readonly List<KiCadDiagnostic> _diagnostics = [];

    /// <summary>
    /// Gets or sets the source <c>.pretty</c> directory this library was loaded from, if any.
    /// </summary>
    public string? DirectoryPath { get; set; }

    /// <summary>
    /// Gets the diagnostics collected while loading footprints (for example, a footprint file that
    /// failed to parse). Individual parse failures are recorded here rather than aborting the load.
    /// </summary>
    public IReadOnlyList<KiCadDiagnostic> Diagnostics => _diagnostics;
    internal List<KiCadDiagnostic> DiagnosticList => _diagnostics;

    /// <summary>Returns true if any diagnostic has Error severity.</summary>
    public bool HasErrors => _diagnostics.Exists(d => d.Severity == DiagnosticSeverity.Error);

    /// <inheritdoc />
    public IReadOnlyList<KiCadPcbComponent> Components => _components;

    /// <inheritdoc />
    IReadOnlyList<IPcbComponent> ILibrary<IPcbComponent>.Components => _components;

    /// <inheritdoc />
    public IReadOnlyList<IComponent> AllComponents => _components;

    /// <inheritdoc />
    public int Count => _components.Count;

    /// <inheritdoc />
    public KiCadPcbComponent? this[string name] => _components.Find(c => c.Name == name);

    /// <inheritdoc />
    IPcbComponent? ILibrary<IPcbComponent>.this[string name] => this[name];

    /// <inheritdoc />
    public bool Contains(string name) => _components.Exists(c => c.Name == name);

    /// <inheritdoc />
    public bool Remove(string name) => _components.RemoveAll(c => c.Name == name) > 0;

    /// <inheritdoc />
    public void Add(IPcbComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component is KiCadPcbComponent kc)
            _components.Add(kc);
        else
            throw new ArgumentException("Component must be a KiCadPcbComponent.", nameof(component));
    }

    /// <summary>
    /// Adds a KiCad footprint to the library.
    /// </summary>
    /// <param name="component">The footprint to add.</param>
    public void Add(KiCadPcbComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        _components.Add(component);
    }

    /// <summary>
    /// Fluently authors a footprint and adds it to the library.
    /// </summary>
    /// <param name="name">The footprint name.</param>
    /// <param name="configure">Configures the footprint via its builder.</param>
    /// <returns>This library, for chaining.</returns>
    public KiCadFootprintLibrary AddFootprint(string name, Action<Authoring.KiCadFootprintBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = KiCadPcbComponent.Create(name);
        configure(builder);
        _components.Add(builder.Build());
        return this;
    }

    /// <summary>
    /// Loads all <c>*.kicad_mod</c> footprints from a <c>.pretty</c> directory.
    /// </summary>
    /// <param name="directory">Path to the <c>.pretty</c> directory.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The loaded library.</returns>
    /// <exception cref="DirectoryNotFoundException">If <paramref name="directory"/> does not exist.</exception>
    public static async ValueTask<KiCadFootprintLibrary> LoadAsync(string directory, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Footprint library directory not found: {directory}");

        var lib = new KiCadFootprintLibrary { DirectoryPath = directory };
        foreach (var file in Directory.EnumerateFiles(directory, "*.kicad_mod").OrderBy(f => f, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var fp = await FootprintReader.ReadAsync(file, ct).ConfigureAwait(false);
                lib._components.Add(fp);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lib._diagnostics.Add(new KiCadDiagnostic(
                    DiagnosticSeverity.Error,
                    $"Failed to load footprint '{Path.GetFileName(file)}': {ex.Message}",
                    file));
            }
        }
        return lib;
    }

    /// <summary>
    /// Writes every footprint to a <c>.pretty</c> directory, one <c>.kicad_mod</c> file per footprint
    /// (named after the footprint). The directory is created if it does not exist.
    /// </summary>
    /// <param name="path">Path to the target <c>.pretty</c> directory.</param>
    /// <param name="options">Reserved for future use.</param>
    /// <param name="ct">Cancellation token.</param>
    public async ValueTask SaveAsync(string path, SaveOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        Directory.CreateDirectory(path);
        foreach (var component in _components)
        {
            ct.ThrowIfCancellationRequested();
            var fileName = SanitizeFileName(component.Name) + ".kicad_mod";
            await FootprintWriter.WriteAsync(component, Path.Combine(path, fileName), ct).ConfigureAwait(false);
        }
        DirectoryPath = path;
    }

    /// <summary>
    /// Not supported: a <c>.pretty</c> library is a directory of files with no single-stream form.
    /// Use <see cref="SaveAsync(string, SaveOptions?, CancellationToken)"/> with a directory path instead.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public ValueTask SaveAsync(Stream stream, SaveOptions? options = null, CancellationToken ct = default)
        => throw new NotSupportedException(
            "A KiCad .pretty footprint library is a directory of .kicad_mod files and cannot be saved to a " +
            "single stream. Use SaveAsync(string directoryPath) instead, or write individual footprints with " +
            "FootprintWriter.WriteAsync.");

    /// <inheritdoc />
    /// <remarks>No resources to dispose in the current implementation. Included for API consistency.</remarks>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "footprint";
        var invalid = Path.GetInvalidFileNameChars();
        return string.Join("_", name.Split(invalid, StringSplitOptions.None));
    }
}
