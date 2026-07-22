using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Sch;

namespace OriginalCircuit.KiCad.Authoring;

/// <summary>
/// Fluent builder for a KiCad schematic symbol. Obtain one via <see cref="KiCadSchComponent.Create(string)"/>.
/// </summary>
/// <remarks>
/// Hides KiCad's <c>&lt;name&gt;_&lt;unit&gt;_&lt;bodyStyle&gt;</c> sub-symbol convention: body graphics go to the
/// common <c>&lt;name&gt;_0_1</c> sub-symbol and pins go to the unit-1 <c>&lt;name&gt;_1_1</c> sub-symbol, so callers
/// never type those names. The result round-trips through <see cref="Serialization.SymLibWriter"/> unchanged.
/// </remarks>
public sealed class KiCadSymbolBuilder
{
    private readonly KiCadSchComponent _symbol;
    private readonly KiCadSchComponent _graphics; // <name>_0_1 (common to all units)
    private readonly KiCadSchComponent _pinsUnit; // <name>_1_1 (unit 1 electrical)
    private double _propertyY;

    internal KiCadSymbolBuilder(string name)
    {
        _symbol = new KiCadSchComponent { Name = name, InBom = true, OnBoard = true, PartCount = 1 };
        _graphics = new KiCadSchComponent { Name = $"{name}_0_1" };
        _pinsUnit = new KiCadSchComponent { Name = $"{name}_1_1" };
        _symbol.SubSymbolList.Add(_graphics);
        _symbol.SubSymbolList.Add(_pinsUnit);
        SetProperty("Reference", "U", 0);
        SetProperty("Value", name, 1);
        SetProperty("Footprint", "", 2, visible: false);
        SetProperty("Datasheet", "", 3, visible: false);
    }

    private void SetProperty(string name, string value, int? id, bool visible = true)
    {
        var existing = _symbol.ParameterList.Find(p => p.Name == name);
        if (existing is not null)
        {
            existing.Value = value;
            return;
        }
        _symbol.ParameterList.Add(new KiCadSchParameter
        {
            Name = name,
            Value = value,
            Id = id,
            IsVisible = visible,
            Location = new CoordPoint(Coord.Zero, Coord.FromMm(_propertyY -= 2.54)),
        });
    }

    /// <summary>Sets the human-readable description.</summary>
    public KiCadSymbolBuilder WithDescription(string description)
    {
        _symbol.Description = description;
        return this;
    }

    /// <summary>Sets the reference designator prefix (e.g. <c>"R"</c>, <c>"U"</c>).</summary>
    public KiCadSymbolBuilder WithReference(string prefix)
    {
        SetProperty("Reference", prefix, 0);
        return this;
    }

    /// <summary>Sets the default value shown on the symbol.</summary>
    public KiCadSymbolBuilder WithValue(string value)
    {
        SetProperty("Value", value, 1);
        return this;
    }

    /// <summary>Sets the default footprint assignment.</summary>
    public KiCadSymbolBuilder WithFootprint(string footprint)
    {
        SetProperty("Footprint", footprint, 2, visible: false);
        return this;
    }

    /// <summary>Sets the datasheet URL.</summary>
    public KiCadSymbolBuilder WithDatasheet(string datasheet)
    {
        SetProperty("Datasheet", datasheet, 3, visible: false);
        return this;
    }

    /// <summary>Sets the search keywords (<c>ki_keywords</c>).</summary>
    public KiCadSymbolBuilder WithKeywords(string keywords)
    {
        SetProperty("ki_keywords", keywords, null, visible: false);
        return this;
    }

    /// <summary>Sets the footprint filter patterns (<c>ki_fp_filters</c>).</summary>
    public KiCadSymbolBuilder WithFootprintFilter(string filter)
    {
        SetProperty("ki_fp_filters", filter, null, visible: false);
        return this;
    }

    /// <summary>Sets whether the symbol appears in the BOM.</summary>
    public KiCadSymbolBuilder InBom(bool value = true)
    {
        _symbol.InBom = value;
        return this;
    }

    /// <summary>Sets whether the symbol is placed on the board.</summary>
    public KiCadSymbolBuilder OnBoard(bool value = true)
    {
        _symbol.OnBoard = value;
        return this;
    }

    /// <summary>Marks the symbol as a power symbol supplying the given net name.</summary>
    public KiCadSymbolBuilder AsPower(string netName)
    {
        _symbol.IsPower = true;
        WithReference("#PWR");
        WithValue(netName);
        return this;
    }

    /// <summary>Adds a pin configured through a <see cref="KiCadPinBuilder"/>.</summary>
    public KiCadSymbolBuilder AddPin(Action<KiCadPinBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var pb = new KiCadPinBuilder();
        configure(pb);
        _pinsUnit.PinList.Add(pb.Build());
        return this;
    }

    /// <summary>Adds a rectangle body outline (mm), by two opposite corners.</summary>
    public KiCadSymbolBuilder AddRectangle(double x1Mm, double y1Mm, double x2Mm, double y2Mm, double lineWidthMm = 0.254)
    {
        _graphics.RectangleList.Add(new KiCadSchRectangle
        {
            Corner1 = new CoordPoint(Coord.FromMm(x1Mm), Coord.FromMm(y1Mm)),
            Corner2 = new CoordPoint(Coord.FromMm(x2Mm), Coord.FromMm(y2Mm)),
            LineWidth = Coord.FromMm(lineWidthMm),
        });
        return this;
    }

    /// <summary>Adds a circle body element (mm).</summary>
    public KiCadSymbolBuilder AddCircle(double centerXMm, double centerYMm, double radiusMm, double lineWidthMm = 0.254)
    {
        _graphics.CircleList.Add(new KiCadSchCircle
        {
            Center = new CoordPoint(Coord.FromMm(centerXMm), Coord.FromMm(centerYMm)),
            Radius = Coord.FromMm(radiusMm),
            LineWidth = Coord.FromMm(lineWidthMm),
        });
        return this;
    }

    /// <summary>Returns the built symbol.</summary>
    public KiCadSchComponent Build() => _symbol;

    /// <summary>Implicitly converts the builder to the symbol it has built.</summary>
    public static implicit operator KiCadSchComponent(KiCadSymbolBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.Build();
    }
}
