using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Models;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Serialization;

namespace OriginalCircuit.KiCad.Models.Pcb;

using OriginalCircuit.KiCad.Models;

/// <summary>
/// KiCad PCB document (<c>.kicad_pcb</c>), implementing <see cref="IPcbDocument"/>.
/// </summary>
public sealed class KiCadPcb : IPcbDocument
{
    private readonly List<KiCadPcbComponent> _components = [];

    private readonly List<KiCadPcbPad> _pads = [];
    private readonly List<KiCadPcbVia> _vias = [];
    private readonly List<KiCadPcbTrack> _tracks = [];
    private readonly List<KiCadPcbArc> _arcs = [];
    private readonly List<KiCadPcbText> _texts = [];
    private readonly List<KiCadPcbRegion> _regions = [];
    private readonly List<(int Number, string Name)> _nets = [];
    private readonly List<KiCadDiagnostic> _diagnostics = [];
    private readonly List<KiCadPcbGraphicLine> _graphicLines = [];
    private readonly List<KiCadPcbGraphicArc> _graphicArcs = [];
    private readonly List<KiCadPcbGraphicCircle> _graphicCircles = [];
    private readonly List<KiCadPcbGraphicRect> _graphicRects = [];
    private readonly List<KiCadPcbGraphicPoly> _graphicPolys = [];
    private readonly List<KiCadPcbGraphicBezier> _graphicBeziers = [];
    private readonly List<KiCadPcbZone> _zones = [];
    private readonly List<KiCadPcbNetClass> _netClasses = [];
    private readonly List<KiCadPcbGroup> _groups = [];
    private readonly List<KiCadPcbDimension> _dimensions = [];
    private readonly List<KiCadPcbGeneratedElement> _generatedElements = [];
    private readonly List<KiCadPcbTarget> _targets = [];
    private readonly List<KiCadPcbTextBox> _textBoxes = [];
    private readonly List<KiCadPcbImage> _images = [];
    private readonly List<object> _boardElementOrder = [];
    private readonly List<KiCadPcbLayerDefinition> _layerDefinitions = [];
    private readonly List<KeyValuePair<string, string>> _properties = [];

    /// <summary>
    /// Gets the file format version number.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Gets the generator name.
    /// </summary>
    public string? Generator { get; set; }

    /// <summary>
    /// Gets the generator version.
    /// </summary>
    public string? GeneratorVersion { get; set; }

    /// <summary>
    /// Gets or sets whether the generator value was a bare symbol (unquoted) in the source file.
    /// When true, the writer emits <c>(generator pcbnew)</c>; when false, <c>(generator "pcbnew")</c>.
    /// </summary>
    public bool GeneratorIsSymbol { get; set; }

    /// <summary>
    /// Gets or sets whether embedded fonts are enabled (KiCad 8+).
    /// Null means the token was not present in the source file.
    /// </summary>
    public bool? EmbeddedFonts { get; set; }

    /// <summary>
    /// Gets the diagnostics collected during parsing.
    /// </summary>
    public IReadOnlyList<KiCadDiagnostic> Diagnostics => _diagnostics;
    internal List<KiCadDiagnostic> DiagnosticList => _diagnostics;

    /// <summary>Returns true if any diagnostic has Error severity.</summary>
    public bool HasErrors => _diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <inheritdoc />
    public IReadOnlyList<IPcbComponent> Components => _components;
    internal List<KiCadPcbComponent> ComponentList => _components;

    /// <inheritdoc />
    public IReadOnlyList<IPcbPad> Pads => _pads;
    internal List<KiCadPcbPad> PadList => _pads;

    /// <inheritdoc />
    public IReadOnlyList<IPcbVia> Vias => _vias;
    internal List<KiCadPcbVia> ViaList => _vias;

    /// <inheritdoc />
    public IReadOnlyList<IPcbTrack> Tracks => _tracks;
    internal List<KiCadPcbTrack> TrackList => _tracks;

    /// <inheritdoc />
    public IReadOnlyList<IPcbArc> Arcs => _arcs;
    internal List<KiCadPcbArc> ArcList => _arcs;

    /// <inheritdoc />
    public IReadOnlyList<IPcbText> Texts => _texts;
    internal List<KiCadPcbText> TextList => _texts;

    /// <inheritdoc />
    public IReadOnlyList<IPcbRegion> Regions => _regions;
    internal List<KiCadPcbRegion> RegionList => _regions;

    /// <summary>
    /// Gets the net definitions as a list of (number, name) tuples.
    /// </summary>
    public IReadOnlyList<(int Number, string Name)> Nets => _nets;
    internal List<(int Number, string Name)> NetList => _nets;

    /// <summary>
    /// Gets the board-level graphic lines.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicLine> GraphicLines => _graphicLines;
    internal List<KiCadPcbGraphicLine> GraphicLineList => _graphicLines;

    /// <summary>
    /// Gets the board-level graphic arcs.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicArc> GraphicArcs => _graphicArcs;
    internal List<KiCadPcbGraphicArc> GraphicArcList => _graphicArcs;

