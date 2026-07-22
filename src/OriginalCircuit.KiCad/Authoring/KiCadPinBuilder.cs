using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Sch;

namespace OriginalCircuit.KiCad.Authoring;

/// <summary>
/// Fluent builder for a schematic symbol pin. Obtain one via <see cref="KiCadSymbolBuilder.AddPin"/>.
/// </summary>
public sealed class KiCadPinBuilder
{
    private readonly KiCadSchPin _pin = new()
    {
        ElectricalType = PinElectricalType.Passive,
        Orientation = PinOrientation.Right,
        Length = Coord.FromMm(2.54),
        Name = "~",
        Designator = "",
    };

    /// <summary>Sets the pin name (use <c>"~"</c> for an unnamed pin).</summary>
    public KiCadPinBuilder WithName(string name)
    {
        _pin.Name = name;
        return this;
    }

    /// <summary>Sets the pin number/designator.</summary>
    public KiCadPinBuilder WithNumber(string number)
    {
        _pin.Designator = number;
        return this;
    }

    /// <summary>Positions the pin's connection point (mm).</summary>
    public KiCadPinBuilder At(double xMm, double yMm)
    {
        _pin.Location = new CoordPoint(Coord.FromMm(xMm), Coord.FromMm(yMm));
        return this;
    }

    /// <summary>Sets the pin length (mm).</summary>
    public KiCadPinBuilder Length(double mm)
    {
        _pin.Length = Coord.FromMm(mm);
        return this;
    }

    /// <summary>Sets the pin's electrical type (input, output, power-in, …).</summary>
    public KiCadPinBuilder Electrical(PinElectricalType type)
    {
        _pin.ElectricalType = type;
        return this;
    }

    /// <summary>Sets the direction the pin points away from the symbol body.</summary>
    public KiCadPinBuilder Orient(PinOrientation orientation)
    {
        _pin.Orientation = orientation;
        return this;
    }

    /// <summary>Sets the pin's graphic style (line, inverted, clock, …).</summary>
    public KiCadPinBuilder GraphicStyle(PinGraphicStyle style)
    {
        _pin.GraphicStyle = style;
        return this;
    }

    internal KiCadSchPin Build() => _pin;
}
