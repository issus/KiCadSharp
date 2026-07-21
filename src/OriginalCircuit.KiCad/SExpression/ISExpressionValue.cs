namespace OriginalCircuit.KiCad.SExpression;

/// <summary>
/// A value within an S-expression (string, number, or symbol/token).
/// </summary>
public interface ISExpressionValue { }

/// <summary>
/// A double-quoted string value in an S-expression.
/// </summary>
/// <param name="Value">The string content (without surrounding quotes).</param>
public sealed record SExprString(string Value) : ISExpressionValue
{
    /// <inheritdoc />
    public override string ToString() => $"\"{Value}\"";
}

/// <summary>
/// A numeric value in an S-expression. Serialized canonically via <see cref="KiCadNumberFormatter"/>,
/// reproducing KiCad's own number formatting from the typed <see cref="Value"/> — no original-text
/// replay.
/// </summary>
/// <param name="Value">The numeric value as a double.</param>
public sealed record SExprNumber(double Value) : ISExpressionValue
{
    /// <inheritdoc />
    public override string ToString() => FormatNumber(Value);

    /// <summary>
    /// Returns the S-expression representation of this number, formatted the way KiCad would.
    /// </summary>
    public string ToSExpression() => FormatNumber(Value);

    /// <summary>
    /// Formats a number exactly as KiCad does (see <see cref="KiCadNumberFormatter"/>).
    /// </summary>
    internal static string FormatNumber(double value) => KiCadNumberFormatter.Format(value);
}

/// <summary>
/// An unquoted symbol/token value in an S-expression (e.g., "yes", "no", layer names).
/// </summary>
/// <param name="Value">The symbol text.</param>
public sealed record SExprSymbol(string Value) : ISExpressionValue
{
    /// <inheritdoc />
    public override string ToString() => Value;
}
