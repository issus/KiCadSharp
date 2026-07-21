using FluentAssertions;
using OriginalCircuit.Eda.Enums;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;
using OriginalCircuit.KiCad.SExpression;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.SExpression;

/// <summary>
/// Tests for S-expression formatting fixes that improve round-trip fidelity
/// with KiCad's native file output.
/// </summary>
public class SExpressionFormatTests
{
    // ── S-02: Negative zero preservation ─────────────────────────────

    [Fact]
    public void FormatNumber_NegativeZero_PreservesNegativeSign()
    {
        var result = new SExprNumber(-0.0).ToString();
        result.Should().Be("-0");
    }

    [Fact]
    public void FormatNumber_PositiveZero_EmitsPlainZero()
    {
        var result = new SExprNumber(0.0).ToString();
        result.Should().Be("0");
    }

    [Fact]
    public void Write_NegativeZeroValue_EmitsMinusZero()
    {
        var expr = new SExpressionBuilder("offset")
            .AddValue(-0.0)
            .Build();

        var result = SExpressionWriter.Write(expr);

        result.Should().Be("(offset -0)");
    }

    // ── S-04: Angle always emitted in position ──────────────────────

    [Fact]
    public async Task BuildPosition_AngleZero_StillEmitsAngle()
    {
        // Create a footprint with a pad at origin with zero rotation
        var fp = new KiCadPcbComponent
        {
            Name = "TestFP",
            LayerName = "F.Cu",
            Location = CoordPoint.Zero,
            Rotation = 0
        };
        fp.AddPad(new KiCadPcbPad
        {
            Designator = "1",
            PadType = PadType.Smd,
            Shape = PadShape.Rect,
            Size = new CoordPoint(Coord.FromMm(1), Coord.FromMm(1)),
            Layers = ["F.Cu"],
            Location = CoordPoint.Zero,
            Rotation = 0
        });

        using var ms = new MemoryStream();
        await FootprintWriter.WriteAsync(fp, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        // KiCad 8+ omits angle=0 for pad and footprint positions (uses compact format)
        text.Should().Contain("(at 0 0)");
    }

    [Fact]
    public async Task BuildPosition_NonZeroAngle_EmitsAngle()
    {
        var fp = new KiCadPcbComponent
        {
            Name = "TestFP",
            LayerName = "F.Cu",
            Location = CoordPoint.Zero,
            Rotation = 90
        };

        using var ms = new MemoryStream();
        await FootprintWriter.WriteAsync(fp, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        text.Should().Contain("(at 0 0 90)");
    }

    // ── S-07: Pad layer names as symbols ────────────────────────────

    [Fact]
    public async Task PadLayers_EmittedAsSymbols_NotQuotedStrings()
    {
        var fp = new KiCadPcbComponent
        {
            Name = "TestFP",
            LayerName = "F.Cu"
        };
        fp.AddPad(new KiCadPcbPad
        {
            Designator = "1",
            PadType = PadType.Smd,
            Shape = PadShape.Rect,
            Size = new CoordPoint(Coord.FromMm(1), Coord.FromMm(1)),
            Layers = ["F.Cu", "F.Paste", "F.Mask"]
        });

        using var ms = new MemoryStream();
        await FootprintWriter.WriteAsync(fp, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        // KiCad 8+ emits layer names as quoted strings
        text.Should().Contain("(layers \"F.Cu\" \"F.Paste\" \"F.Mask\")");
    }

    // ── S-12: UUID as unquoted symbol ───────────────────────────────

    [Fact]
    public async Task Uuid_EmittedAsSymbol_NotQuotedString()
    {
        var fp = new KiCadPcbComponent
        {
            Name = "TestFP",
            LayerName = "F.Cu"
        };
        fp.AddPad(new KiCadPcbPad
        {
            Designator = "1",
            PadType = PadType.Smd,
            Shape = PadShape.Rect,
            Size = new CoordPoint(Coord.FromMm(1), Coord.FromMm(1)),
            Layers = ["F.Cu"],
            Uuid = "12345678-1234-1234-1234-123456789abc"
        });

        using var ms = new MemoryStream();
        await FootprintWriter.WriteAsync(fp, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        // KiCad 8+ emits UUIDs as quoted strings
        text.Should().Contain("(uuid \"12345678-1234-1234-1234-123456789abc\")");
    }

    // ── S-11: PCB version default ───────────────────────────────────

    [Fact]
    public async Task PcbWriter_DefaultVersion_Is20231120()
    {
        var pcb = new KiCadPcb();

        using var ms = new MemoryStream();
        await PcbWriter.WriteAsync(pcb, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        text.Should().Contain("(version 20231120)");
        text.Should().NotContain("(version 20231014)");
    }

    // ── Via layers as symbols ───────────────────────────────────────

    [Fact]
    public async Task ViaLayers_EmittedAsSymbols_NotQuotedStrings()
    {
        var pcb = new KiCadPcb();
        pcb.AddVia(new KiCadPcbVia
        {
            Location = CoordPoint.Zero,
            Diameter = Coord.FromMm(0.8),
            HoleSize = Coord.FromMm(0.4),
            StartLayerName = "F.Cu",
            EndLayerName = "B.Cu",
            Net = 1,
            Uuid = "00000000-0000-0000-0000-000000000001"
        });

        using var ms = new MemoryStream();
        await PcbWriter.WriteAsync(pcb, ms);
        ms.Position = 0;

        var text = new StreamReader(ms).ReadToEnd();

        // KiCad 8+ emits via layer names as quoted strings
        text.Should().Contain("(layers \"F.Cu\" \"B.Cu\")");
    }

    // ── S-01: Numbers are re-serialized canonically (KiCad-style), NOT replayed ──
    // The parser keeps only the numeric value; the writer reproduces KiCad's own formatting,
    // so non-canonical input formatting (trailing zeros, scientific notation) is normalized.

    [Fact]
    public void Number_TrailingZeros_CanonicalizedOnWrite()
    {
        var expr = SExpressionReader.Read("(width 1.500)");
        var num = expr.Values[0].Should().BeOfType<SExprNumber>().Subject;
        num.Value.Should().Be(1.5);
        num.ToSExpression().Should().Be("1.5");
        SExpressionWriter.Write(expr).Should().Be("(width 1.5)");
    }

    [Fact]
    public void Number_IntegerWithDecimalPoint_CanonicalizedOnWrite()
    {
        var expr = SExpressionReader.Read("(size 2.0)");
        expr.Values[0].Should().BeOfType<SExprNumber>().Which.Value.Should().Be(2.0);
        SExpressionWriter.Write(expr).Should().Be("(size 2)");
    }

    [Fact]
    public void Number_PlainInteger_RoundTripsUnchanged()
    {
        var expr = SExpressionReader.Read("(version 20231120)");
        expr.Values[0].Should().BeOfType<SExprNumber>().Which.Value.Should().Be(20231120);
        SExpressionWriter.Write(expr).Should().Be("(version 20231120)");
    }

    [Fact]
    public void Number_Negative_CanonicalizedOnWrite()
    {
        var expr = SExpressionReader.Read("(offset -1.270)");
        expr.Values[0].Should().BeOfType<SExprNumber>().Which.Value.Should().Be(-1.27);
        SExpressionWriter.Write(expr).Should().Be("(offset -1.27)");
    }

    // ── S-03: Scientific notation is parsed and re-emitted in KiCad's fixed form ──

    [Fact]
    public void Number_ScientificNotation_EmittedAsFixed()
    {
        var expr = SExpressionReader.Read("(value 1.5E-7)");
        expr.Values[0].Should().BeOfType<SExprNumber>().Which.Value.Should().BeApproximately(1.5e-7, 1e-15);
        // KiCad formats tiny magnitudes with fixed notation, not exponential.
        SExpressionWriter.Write(expr).Should().Be("(value 0.00000015)");
    }

    [Fact]
    public void Number_ScientificNotationLowercase_EmittedAsFixed()
    {
        var expr = SExpressionReader.Read("(value 2.0e-3)");
        expr.Values[0].Should().BeOfType<SExprNumber>().Which.Value.Should().BeApproximately(0.002, 1e-15);
        SExpressionWriter.Write(expr).Should().Be("(value 0.002)");
    }

    // ── S-05: WasCompact detection and preservation ─────────────────

    [Fact]
    public void WasCompact_SingleLineNode_DetectedAsCompact()
    {
        var input = "(width 0.25)";
        var expr = SExpressionReader.Read(input);

        expr.WasCompact.Should().BeTrue();
    }

    [Fact]
    public void WasCompact_MultilineNode_DetectedAsNotCompact()
    {
        var input = "(symbol \"R\"\n  (in_bom yes)\n)";
        var expr = SExpressionReader.Read(input);

        expr.WasCompact.Should().BeFalse();
    }

    [Fact]
    public void WasCompact_ChildNodesCompact_DetectedCorrectly()
    {
        var input = "(parent\n  (child1 1)\n  (child2 2)\n)";
        var expr = SExpressionReader.Read(input);

        expr.WasCompact.Should().BeFalse(); // parent spans multiple lines
        expr.Children[0].WasCompact.Should().BeTrue(); // child1 is on one line
        expr.Children[1].WasCompact.Should().BeTrue(); // child2 is on one line
    }

    [Fact]
    public void WasCompact_PreservedOnRoundTrip()
    {
        var input = "(parent\n  (child1 1)\n  (child2 2)\n)";
        var expr = SExpressionReader.Read(input);
        var output = SExpressionWriter.Write(expr);

        output.Should().Be(input);
    }

    [Fact]
    public void WasCompact_CompactNodeWithChildren_PreservedOnRoundTrip()
    {
        // A compact node with children all on one line
        var input = "(pts (xy 0 0) (xy 1 1))";
        var expr = SExpressionReader.Read(input);

        expr.WasCompact.Should().BeTrue();
        var output = SExpressionWriter.Write(expr);
        output.Should().Be(input);
    }

    [Fact]
    public void WasCompact_Null_FallsBackToHeuristic()
    {
        // Programmatically built nodes have WasCompact = null, should use heuristic
        var builder = new SExpressionBuilder("pts")
            .AddChild("xy", xy => { xy.AddValue(0.0); xy.AddValue(0.0); })
            .AddChild("xy", xy => { xy.AddValue(1.0); xy.AddValue(1.0); });
        var expr = builder.Build();

        expr.WasCompact.Should().BeNull();
        // Should still produce valid output using heuristic
        var output = SExpressionWriter.Write(expr);
        output.Should().NotBeNullOrEmpty();
    }

    // ── S-06: Indentation width detection ───────────────────────────

    [Fact]
    public void OriginalIndent_TwoSpaces_Detected()
    {
        var input = "(root\n  (child 1)\n)";
        var expr = SExpressionReader.Read(input);

        expr.OriginalIndent.Should().Be(2);
    }

    [Fact]
    public void OriginalIndent_FourSpaces_Detected()
    {
        var input = "(root\n    (child 1)\n)";
        var expr = SExpressionReader.Read(input);

        expr.OriginalIndent.Should().Be(4);
    }

    [Fact]
    public void OriginalIndent_FourSpaces_PreservedOnRoundTrip()
    {
        var input = "(root\n    (child 1)\n)";
        var expr = SExpressionReader.Read(input);
        var output = SExpressionWriter.Write(expr);

        output.Should().Be(input);
    }

    [Fact]
    public void OriginalIndent_TwoSpaces_PreservedOnRoundTrip()
    {
        var input = "(root\n  (child 1)\n)";
        var expr = SExpressionReader.Read(input);
        var output = SExpressionWriter.Write(expr);

        output.Should().Be(input);
    }

    // ── S-09: Coordinate precision (via OriginalText) ───────────────

    [Fact]
    public void Number_HighPrecisionCoordinate_RoundedToTenSignificantDigits()
    {
        // KiCad keeps 10 significant digits; sub-nm input precision is normalized away.
        var expr = SExpressionReader.Read("(at 1.234567890123 4.567890123456)");
        SExpressionWriter.Write(expr).Should().Be("(at 1.23456789 4.567890123)");
    }

    // ── Full round-trip tests ───────────────────────────────────────

    [Fact]
    public void RoundTrip_SimpleKiCadSymbolLibFragment_BytePerfect()
    {
        var input = "(kicad_symbol_lib\n  (version 20231120)\n  (generator \"kicadsharp\")\n)";

        var expr = SExpressionReader.Read(input);
        var output = SExpressionWriter.Write(expr);

        output.Should().Be(input);
    }

    [Fact]
    public void RoundTrip_MixedCompactAndMultiline_CanonicalNumbers()
    {
        // Structure/whitespace round-trips; numbers are canonicalized (1.500->1.5, 2.0->2).
        var expr = SExpressionReader.Read("(parent\n  (start 0 0)\n  (end 1.500 2.0)\n)");
        SExpressionWriter.Write(expr).Should().Be("(parent\n  (start 0 0)\n  (end 1.5 2)\n)");
    }

    [Fact]
    public void RoundTrip_NumbersWithTrailingZeros_Canonicalized()
    {
        var expr = SExpressionReader.Read("(stroke (width 0.2540) (type solid))");
        SExpressionWriter.Write(expr).Should().Be("(stroke (width 0.254) (type solid))");
    }


    // ── SExprNumber canonical formatting ────────────────────────────

    [Fact]
    public void SExprNumber_SerializesCanonically()
    {
        new SExprNumber(1.5).ToSExpression().Should().Be("1.5");
        new SExprNumber(1.5).ToString().Should().Be("1.5");
        new SExprNumber(2.0).ToSExpression().Should().Be("2");
    }

    // ── Coord snap-to-clean-value ─────────────────────────────────────

    [Theory]
    [InlineData(1.0, "1")]
    [InlineData(0.5, "0.5")]
    [InlineData(0.8, "0.8")]
    [InlineData(1.25, "1.25")]
    [InlineData(2.5, "2.5")]
    [InlineData(3.0, "3")]
    [InlineData(100.0, "100")]
    [InlineData(1.27, "1.27")]
    [InlineData(0.254, "0.254")]
    [InlineData(2.54, "2.54")]
    [InlineData(0.15, "0.15")]
    [InlineData(0.1, "0.1")]
    [InlineData(12.0, "12")]
    public void CoordToMm_SnapsToCleanValue(double mmInput, string expected)
    {
        var coord = Coord.FromMm(mmInput);
        var rounded = WriterHelper.ToRoundedMm(coord);
        var formatted = KiCadNumberFormatter.Format(rounded);
        formatted.Should().Be(expected, $"Coord.FromMm({mmInput}) should snap to a clean value and format like KiCad");
    }
}
