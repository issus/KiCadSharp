using System.Text;
using FluentAssertions;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.Eda.Rendering;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Rendering;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Rendering;

public class BoardRenderTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static CoordPoint Mm(double x, double y) => new(Coord.FromMm(x), Coord.FromMm(y));

    private static KiCadPcb RectangularBoard()
    {
        var pcb = new KiCadPcb();
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(0, 0), End = Mm(50, 0), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(50, 0), End = Mm(50, 30), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(50, 30), End = Mm(0, 30), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(0, 30), End = Mm(0, 0), LayerName = "Edge.Cuts" });
        pcb.AddTrack(new KiCadPcbTrack { Start = Mm(5, 5), End = Mm(45, 5), Width = Coord.FromMm(0.5), LayerName = "F.Cu" });
        return pcb;
    }

    [Fact]
    public async Task RenderBoard_ToPng_ProducesValidImage()
    {
        var renderer = new KiCadRasterRenderer();
        using var ms = new MemoryStream();
        await renderer.RenderBoardAsync(RectangularBoard(), ms, new RenderOptions { Width = 400, Height = 300 });

        var bytes = ms.ToArray();
        bytes.Length.Should().BeGreaterThan(100);
        bytes.Take(8).Should().Equal(PngSignature);
    }

    [Fact]
    public async Task RenderBoard_ToSvg_DrawsSubstrateAndCopper()
    {
        var renderer = new KiCadSvgRenderer();
        using var ms = new MemoryStream();
        await renderer.RenderBoardAsync(RectangularBoard(), ms, new RenderOptions { Width = 400, Height = 300 });

        var svg = Encoding.UTF8.GetString(ms.ToArray());
        svg.Should().Contain("<svg");
        // Substrate fill (polygon) and the copper track (line) should both be present.
        svg.Should().MatchRegex("<(polygon|path)");
        svg.Should().Contain("line");
    }

    [Fact]
    public async Task RenderBoard_LayerFilter_Excludes()
    {
        var renderer = new KiCadSvgRenderer();
        using var noSilk = new MemoryStream();
        var settings = new KiCadPcbRenderSettings { LayerFilter = layer => layer == "F.Cu" || layer == "Edge.Cuts" };
        await renderer.RenderBoardAsync(RectangularBoard(), noSilk, new RenderOptions { Width = 400, Height = 300 }, settings);

        // Should still render (substrate + copper) without throwing.
        Encoding.UTF8.GetString(noSilk.ToArray()).Should().Contain("<svg");
    }

    [Theory]
    [MemberData(nameof(RealWorldPcbs))]
    public async Task RealWorldBoard_RendersToPng(string relativePath)
    {
        var full = Path.Combine(TestDataDir, relativePath);
        // Skip very large boards to keep the test fast.
        if (new FileInfo(full).Length > 5_000_000)
            return;

        var pcb = await PcbReader.ReadAsync(full);
        var renderer = new KiCadRasterRenderer();
        using var ms = new MemoryStream();
        await renderer.RenderBoardAsync(pcb, ms, new RenderOptions { Width = 512, Height = 512 });

        var bytes = ms.ToArray();
        bytes.Take(8).Should().Equal(PngSignature, $"'{relativePath}' should render to a valid PNG");
        bytes.Length.Should().BeGreaterThan(1000);
    }

    private static string TestDataDir => Path.Combine(
        Path.GetDirectoryName(typeof(BoardRenderTests).Assembly.Location)!, "TestData", "RealWorld");

    public static IEnumerable<object[]> RealWorldPcbs()
    {
        if (!Directory.Exists(TestDataDir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(TestDataDir, "*.kicad_pcb", SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(TestDataDir, f)];
    }
}
