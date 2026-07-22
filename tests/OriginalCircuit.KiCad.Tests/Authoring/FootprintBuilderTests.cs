using FluentAssertions;
using OriginalCircuit.Eda.Enums;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Authoring;

public class FootprintBuilderTests
{
    [Fact]
    public void Builder_ProducesExpectedFootprint()
    {
        KiCadPcbComponent fp = KiCadPcbComponent.Create("R_0805_2012Metric")
            .WithDescription("Resistor SMD 0805")
            .WithTags("resistor 0805")
            .WithAttributes(FootprintAttribute.Smd)
            .AddPad(p => p.Designator("1").At(-0.9125, 0).Size(1.025, 1.4).RoundRect(25).Smd().Net(1, "VCC"))
            .AddPad(p => p.Designator("2").At(0.9125, 0).Size(1.025, 1.4).RoundRect(25).Smd().Net(2, "GND"))
            .AddText("reference", "REF**", 0, -1.65)
            .AddText("value", "R_0805", 0, 1.65, layer: "F.Fab")
            .AddLine(-0.261, -0.71, 0.261, -0.71);

        fp.Name.Should().Be("R_0805_2012Metric");
        fp.Description.Should().Be("Resistor SMD 0805");
        fp.Attributes.Should().Be(FootprintAttribute.Smd);
        fp.Pads.Should().HaveCount(2);

        var pad1 = (KiCadPcbPad)fp.Pads[0];
        pad1.Designator.Should().Be("1");
        pad1.Shape.Should().Be(PadShape.RoundRect);
        pad1.RoundRectRatio.Should().BeApproximately(0.25, 1e-9);
        pad1.Layers.Should().BeEquivalentTo(["F.Cu", "F.Paste", "F.Mask"]);
        pad1.Net.Should().Be(1);

        fp.Texts.Should().HaveCount(2);
        fp.Tracks.Should().HaveCount(1);
    }

    [Fact]
    public void ThroughHolePad_DefaultsLayersAndDrill()
    {
        KiCadPcbComponent fp = KiCadPcbComponent.Create("Pin")
            .AddPad(p => p.Designator("1").At(0, 0).Size(1.7, 1.7).Circle().ThroughHole(1.0));

        var pad = (KiCadPcbPad)fp.Pads[0];
        pad.PadType.Should().Be(PadType.ThruHole);
        pad.HoleSize.ToMm().Should().BeApproximately(1.0, 1e-4); // Coord fixed-point grid is ~2.54 nm
        pad.Layers.Should().BeEquivalentTo(["*.Cu", "*.Mask"]);
    }

    [Fact]
    public void FootprintLibrary_AddFootprint_BuildsAndAdds()
    {
        var lib = new KiCadFootprintLibrary();
        lib.AddFootprint("R_0805", f => f.AddPad(p => p.Designator("1").At(-0.9, 0).Size(1, 1.4).Smd()))
           .AddFootprint("C_0603", f => f.AddPad(p => p.Designator("1").At(-0.8, 0).Size(0.9, 0.95).Smd()));

        lib.Count.Should().Be(2);
        lib.Contains("R_0805").Should().BeTrue();
        lib["C_0603"]!.Pads.Should().HaveCount(1);
    }

    [Fact]
    public async Task Builder_RoundTripsThroughWriterAndReader()
    {
        KiCadPcbComponent fp = KiCadPcbComponent.Create("C_0603_1608Metric")
            .WithDescription("Capacitor SMD 0603")
            .AddPad(p => p.Designator("1").At(-0.775, 0).Size(0.9, 0.95).Rect().Smd())
            .AddPad(p => p.Designator("2").At(0.775, 0).Size(0.9, 0.95).Rect().Smd())
            .Add3DModel("${KICAD9_3DMODEL_DIR}/Capacitor_SMD.3dshapes/C_0603_1608Metric.wrl");

        using var ms = new MemoryStream();
        await FootprintWriter.WriteAsync(fp, ms);
        ms.Position = 0;
        var reloaded = await FootprintReader.ReadAsync(ms);

        reloaded.Name.Should().Be("C_0603_1608Metric");
        reloaded.Description.Should().Be("Capacitor SMD 0603");
        reloaded.Pads.Should().HaveCount(2);
        reloaded.Models3D.Should().ContainSingle(m => m.Path.EndsWith("C_0603_1608Metric.wrl"));
    }
}
