using FluentAssertions;
using OriginalCircuit.KiCad.Connectivity;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Models.Sch;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Connectivity;

public class PcbNetlistAndBomTests
{
    private static KiCadPcbComponent Footprint(
        string reference, string value, string footprintName,
        FootprintAttribute attributes = FootprintAttribute.None,
        params (string Pad, int Net, string NetName)[] pads)
    {
        var c = new KiCadPcbComponent { Name = footprintName, Attributes = attributes };
        c.PropertyList.Add(new KiCadSchParameter { Name = "Reference", Value = reference });
        c.PropertyList.Add(new KiCadSchParameter { Name = "Value", Value = value });
        foreach (var (pad, net, netName) in pads)
            c.AddPad(new KiCadPcbPad { Designator = pad, Net = net, NetName = netName });
        return c;
    }

    // ── PCB netlist ───────────────────────────────────────────────────────────

    [Fact]
    public void PcbNetlist_GroupsPadsByNet()
    {
        var pcb = new KiCadPcb();
        pcb.AddNet(0, "");
        pcb.AddNet(1, "VCC");
        pcb.AddNet(2, "GND");
        pcb.AddComponent(Footprint("R1", "10k", "R_0805", pads: [("1", 1, "VCC"), ("2", 2, "GND")]));
        pcb.AddComponent(Footprint("R2", "10k", "R_0805", pads: [("1", 1, "VCC"), ("2", 0, "")]));

        var netlist = KiCadPcbNetlistBuilder.Build(pcb);

        netlist.Nets.Should().HaveCount(2);
        var vcc = netlist.Nets.Single(n => n.Name == "VCC");
        vcc.Pins.Select(p => p.Key).Should().BeEquivalentTo(["R1.1", "R2.1"]);
        vcc.Number.Should().Be(1);
        vcc.Scope.Should().Be(KiCadNetScope.Global);

        netlist.Nets.Single(n => n.Name == "GND").Pins.Should().ContainSingle(p => p.Key == "R1.2");

        // R2 pad 2 has net 0 -> unconnected.
        netlist.UnconnectedPins.Should().ContainSingle(p => p.Key == "R2.2");
        netlist.NetForPin("R1", "1")!.Name.Should().Be("VCC");
    }

    [Fact]
    public void PcbNetlist_SkipsPowerFlagPseudoComponents()
    {
        var pcb = new KiCadPcb();
        pcb.AddNet(1, "GND");
        pcb.AddComponent(Footprint("#PWR01", "GND", "power:GND", pads: [("1", 1, "GND")]));
        pcb.AddComponent(Footprint("U1", "MCU", "QFN", pads: [("5", 1, "GND")]));

        var netlist = KiCadPcbNetlistBuilder.Build(pcb);

        netlist.Nets.Single(n => n.Name == "GND").Pins.Select(p => p.Key).Should().BeEquivalentTo(["U1.5"]);
    }

    [Fact]
    public void PcbNetlist_AutoNamedNet_HasAutoScope()
    {
        var pcb = new KiCadPcb();
        pcb.AddNet(3, "Net-(U1-Pad3)");
        pcb.AddComponent(Footprint("U1", "MCU", "QFN", pads: [("3", 3, "Net-(U1-Pad3)")]));

        var net = KiCadPcbNetlistBuilder.Build(pcb).Nets.Single();
        net.Scope.Should().Be(KiCadNetScope.Auto);
        net.IsNamedExplicitly.Should().BeFalse();
    }

    // ── BOM ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Bom_GroupsByValueAndFootprint_SortsReferencesNaturally()
    {
        var pcb = new KiCadPcb();
        pcb.AddComponent(Footprint("R10", "10k", "R_0805"));
        pcb.AddComponent(Footprint("R2", "10k", "R_0805"));
        pcb.AddComponent(Footprint("R1", "10k", "R_0805"));
        pcb.AddComponent(Footprint("C1", "100nF", "C_0603"));

        var bom = KiCadBomBuilder.FromBoard(pcb);

        var resistors = bom.Lines.Single(l => l.Value == "10k");
        resistors.Quantity.Should().Be(3);
        resistors.References.Should().Equal("R1", "R2", "R10"); // natural order, not R1,R10,R2
        resistors.Footprint.Should().Be("R_0805");
        bom.Lines.Should().HaveCount(2);
        bom.TotalComponents.Should().Be(4);
    }

