using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;

namespace OriginalCircuit.KiCad.Authoring;

/// <summary>
/// Fluent builder for a footprint pad. Encapsulates the layer-list defaulting and the
/// corner-radius→<c>roundrect_rratio</c> conversion that authors would otherwise repeat by hand.
/// Obtain one via <see cref="KiCadFootprintBuilder.AddPad"/>.
/// </summary>
public sealed class KiCadPadBuilder
{
    private static readonly string[] SmdLayers = ["F.Cu", "F.Paste", "F.Mask"];
    private static readonly string[] ThtLayers = ["*.Cu", "*.Mask"];

    private readonly KiCadPcbPad _pad = new()
    {
        Shape = PadShape.RoundRect,
        PadType = PadType.Smd,
        Layers = SmdLayers,
    };

    /// <summary>Sets the pad designator (e.g. <c>"1"</c>, <c>"A7"</c>).</summary>
    public KiCadPadBuilder Designator(string designator)
    {
        _pad.Designator = designator;
        return this;
    }

    /// <summary>Positions the pad at (x, y) millimetres, optionally rotated (degrees).</summary>
    public KiCadPadBuilder At(double xMm, double yMm, double rotationDeg = 0)
    {
        _pad.Location = new CoordPoint(Coord.FromMm(xMm), Coord.FromMm(yMm));
        _pad.Rotation = rotationDeg;
        return this;
    }

    /// <summary>Sets the pad size in millimetres.</summary>
    public KiCadPadBuilder Size(double widthMm, double heightMm)
    {
        _pad.Size = new CoordPoint(Coord.FromMm(widthMm), Coord.FromMm(heightMm));
        return this;
    }

    /// <summary>Sets the pad shape explicitly.</summary>
    public KiCadPadBuilder Shape(PadShape shape)
    {
        _pad.Shape = shape;
        return this;
    }

    /// <summary>Makes the pad a circle.</summary>
    public KiCadPadBuilder Circle() => Shape(PadShape.Circle);

    /// <summary>Makes the pad a rectangle.</summary>
    public KiCadPadBuilder Rect() => Shape(PadShape.Rect);

    /// <summary>Makes the pad an oval/stadium.</summary>
    public KiCadPadBuilder Oval() => Shape(PadShape.Oval);

    /// <summary>Makes the pad a rounded rectangle with the given corner radius (percent of the shorter side).</summary>
    public KiCadPadBuilder RoundRect(double cornerPercent = 25) => CornerRadius(cornerPercent);

    /// <summary>
    /// Sets a rounded-rectangle corner radius as a percentage of the shorter side, translating it to
    /// KiCad's <c>roundrect_rratio</c> (radius ÷ shorter-side, clamped to 0..0.5).
    /// </summary>
    public KiCadPadBuilder CornerRadius(double percentOfShorterSide)
    {
        _pad.Shape = PadShape.RoundRect;
        _pad.RoundRectRatio = Math.Clamp(percentOfShorterSide / 100.0, 0.0, 0.5);
        _pad.HasRoundRectRatio = true;
        _pad.CornerRadiusPercentage = (int)Math.Round(percentOfShorterSide);
        return this;
    }

    /// <summary>
    /// Marks the pad as surface-mount, defaulting its layers to F.Cu/F.Paste/F.Mask when none are given.
    /// </summary>
    public KiCadPadBuilder Smd(params string[] layers)
    {
        _pad.PadType = PadType.Smd;
        _pad.HoleSize = Coord.Zero;
        _pad.Layers = layers.Length > 0 ? layers : SmdLayers;
        return this;
    }

    /// <summary>
    /// Marks the pad as through-hole with the given drill diameter (mm), defaulting its layers to
    /// *.Cu/*.Mask when none are given.
    /// </summary>
    public KiCadPadBuilder ThroughHole(double drillMm, params string[] layers)
    {
        _pad.PadType = PadType.ThruHole;
        _pad.HoleSize = Coord.FromMm(drillMm);
        _pad.Layers = layers.Length > 0 ? layers : ThtLayers;
        return this;
    }

    /// <summary>Assigns the pad to a net.</summary>
    public KiCadPadBuilder Net(int number, string name)
    {
        _pad.Net = number;
        _pad.NetName = name;
        return this;
    }

    internal KiCadPcbPad Build() => _pad;
}
