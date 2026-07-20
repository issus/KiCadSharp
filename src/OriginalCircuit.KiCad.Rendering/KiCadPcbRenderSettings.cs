namespace OriginalCircuit.KiCad.Rendering;

/// <summary>
/// Options controlling how a full board is rendered by
/// <see cref="KiCadPcbRenderer.RenderDocument"/> and the board-level <c>RenderBoardAsync</c> entry points.
/// </summary>
public sealed class KiCadPcbRenderSettings
{
    /// <summary>Whether to fill the board substrate (the stitched Edge.Cuts outline). Default true.</summary>
    public bool DrawSubstrate { get; set; } = true;

    /// <summary>The substrate (FR-4) fill colour, ARGB. Default a dark board green.</summary>
    public uint SubstrateColor { get; set; } = 0xFF1B4D2E;

    /// <summary>The colour used to fill board cutouts/slots (should match the canvas), ARGB.</summary>
    public uint CutoutColor { get; set; } = 0xFF0A140A;

    /// <summary>Whether to stroke the Edge.Cuts board outline on top of everything. Default true.</summary>
    public bool DrawEdgeOutline { get; set; } = true;

    /// <summary>The Edge.Cuts outline stroke colour, ARGB. Default board-edge yellow.</summary>
    public uint EdgeColor { get; set; } = 0xFFD9B310;

    /// <summary>
    /// Optional predicate deciding which layers are drawn (by canonical layer name, e.g. <c>"F.Cu"</c>).
    /// Return true to include the layer. When null, all layers are drawn.
    /// </summary>
    public Func<string?, bool>? LayerFilter { get; set; }

    /// <summary>Chord tolerance (mm) used when stitching the board outline for the substrate.</summary>
    public double OutlineChordToleranceMm { get; set; } = 0.05;

    internal bool ShowLayer(string? layerName) => LayerFilter?.Invoke(layerName) ?? true;
}
