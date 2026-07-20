namespace OriginalCircuit.KiCad.Connectivity;

/// <summary>
/// One line of a bill of materials: a group of components sharing the same value, footprint, and
/// populate state, with their reference designators collected.
/// </summary>
public sealed class KiCadBomLine
{
    internal KiCadBomLine(string value, string? footprint, IReadOnlyList<string> references, IReadOnlyDictionary<string, string> fields, bool dnp)
    {
        Value = value;
        Footprint = footprint;
        References = references;
        Fields = fields;
        Dnp = dnp;
    }

    /// <summary>The component value (e.g. <c>"10k"</c>, <c>"100nF"</c>, <c>"STM32F103"</c>).</summary>
    public string Value { get; }

    /// <summary>The footprint identifier (e.g. <c>"Resistor_SMD:R_0805_2012Metric"</c>), if known.</summary>
    public string? Footprint { get; }

    /// <summary>The reference designators in this line (e.g. <c>["R1", "R2", "R7"]</c>), sorted.</summary>
    public IReadOnlyList<string> References { get; }

    /// <summary>The number of components on this line.</summary>
    public int Quantity => References.Count;

    /// <summary>Additional fields shared by the line (datasheet, MPN, tolerance, …), keyed by field name.</summary>
    public IReadOnlyDictionary<string, string> Fields { get; }

    /// <summary>True when the components are marked Do-Not-Populate.</summary>
    public bool Dnp { get; }

    /// <inheritdoc />
    public override string ToString() =>
        $"{Value} ({Footprint}) x{Quantity}: {string.Join(", ", References)}{(Dnp ? " [DNP]" : "")}";
}

/// <summary>
/// A bill of materials: BOM lines plus the total distinct-component count.
/// </summary>
public sealed class KiCadBom
{
    internal KiCadBom(IReadOnlyList<KiCadBomLine> lines)
    {
        Lines = lines;
    }

    /// <summary>The BOM lines, one per distinct (value, footprint, populate) grouping.</summary>
    public IReadOnlyList<KiCadBomLine> Lines { get; }

    /// <summary>The total number of physical components across all lines (including DNP).</summary>
    public int TotalComponents => Lines.Sum(l => l.Quantity);

    /// <summary>The number of components that will actually be populated (excludes DNP lines).</summary>
    public int PopulatedComponents => Lines.Where(l => !l.Dnp).Sum(l => l.Quantity);
}