    [Fact]
    public void Bom_SeparatesDnp_AndSkipsExcludedAndPseudo()
    {
        var pcb = new KiCadPcb();
        pcb.AddComponent(Footprint("R1", "10k", "R_0805"));
        pcb.AddComponent(Footprint("R2", "10k", "R_0805", FootprintAttribute.Dnp));
        pcb.AddComponent(Footprint("R3", "10k", "R_0805", FootprintAttribute.ExcludeFromBom));
        pcb.AddComponent(Footprint("#PWR1", "GND", "power:GND"));

        var bom = KiCadBomBuilder.FromBoard(pcb);

        // R3 excluded, #PWR1 pseudo -> gone. R1 populated, R2 DNP -> two lines.
        bom.Lines.Should().HaveCount(2);
        bom.Lines.Should().ContainSingle(l => !l.Dnp && l.References.SequenceEqual(new[] { "R1" }));
        bom.Lines.Should().ContainSingle(l => l.Dnp && l.References.SequenceEqual(new[] { "R2" }));
        bom.PopulatedComponents.Should().Be(1);
        bom.TotalComponents.Should().Be(2);
    }

    [Fact]
    public void Bom_CollectsExtraFields()
    {
        var c = Footprint("U1", "STM32", "QFN48");
        c.PropertyList.Add(new KiCadSchParameter { Name = "MPN", Value = "STM32F103C8T6" });
        var pcb = new KiCadPcb();
        pcb.AddComponent(c);

        var line = KiCadBomBuilder.FromBoard(pcb).Lines.Single();
        line.Fields.Should().ContainKey("MPN").WhoseValue.Should().Be("STM32F103C8T6");
        line.Fields.Should().NotContainKey("Reference");
        line.Fields.Should().NotContainKey("Value");
    }

    // ── Real-world consistency ─────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(RealWorldPcbs))]
    public async Task RealWorldBoard_NetlistIsConsistent(string relativePath)
    {
        var pcb = await PcbReader.ReadAsync(Path.Combine(TestDataDir, relativePath));
        var netlist = KiCadPcbNetlistBuilder.Build(pcb);

        // Every net has at least one pin and a distinct number.
        netlist.Nets.Should().OnlyContain(n => n.Pins.Count > 0);
        netlist.Nets.Select(n => n.Number).Should().OnlyHaveUniqueItems();

        // Total connected pins == pads with net>0 on real (non-pseudo, referenced) components.
        int expectedPins = pcb.Components.OfType<KiCadPcbComponent>()
            .Where(c => c.Properties.Any(p => p.Name == "Reference" && !p.Value.StartsWith('#')))
            .SelectMany(c => c.Pads.OfType<KiCadPcbPad>())
            .Count(p => p.Net > 0 && !string.IsNullOrEmpty(p.Designator));
        netlist.Nets.Sum(n => n.Pins.Count).Should().Be(expectedPins);
    }

    [Theory]
    [MemberData(nameof(RealWorldPcbs))]
    public async Task RealWorldBoard_BomHasLines(string relativePath)
    {
        var pcb = await PcbReader.ReadAsync(Path.Combine(TestDataDir, relativePath));
        int placed = pcb.Components.OfType<KiCadPcbComponent>()
            .Count(c => c.Properties.Any(p => p.Name == "Reference" && !p.Value.StartsWith('#')));
        if (placed == 0)
            return;

        var bom = KiCadBomBuilder.FromBoard(pcb);
        bom.Lines.Should().NotBeEmpty();
        bom.TotalComponents.Should().BeLessThanOrEqualTo(placed); // excludes ExcludeFromBom/BoardOnly
        bom.Lines.Should().OnlyContain(l => l.Quantity > 0);
    }

    private static string TestDataDir => Path.Combine(
        Path.GetDirectoryName(typeof(PcbNetlistAndBomTests).Assembly.Location)!, "TestData", "RealWorld");

    public static IEnumerable<object[]> RealWorldPcbs()
    {
        if (!Directory.Exists(TestDataDir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(TestDataDir, "*.kicad_pcb", SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(TestDataDir, f)];
    }
}
