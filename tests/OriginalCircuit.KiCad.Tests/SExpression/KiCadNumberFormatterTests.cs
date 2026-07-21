using FluentAssertions;
using OriginalCircuit.KiCad.SExpression;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.SExpression;

/// <summary>
/// Validates <see cref="KiCadNumberFormatter"/> against KiCad's own FormatInternalUnits/FormatAngle
/// behaviour (%.10g general, %.10f-stripped for tiny magnitudes, "-0" for negative zero).
/// </summary>
public class KiCadNumberFormatterTests
{
    [Theory]
    // Zeros
    [InlineData(0.0, "0")]
    // Simple integers and metric values (trailing zeros stripped by %g)
    [InlineData(1.0, "1")]
    [InlineData(100.0, "100")]
    [InlineData(1.5, "1.5")]
    [InlineData(152.4, "152.4")]
    [InlineData(0.15, "0.15")]
    [InlineData(-1.27, "-1.27")]
    [InlineData(20231120.0, "20231120")]
    // Angles / ratios
    [InlineData(90.0, "90")]
    [InlineData(0.243902, "0.243902")]
    // 10-significant-digit boundary
    [InlineData(12345.6789, "12345.6789")]
    [InlineData(123456.789, "123456.789")]
    // Tiny-magnitude branch (<= 0.0001): fixed notation, no exponential
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00005, "0.00005")]
    [InlineData(0.000001, "0.000001")]
    [InlineData(0.0000001, "0.0000001")]
    // Just above the tiny threshold still uses %g fixed notation
    [InlineData(0.0002, "0.0002")]
    [InlineData(0.00015, "0.00015")]
    public void Format_MatchesKiCad(double value, string expected)
    {
        KiCadNumberFormatter.Format(value).Should().Be(expected);
    }

    [Fact]
    public void Format_NegativeZero_EmitsMinusZero()
    {
        KiCadNumberFormatter.Format(-0.0).Should().Be("-0");
    }

    [Fact]
    public void Format_RoundsToTenSignificantDigits()
    {
        // %.10g keeps 10 significant digits: 5 integer + 5 fractional here.
        KiCadNumberFormatter.Format(12345.678912).Should().Be("12345.67891");
    }

    [Fact]
    public void Format_LargeMagnitude_UsesExponential()
    {
        // Beyond 10 significant digits of integer magnitude, %g switches to exponential.
        KiCadNumberFormatter.Format(1e12).Should().Be("1e+12");
    }

    [Fact]
    public void Format_ReparsesToSameValueForTypicalCoordinates()
    {
        // Every formatted coordinate must parse back to (approximately) the same number.
        foreach (var v in new[] { 1.5, 152.4, 0.15, -1.27, 0.0001, 0.05, 99.99, 254.0, 0.635 })
        {
            var text = KiCadNumberFormatter.Format(v);
            double.Parse(text, System.Globalization.CultureInfo.InvariantCulture)
                .Should().BeApproximately(v, 1e-9);
        }
    }
}
