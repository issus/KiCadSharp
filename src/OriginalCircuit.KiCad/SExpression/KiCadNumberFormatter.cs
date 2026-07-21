using System.Globalization;

namespace OriginalCircuit.KiCad.SExpression;

/// <summary>
/// Reproduces KiCad's own number formatting for S-expression output, so numbers can be serialized
/// canonically from typed values without echoing (replaying) the original file text.
/// </summary>
/// <remarks>
/// <para>
/// This mirrors KiCad's <c>EDA_UNIT_UTILS::FormatInternalUnits</c> / <c>FormatAngle</c>
/// (<c>common/eda_units.cpp</c>): a value is formatted with C's <c>%.10g</c> (10 significant digits,
/// general notation, trailing zeros stripped), except that a tiny non-zero magnitude (|v| ≤ 0.0001)
/// is formatted with fixed <c>%.10f</c> and stripped of trailing zeros — which keeps very small values
/// out of exponential notation. KiCad emits <c>-0</c> for negative zero.
/// </para>
/// <para>
/// KiCad stores coordinates as integer nanometres and prints the exact millimetre value; callers pass
/// the millimetre (or plain) value and this produces the identical text.
/// </para>
/// </remarks>
public static class KiCadNumberFormatter
{
    private const int SignificantDigits = 10;
    private const double TinyThreshold = 0.0001;

    /// <summary>
    /// Formats a value exactly as KiCad's <c>FormatInternalUnits</c>/<c>FormatAngle</c> would
    /// (used for coordinates in millimetres, angles in degrees, ratios, and other doubles).
    /// </summary>
    public static string Format(double value)
    {
        if (double.IsNaN(value))
            return "0";
        if (double.IsInfinity(value))
            return value > 0 ? "inf" : "-inf";

        // KiCad prints negative zero as "-0".
        if (value == 0.0)
            return double.IsNegative(value) ? "-0" : "0";

        if (Math.Abs(value) <= TinyThreshold)
        {
            // Fixed 10-decimal, then strip trailing zeros and any trailing '.'.
            var fixedText = value.ToString("F10", CultureInfo.InvariantCulture);
            fixedText = TrimFraction(fixedText);
            return fixedText;
        }

        return FormatG(value, SignificantDigits);
    }

    /// <summary>
    /// C-style <c>%.Pg</c>: general format with <paramref name="precision"/> significant digits,
    /// fixed notation when the decimal exponent is in [-4, precision), exponential otherwise, with
    /// trailing zeros stripped.
    /// </summary>
    private static string FormatG(double value, int precision)
    {
        if (precision < 1)
            precision = 1;

        // Recover the base-10 exponent robustly via a normalized exponential rendering, avoiding
        // log10 rounding pitfalls at exact powers of ten.
        string normalized = Math.Abs(value).ToString("E" + (precision - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        int eIndex = normalized.IndexOf('E');
        int exponent = int.Parse(normalized.AsSpan(eIndex + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        if (exponent < -4 || exponent >= precision)
        {
            // Exponential form: d.ddd…e±XX (lowercase e, at least two exponent digits), zeros stripped.
            string mantissa = normalized[..eIndex];
            mantissa = TrimFraction(mantissa);
            string sign = exponent < 0 ? "-" : "+";
            string expDigits = Math.Abs(exponent).ToString(CultureInfo.InvariantCulture);
            if (expDigits.Length < 2)
                expDigits = "0" + expDigits;
            return $"{mantissa}e{sign}{expDigits}";
        }

        int decimals = precision - 1 - exponent;
        if (decimals < 0)
            decimals = 0;
        string text = value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return TrimFraction(text);
    }

    private static string TrimFraction(string text)
    {
        if (!text.Contains('.', StringComparison.Ordinal))
            return text;
        text = text.TrimEnd('0');
        if (text.EndsWith('.'))
            text = text[..^1];
        return text;
    }
}