    /// <summary>
    /// Gets the board-level graphic circles.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicCircle> GraphicCircles => _graphicCircles;
    internal List<KiCadPcbGraphicCircle> GraphicCircleList => _graphicCircles;

    /// <summary>
    /// Gets the board-level graphic rectangles.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicRect> GraphicRects => _graphicRects;
    internal List<KiCadPcbGraphicRect> GraphicRectList => _graphicRects;

    /// <summary>
    /// Gets the board-level graphic polygons.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicPoly> GraphicPolys => _graphicPolys;
    internal List<KiCadPcbGraphicPoly> GraphicPolyList => _graphicPolys;

    /// <summary>
    /// Gets the board-level graphic bezier curves.
    /// </summary>
    public IReadOnlyList<KiCadPcbGraphicBezier> GraphicBeziers => _graphicBeziers;
    internal List<KiCadPcbGraphicBezier> GraphicBezierList => _graphicBeziers;

    /// <summary>
    /// Gets the zone definitions.
    /// </summary>
    public IReadOnlyList<KiCadPcbZone> Zones => _zones;
    internal List<KiCadPcbZone> ZoneList => _zones;

    /// <summary>
    /// Gets the net class definitions.
    /// </summary>
    public IReadOnlyList<KiCadPcbNetClass> NetClasses => _netClasses;
    internal List<KiCadPcbNetClass> NetClassList => _netClasses;

    /// <summary>
    /// Gets all board-level elements (graphics, segments, vias, arcs, texts, zones)
    /// in their original parse order. Used by the writer for round-trip ordering fidelity.
    /// Each entry is one of: <see cref="KiCadPcbGraphicLine"/>, <see cref="KiCadPcbGraphicArc"/>,
    /// <see cref="KiCadPcbGraphicCircle"/>, <see cref="KiCadPcbGraphicRect"/>,
    /// <see cref="KiCadPcbGraphicPoly"/>, <see cref="KiCadPcbGraphicBezier"/>,
    /// <see cref="KiCadPcbTrack"/>, <see cref="KiCadPcbVia"/>, <see cref="KiCadPcbArc"/>,
    /// <see cref="KiCadPcbText"/>, or <see cref="KiCadPcbZone"/>.
    /// </summary>
    public IReadOnlyList<object> BoardElementOrder => _boardElementOrder;
    internal List<object> BoardElementOrderList => _boardElementOrder;

    /// <summary>
    /// Gets the board thickness.
    /// </summary>
    public Coord BoardThickness { get; set; }

    /// <summary>Gets the layer definitions.</summary>
    public IReadOnlyList<KiCadPcbLayerDefinition> LayerDefinitions => _layerDefinitions;
    internal List<KiCadPcbLayerDefinition> LayerDefinitionList => _layerDefinitions;

    /// <summary>Gets or sets the paper size.</summary>
    public string? Paper { get; set; }
    /// <summary>Gets or sets the paper width for custom sizes.</summary>
    public double? PaperWidth { get; set; }
    /// <summary>Gets or sets the paper height for custom sizes.</summary>
    public double? PaperHeight { get; set; }
    /// <summary>Gets or sets whether paper is portrait.</summary>
    public bool PaperPortrait { get; set; }

    /// <summary>Gets or sets the title block.</summary>
    public KiCadTitleBlock? TitleBlock { get; set; }
    /// <summary>Gets or sets the setup section.</summary>
    public KiCadPcbSetup? Setup { get; set; }

    /// <summary>Gets the board-level properties.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Properties => _properties;
    internal List<KeyValuePair<string, string>> PropertyList => _properties;

    /// <summary>Gets the board-level groups.</summary>
    public IReadOnlyList<KiCadPcbGroup> Groups => _groups;
    internal List<KiCadPcbGroup> GroupList => _groups;

    /// <summary>Gets the board-level dimensions.</summary>
    public IReadOnlyList<KiCadPcbDimension> Dimensions => _dimensions;
    internal List<KiCadPcbDimension> DimensionList => _dimensions;

    /// <summary>Gets the board-level generated elements.</summary>
    public IReadOnlyList<KiCadPcbGeneratedElement> GeneratedElements => _generatedElements;
    internal List<KiCadPcbGeneratedElement> GeneratedElementList => _generatedElements;

    /// <summary>Gets the board-level targets.</summary>
    public IReadOnlyList<KiCadPcbTarget> Targets => _targets;
    internal List<KiCadPcbTarget> TargetList => _targets;

    /// <summary>Gets the board-level text boxes.</summary>
    public IReadOnlyList<KiCadPcbTextBox> TextBoxes => _textBoxes;
    internal List<KiCadPcbTextBox> TextBoxList => _textBoxes;

    /// <summary>Gets the board-level images.</summary>
    public IReadOnlyList<KiCadPcbImage> Images => _images;
    internal List<KiCadPcbImage> ImageList => _images;

    /// <summary>Gets or sets whether legacy teardrops were present in the general section.</summary>
    public bool LegacyTeardrops { get; set; }
    /// <summary>Gets or sets whether the legacy_teardrops token was present.</summary>
    public bool HasLegacyTeardrops { get; set; }

    /// <summary>Gets or sets the embedded files.</summary>
    public KiCadEmbeddedFiles? EmbeddedFiles { get; set; }

