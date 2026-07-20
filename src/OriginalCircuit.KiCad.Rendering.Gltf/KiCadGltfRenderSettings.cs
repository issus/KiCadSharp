namespace OriginalCircuit.KiCad.Rendering.Gltf;

/// <summary>
/// Options controlling the glTF/GLB board export.
/// </summary>
/// <remarks>
/// This first version extrudes the board substrate (from the stitched Edge.Cuts outline) and the top
/// and bottom copper (zone fills and tracks). Component 3D models (.step/.wrl), inner copper layers,
/// vias, pads, solder mask, silkscreen, and internal board cutouts are not yet included.
/// </remarks>
public sealed class KiCadGltfRenderSettings
{
    /// <summary>Whether to extrude the FR-4 substrate. Default true.</summary>
    public bool IncludeSubstrate { get; set; } = true;

    /// <summary>Whether to extrude top/bottom copper (zone fills + tracks). Default true.</summary>
    public bool IncludeCopper { get; set; } = true;

    /// <summary>Board thickness (mm) used when the board defines none.</summary>
    public double FallbackBoardThicknessMm { get; set; } = 1.6;

    /// <summary>Copper layer thickness (mm) for the extruded slabs.</summary>
    public double CopperThicknessMm { get; set; } = 0.035;

    /// <summary>Chord tolerance (mm) for tessellating the board outline and any curved edges.</summary>
    public double ArcChordToleranceMm { get; set; } = 0.05;

    /// <summary>Substrate colour, ARGB (sRGB). Default a board green.</summary>
    public uint SubstrateColor { get; set; } = 0xFF12662A;

    /// <summary>Copper colour, ARGB (sRGB). Default an ENIG gold.</summary>
    public uint CopperColor { get; set; } = 0xFFD4AE51;
}
