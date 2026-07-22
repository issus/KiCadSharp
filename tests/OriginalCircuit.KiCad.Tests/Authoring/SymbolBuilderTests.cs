using FluentAssertions;
using OriginalCircuit.Eda.Enums;
using OriginalCircuit.KiCad.Models.Sch;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Authoring;

public class SymbolBuilderTests
{
    [Fact]
    public void Builder_HidesSubSymbolNaming()
    {
        KiCadSchComponent sym = KiCadSchComponent.Create("R")
            .WithReference("R")
            .WithValue("10k")
            .WithDescription("Resistor")
            .WithKeywords("resistor")
            .AddRectangle(-1.016, -2.54, 1.016, 2.54)
            .AddPin(p => p.WithNumber("1").WithName("~").At(0, 3.81).Length(1.27).Orient(PinOrientation.Down).Electrical(PinElectricalType.Passive))
            .AddPin(p => p.WithNumber("2").WithName("~").At(0, -3.81).Length(1.27).Orient(PinOrientation.Up).Electrical(PinElectricalType.Passive));

        sym.Name.Should().Be("R");
        // The caller never typed these; the builder created them.
        sym.SubSymbols.Select(s => s.Name).Should().Contain("R_0_1").And.Contain("R_1_1");
        sym.SubSymbols.Single(s => s.Name == "R_0_1").Rectangles.Should().HaveCount(1);
        sym.SubSymbols.Single(s => s.Name == "R_1_1").Pins.Should().HaveCount(2);
    }

    [Fact]
    public async Task Builder_RoundTripsThroughSymLib()
    {
        var lib = new KiCadSymLib { Version = 20231120, Generator = "kicad_symbol_editor" };
        lib.Add(KiCadSchComponent.Create("R")
            .WithReference("R").WithValue("R")
            .AddRectangle(-1.016, -2.54, 1.016, 2.54)
            .AddPin(p => p.WithNumber("1").At(0, 3.81).Orient(PinOrientation.Down))
            .AddPin(p => p.WithNumber("2").At(0, -3.81).Orient(PinOrientation.Up))
            .Build());

        using var ms = new MemoryStream();
        await SymLibWriter.WriteAsync(lib, ms);
        ms.Position = 0;
        var reloaded = await SymLibReader.ReadAsync(ms);

        reloaded.HasErrors.Should().BeFalse();
        var r = reloaded["R"]!;
        r.Name.Should().Be("R");
        // Pins are flattened onto the parent on read.
        r.Pins.Should().HaveCount(2);
        r.SubSymbols.Select(s => s.Name).Should().Contain("R_0_1").And.Contain("R_1_1");
    }

    [Fact]
    public void SymLib_AddSymbol_BuildsAndAdds()
    {
        var lib = new KiCadSymLib();
        lib.AddSymbol("R", s => s.WithReference("R").AddPin(p => p.WithNumber("1")))
           .AddSymbol("C", s => s.WithReference("C").AddPin(p => p.WithNumber("1")));

        lib.Count.Should().Be(2);
        lib.Contains("R").Should().BeTrue();
        lib["C"]!.Parameters.Single(p => p.Name == "Reference").Value.Should().Be("C");
    }

    [Fact]
    public void PowerSymbol_SetsFlagAndValue()
    {
        KiCadSchComponent gnd = KiCadSchComponent.Create("GND")
            .AsPower("GND")
            .AddPin(p => p.WithNumber("1").WithName("GND").Electrical(PinElectricalType.PowerIn));

        gnd.IsPower.Should().BeTrue();
        gnd.Parameters.Single(p => p.Name == "Reference").Value.Should().Be("#PWR");
        gnd.Parameters.Single(p => p.Name == "Value").Value.Should().Be("GND");
    }
}