    /// <inheritdoc />
    /// <remarks>This property is computed on each access. Cache the result if accessing repeatedly.</remarks>
    public CoordRect Bounds
    {
        get
        {
            var rect = CoordRect.Empty;
            foreach (var c in Components) rect = rect.Union(c.Bounds);
            foreach (var t in Tracks) rect = rect.Union(t.Bounds);
            foreach (var v in Vias) rect = rect.Union(v.Bounds);
            foreach (var a in Arcs) rect = rect.Union(a.Bounds);
            return rect;
        }
    }

    /// <inheritdoc />
    public void AddComponent(IPcbComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component is not KiCadPcbComponent kcomp)
            throw new ArgumentException($"Expected {nameof(KiCadPcbComponent)}", nameof(component));
        _components.Add(kcomp);
    }

    /// <inheritdoc />
    public bool RemoveComponent(IPcbComponent component) => component is KiCadPcbComponent kcomp && _components.Remove(kcomp);

    /// <inheritdoc />
    public void AddPad(IPcbPad pad)
    {
        ArgumentNullException.ThrowIfNull(pad);
        if (pad is not KiCadPcbPad kpad)
            throw new ArgumentException($"Expected {nameof(KiCadPcbPad)}", nameof(pad));
        _pads.Add(kpad);
    }

    /// <inheritdoc />
    public bool RemovePad(IPcbPad pad) => pad is KiCadPcbPad kpad && _pads.Remove(kpad);

    /// <inheritdoc />
    public void AddVia(IPcbVia via)
    {
        ArgumentNullException.ThrowIfNull(via);
        if (via is not KiCadPcbVia kvia)
            throw new ArgumentException($"Expected {nameof(KiCadPcbVia)}", nameof(via));
        _vias.Add(kvia);
    }

    /// <inheritdoc />
    public bool RemoveVia(IPcbVia via) => via is KiCadPcbVia kvia && _vias.Remove(kvia);

    /// <inheritdoc />
    public void AddTrack(IPcbTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track is not KiCadPcbTrack ktrack)
            throw new ArgumentException($"Expected {nameof(KiCadPcbTrack)}", nameof(track));
        _tracks.Add(ktrack);
    }

    /// <inheritdoc />
    public bool RemoveTrack(IPcbTrack track) => track is KiCadPcbTrack ktrack && _tracks.Remove(ktrack);

    /// <inheritdoc />
    public void AddArc(IPcbArc arc)
    {
        ArgumentNullException.ThrowIfNull(arc);
        if (arc is not KiCadPcbArc karc)
            throw new ArgumentException($"Expected {nameof(KiCadPcbArc)}", nameof(arc));
        _arcs.Add(karc);
    }

    /// <inheritdoc />
    public bool RemoveArc(IPcbArc arc) => arc is KiCadPcbArc karc && _arcs.Remove(karc);

    /// <inheritdoc />
    public void AddText(IPcbText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text is not KiCadPcbText ktext)
            throw new ArgumentException($"Expected {nameof(KiCadPcbText)}", nameof(text));
        _texts.Add(ktext);
    }

    /// <inheritdoc />
    public bool RemoveText(IPcbText text) => text is KiCadPcbText ktext && _texts.Remove(ktext);

    /// <inheritdoc />
    public void AddRegion(IPcbRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (region is not KiCadPcbRegion kregion)
            throw new ArgumentException($"Expected {nameof(KiCadPcbRegion)}", nameof(region));
        _regions.Add(kregion);
    }

    /// <inheritdoc />
    public bool RemoveRegion(IPcbRegion region) => region is KiCadPcbRegion kregion && _regions.Remove(kregion);

    /// <summary>
    /// Adds a net definition.
    /// </summary>
    public void AddNet(int number, string name) => _nets.Add((number, name));

    /// <summary>
    /// Removes a net definition by number.
    /// </summary>
    public bool RemoveNet(int number) => _nets.RemoveAll(n => n.Number == number) > 0;

    /// <summary>
    /// Stitches the board's <c>Edge.Cuts</c> geometry into a physical board outline: an outer
    /// boundary ring plus any interior cutouts, with arcs, circles, and curves tessellated to chords.
    /// Falls back to the geometry bounding rectangle when no closed edge loop can be formed.
    /// </summary>
    /// <param name="chordToleranceMm">Maximum chord deviation when tessellating curved edges, in millimetres.</param>
    /// <returns>The stitched outline (never null; check <see cref="KiCadBoardOutline.IsEmpty"/>).</returns>
    public KiCadBoardOutline GetBoardOutline(double chordToleranceMm = 0.05)
        => KiCadBoardOutline.Build(this, chordToleranceMm);

    /// <inheritdoc />
    public async ValueTask SaveAsync(string path, SaveOptions? options = null, CancellationToken ct = default)
    {
        await PcbWriter.WriteAsync(this, path, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask SaveAsync(Stream stream, SaveOptions? options = null, CancellationToken ct = default)
    {
        await PcbWriter.WriteAsync(this, stream, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>No resources to dispose in the current implementation. Included for API consistency.</remarks>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
