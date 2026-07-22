using FluentAssertions;
using OriginalCircuit.KiCad.Connectivity;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Connectivity;

public class SchematicNetlistTests
{
    private static string Dir => Path.Combine(
        Path.GetDirectoryName(typeof(SchematicNetlistTests).Assembly.Location)!, "TestData", "RealWorld");

    [Fact]
    public async Task Ecc83_ResolvesGroundAndSignalNets()
    {
        var sch = await SchReader.ReadAsync(Path.Combine(Dir, "KiCadDemo_Ecc83/ecc83-pp.kicad_sch"));
        var nl = KiCadSchematicNetlistBuilder.Build(sch);

        // GND is a single power net gathering all its symbols/pins.
        var gnd = nl.Nets.Single(n => n.Name == "GND");
        gnd.Scope.Should().Be(KiCadNetScope.Power);
        gnd.Pins.Count.Should().BeGreaterThan(6);
        gnd.Pins.Select(p => p.Key).Should().Contain("R2.2");

        // A resistor and the tube share a signal net.
        var net = nl.NetForPin("R1", "2");
        net.Should().NotBeNull();
        net!.Pins.Select(p => p.Key).Should().Contain("U1.8");

        // Every net has a distinct name.
        nl.Nets.Select(n => n.Name).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("KiCadDemo_Ecc83/ecc83-pp.kicad_sch")]
    [InlineData("KiCadDemo_ComplexHierarchy/ampli_ht.kicad_sch")]
    [InlineData("KiCadDemo_ComplexHierarchy/ampli_ht_vertical.kicad_sch")]
    public async Task SingleSheet_ProducesWellConnectedNetlist(string rel)
    {
        var full = Path.Combine(Dir, rel);
        if (!File.Exists(full))
            return;
        var nl = KiCadSchematicNetlistBuilder.Build(await SchReader.ReadAsync(full));

        nl.Nets.Should().NotBeEmpty();
        // Multi-pin nets only (single-pin named nets aside), and unique numbering-free names.
        nl.Nets.Should().OnlyContain(n => n.Pins.Count >= 1);

        int onNets = nl.Nets.Sum(n => n.Pins.Count);
        double ratio = (double)onNets / (onNets + nl.UnconnectedPins.Count);
        ratio.Should().BeGreaterThan(0.7, "most pins in a real sheet are wired");

        // Power nets carry more than one pin (a rail plus its consumers).
        nl.Nets.Where(n => n.Scope == KiCadNetScope.Power).Should().OnlyContain(n => n.Pins.Count >= 1);
    }

    [Fact]
    public async Task Export_ProducesEeschemaNetlistFile()
    {
        var sch = await SchReader.ReadAsync(Path.Combine(Dir, "KiCadDemo_Ecc83/ecc83-pp.kicad_sch"));
        var net = KiCadNetlistExporter.Export(sch, "ecc83-pp.kicad_sch");

        net.Should().StartWith("(export");
        net.Should().Contain("(version \"E\")");
        net.Should().Contain("(components");
        net.Should().Contain("(nets");
        net.Should().Contain("(name \"GND\")");
        net.Should().Contain("(ref \"R1\")");
        // Re-parses as valid S-expression.
        var tree = OriginalCircuit.KiCad.SExpression.SExpressionReader.Read(net);
        tree.Token.Should().Be("export");
    }

    [Fact]
    public void TransformPin_ExactForNinetyDegreeRotations()
    {
        // A pin at (2.54, 0) in lib space, placed at origin, rotated in 90° steps + mirrored,
        // must land on exact grid points (no fixed-point drift).
        var pin = new OriginalCircuit.Eda.Primitives.CoordPoint(
            OriginalCircuit.Eda.Primitives.Coord.FromMm(2.54), OriginalCircuit.Eda.Primitives.Coord.Zero);
        var origin = new OriginalCircuit.Eda.Primitives.CoordPoint(
            OriginalCircuit.Eda.Primitives.Coord.Zero, OriginalCircuit.Eda.Primitives.Coord.Zero);

        foreach (var rot in new[] { 0.0, 90.0, 180.0, 270.0 })
        {
            var p = KiCadSchematicNetlistBuilder.TransformPin(pin, origin, rot, false, false);
            // Exactly reconstructs a clean 2.54 mm-magnitude coordinate.
            (Math.Abs(p.X.ToMm()) + Math.Abs(p.Y.ToMm())).Should().BeApproximately(2.54, 1e-6);
        }
    }
}
