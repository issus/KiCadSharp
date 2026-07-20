using System.Text;
using FluentAssertions;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Rendering.Gltf;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Rendering;

public class GltfExportTests
{
    // GLB files begin with the ASCII magic "glTF".
    private static readonly byte[] GlbMagic = Encoding.ASCII.GetBytes("glTF");

    private static CoordPoint Mm(double x, double y) => new(Coord.FromMm(x), Coord.FromMm(y));

    private static KiCadPcb RectangularBoard()
    {
        var pcb = new KiCadPcb { BoardThickness = Coord.FromMm(1.6) };
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(0, 0), End = Mm(40, 0), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(40, 0), End = Mm(40, 25), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(40, 25), End = Mm(0, 25), LayerName = "Edge.Cuts" });
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = Mm(0, 25), End = Mm(0, 0), LayerName = "Edge.Cuts" });
        pcb.AddTrack(new KiCadPcbTrack { Start = Mm(5, 5), End = Mm(35, 5), Width = Coord.FromMm(0.5), LayerName = "F.Cu" });
        pcb.AddTrack(new KiCadPcbTrack { Start = Mm(5, 20), End = Mm(35, 20), Width = Coord.FromMm(0.5), LayerName = "B.Cu" });
        return pcb;
    }

    [Fact]
    public void BuildGlb_ProducesValidGlbWithGeometry()
    {
        var glb = new KiCadGltfRenderer().BuildGlb(RectangularBoard());

        glb.Length.Should().BeGreaterThan(200);
        glb.Take(4).Should().Equal(GlbMagic);
        // glTF 2.0, little-endian version field at offset 4.
        BitConverter.ToUInt32(glb, 4).Should().Be(2);
    }

    [Fact]
    public void BuildScene_HasSubstrateAndCopperNodes()
    {
        var scene = new KiCadGltfRenderer().BuildScene(RectangularBoard());

        scene.Name.Should().Be("Board");
        var names = scene.Children.Select(c => c.Name).ToList();
        names.Should().Contain("Substrate");
        names.Should().Contain("F.Cu");
        names.Should().Contain("B.Cu");

        // Substrate mesh is a closed prism: non-empty positions and a multiple-of-3 index count.
        var substrate = scene.Children.Single(c => c.Name == "Substrate");
        substrate.Mesh.Should().NotBeNull();
        substrate.Mesh!.Positions.Count.Should().BeGreaterThan(0);
        (substrate.Mesh.Indices.Count % 3).Should().Be(0);
        substrate.Mesh.TriangleCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Settings_CanDisableCopper()
    {
        var scene = new KiCadGltfRenderer().BuildScene(RectangularBoard(), new KiCadGltfRenderSettings { IncludeCopper = false });
        scene.Children.Select(c => c.Name).Should().Contain("Substrate").And.NotContain("F.Cu");
    }

    [Fact]
    public async Task RenderAsync_ToStream_WritesGlb()
    {
        using var ms = new MemoryStream();
        await new KiCadGltfRenderer().RenderAsync(RectangularBoard(), ms);
        ms.ToArray().Take(4).Should().Equal(GlbMagic);
    }

    [Theory]
    [MemberData(nameof(RealWorldPcbs))]
    public async Task RealWorldBoard_ExportsToGlb(string relativePath)
    {
        var full = Path.Combine(TestDataDir, relativePath);
        if (new FileInfo(full).Length > 3_000_000)
            return; // keep the test fast

        var pcb = await PcbReader.ReadAsync(full);
        // Only boards with an outline produce substrate geometry.
        if (pcb.GetBoardOutline().IsEmpty)
            return;

        var glb = new KiCadGltfRenderer().BuildGlb(pcb);
        glb.Take(4).Should().Equal(GlbMagic, $"'{relativePath}' should export a valid GLB");
        glb.Length.Should().BeGreaterThan(200);
    }

    private static string TestDataDir => Path.Combine(
        Path.GetDirectoryName(typeof(GltfExportTests).Assembly.Location)!, "TestData", "RealWorld");

    public static IEnumerable<object[]> RealWorldPcbs()
    {
        if (!Directory.Exists(TestDataDir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(TestDataDir, "*.kicad_pcb", SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(TestDataDir, f)];
    }
}
