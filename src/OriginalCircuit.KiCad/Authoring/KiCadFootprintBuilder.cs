using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;

namespace OriginalCircuit.KiCad.Authoring;

/// <summary>
/// Fluent builder for a KiCad footprint (<c>.kicad_mod</c>). Obtain one via
/// <see cref="KiCadPcbComponent.Create(string)"/>, chain the <c>With*</c>/<c>Add*</c> calls, and
/// finish with <see cref="Build"/> (or the implicit conversion to <see cref="KiCadPcbComponent"/>).
/// </summary>
public sealed class KiCadFootprintBuilder
{
    private readonly KiCadPcbComponent _footprint;

    internal KiCadFootprintBuilder(string name)
    {
        _footprint = new KiCadPcbComponent
        {
            Name = name,
            LayerName = "F.Cu",
            Attributes = FootprintAttribute.Smd,
        };
    }

    /// <summary>Sets the footprint description.</summary>
    public KiCadFootprintBuilder WithDescription(string description)
    {
        _footprint.Description = description;
        return this;
    }

    /// <summary>Sets the footprint search tags/keywords.</summary>
    public KiCadFootprintBuilder WithTags(string tags)
    {
        _footprint.Tags = tags;
        return this;
    }

    /// <summary>Sets the footprint's placement layer (e.g. <c>"F.Cu"</c> or <c>"B.Cu"</c>).</summary>
    public KiCadFootprintBuilder OnLayer(string layer)
    {
        _footprint.LayerName = layer;
        return this;
    }

    /// <summary>Sets the footprint attributes (SMD/through-hole, exclude-from-BOM, DNP, …).</summary>
    public KiCadFootprintBuilder WithAttributes(FootprintAttribute attributes)
    {
        _footprint.Attributes = attributes;
        return this;
    }

    /// <summary>Adds a pad configured through a <see cref="KiCadPadBuilder"/>.</summary>
    public KiCadFootprintBuilder AddPad(Action<KiCadPadBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var pad = new KiCadPadBuilder();
        configure(pad);
        _footprint.AddPad(pad.Build());
        return this;
    }

    /// <summary>Adds a graphic line (e.g. silkscreen) between two millimetre points.</summary>
    public KiCadFootprintBuilder AddLine(double x1Mm, double y1Mm, double x2Mm, double y2Mm, double widthMm = 0.12, string layer = "F.SilkS")
    {
        _footprint.AddTrack(new KiCadPcbTrack
        {
            Start = new CoordPoint(Coord.FromMm(x1Mm), Coord.FromMm(y1Mm)),
            End = new CoordPoint(Coord.FromMm(x2Mm), Coord.FromMm(y2Mm)),
            Width = Coord.FromMm(widthMm),
            LayerName = layer,
        });
        return this;
    }

    /// <summary>Adds a text item (e.g. <c>"reference"</c>/<c>"value"</c>) at a millimetre position.</summary>
    public KiCadFootprintBuilder AddText(string type, string text, double xMm, double yMm, double heightMm = 1.0, string layer = "F.SilkS")
    {
        _footprint.AddText(new KiCadPcbText
        {
            TextType = type,
            Text = text,
            Location = new CoordPoint(Coord.FromMm(xMm), Coord.FromMm(yMm)),
            Height = Coord.FromMm(heightMm),
            LayerName = layer,
        });
        return this;
    }

    /// <summary>
    /// References an external 3D model (a <c>.step</c>/<c>.wrl</c> path) with optional offset (mm),
    /// per-axis scale, and rotation (degrees). KiCad stores the path, not embedded geometry.
    /// </summary>
    public KiCadFootprintBuilder Add3DModel(
        string path,
        (double X, double Y, double Z)? offsetMm = null,
        (double X, double Y, double Z)? scale = null,
        (double X, double Y, double Z)? rotationDeg = null)
    {
        var model = new KiCadPcb3DModel { Path = path };
        if (offsetMm is { } o)
        {
            model.Offset = new CoordPoint(Coord.FromMm(o.X), Coord.FromMm(o.Y));
            model.OffsetZ = o.Z;
        }
        if (scale is { } s)
        {
            model.ScaleX = s.X;
            model.ScaleY = s.Y;
            model.ScaleZ = s.Z;
        }
        if (rotationDeg is { } r)
        {
            model.RotationX = r.X;
            model.RotationY = r.Y;
            model.RotationZ = r.Z;
        }
        _footprint.Model3DList.Add(model);
        return this;
    }

    /// <summary>Returns the built footprint.</summary>
    public KiCadPcbComponent Build() => _footprint;

    /// <summary>Implicitly converts the builder to the footprint it has built.</summary>
    public static implicit operator KiCadPcbComponent(KiCadFootprintBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.Build();
    }
}
