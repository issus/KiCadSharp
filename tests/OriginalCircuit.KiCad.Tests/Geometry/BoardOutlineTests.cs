using FluentAssertions;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Geometry;

public class BoardOutlineTests
{
    private static CoordPoint Mm(double x, double y) => new(Coord.FromMm(x), Coord.FromMm(y));

    private static void AddEdgeLine(KiCadPcb pcb, CoordPoint a, CoordPoint b) =>
        pcb.GraphicLineList.Add(new KiCadPcbGraphicLine { Start = a, End = b, LayerName = "Edge.Cuts" });

    private static double RingAreaMm2(IReadOnlyList<CoordPoint> ring)
    {
        double area = 0;
        for (int i = 0; i < ring.Count; i++)
        {
            var p = ring[i];
            var q = ring[(i + 1) % ring.Count];
            area += p.X.ToMm() * q.Y.ToMm() - q.X.ToMm() * p.Y.ToMm();
        }
        return Math.Abs(area) / 2.0;
    }

    [Fact]
    public void RectangleOfFourLines_StitchesToClosedOuter()
    {
        var pcb = new KiCadPcb();
        AddEdgeLine(pcb, Mm(0, 0), Mm(100, 0));
        AddEdgeLine(pcb, Mm(100, 0), Mm(100, 50));
        AddEdgeLine(pcb, Mm(100, 50), Mm(0, 50));
        AddEdgeLine(pcb, Mm(0, 50), Mm(0, 0));

        var outline = pcb.GetBoardOutline();

        outline.IsFallback.Should().BeFalse();
        outline.Outer.Should().HaveCount(4);
        outline.Holes.Should().BeEmpty();
        RingAreaMm2(outline.Outer).Should().BeApproximately(5000, 0.5);
    }

    [Fact]
    public void SegmentsInScrambledOrderAndDirection_StillClose()
    {
        // Same rectangle but segments added out of order and with mixed direction.
        var pcb = new KiCadPcb();
        AddEdgeLine(pcb, Mm(0, 50), Mm(0, 0));       // left, downward
        AddEdgeLine(pcb, Mm(0, 0), Mm(100, 0));      // bottom
        AddEdgeLine(pcb, Mm(0, 50), Mm(100, 50));    // top, reversed direction
        AddEdgeLine(pcb, Mm(100, 50), Mm(100, 0));   // right, reversed direction

        var outline = pcb.GetBoardOutline();

        outline.IsFallback.Should().BeFalse();
        outline.Outer.Should().HaveCount(4);
        RingAreaMm2(outline.Outer).Should().BeApproximately(5000, 0.5);
    }

    [Fact]
    public void RectangleWithCircularCutout_ExposesHole()
    {
        var pcb = new KiCadPcb();
        AddEdgeLine(pcb, Mm(0, 0), Mm(100, 0));
        AddEdgeLine(pcb, Mm(100, 0), Mm(100, 50));
        AddEdgeLine(pcb, Mm(100, 50), Mm(0, 50));
        AddEdgeLine(pcb, Mm(0, 50), Mm(0, 0));
        // A 5 mm-radius circular cutout centred in the board.
        pcb.GraphicCircleList.Add(new KiCadPcbGraphicCircle { Center = Mm(50, 25), End = Mm(55, 25), LayerName = "Edge.Cuts" });

        var outline = pcb.GetBoardOutline();

        outline.IsFallback.Should().BeFalse();
        RingAreaMm2(outline.Outer).Should().BeApproximately(5000, 0.5);
        outline.Holes.Should().HaveCount(1);
        // π r² ≈ 78.5 mm²; tessellation makes it slightly smaller.
        RingAreaMm2(outline.Holes[0]).Should().BeInRange(74, 79);
    }

    [Fact]
    public void ArcCorner_IsTessellatedAndCloses()
    {
        // A square with one corner replaced by a quarter-arc (rounded corner).
        var pcb = new KiCadPcb();
        AddEdgeLine(pcb, Mm(0, 0), Mm(90, 0));
        AddEdgeLine(pcb, Mm(90, 0), Mm(90, 40));
        AddEdgeLine(pcb, Mm(90, 40), Mm(10, 40));
        // Rounded corner from (10,40) sweeping to (0,30), passing through the arc midpoint.
        pcb.GraphicArcList.Add(new KiCadPcbGraphicArc { Start = Mm(10, 40), Mid = Mm(2.93, 37.07), End = Mm(0, 30), LayerName = "Edge.Cuts" });
        AddEdgeLine(pcb, Mm(0, 30), Mm(0, 0));

        var outline = pcb.GetBoardOutline();

        outline.IsFallback.Should().BeFalse();
        // Arc introduces several interior vertices beyond the 4 straight endpoints.
        outline.Outer.Count.Should().BeGreaterThan(4);
        RingAreaMm2(outline.Outer).Should().BeInRange(3400, 3600);
    }

    [Fact]
    public void NoEdgeGeometry_FallsBackToBoundingRectangle()
    {
        var pcb = new KiCadPcb();
        // Copper only, no Edge.Cuts.
        pcb.AddTrack(new KiCadPcbTrack { Start = Mm(10, 10), End = Mm(60, 10), Width = Coord.FromMm(0.25), LayerName = "F.Cu" });
        pcb.AddTrack(new KiCadPcbTrack { Start = Mm(60, 10), End = Mm(60, 40), Width = Coord.FromMm(0.25), LayerName = "F.Cu" });

        var outline = pcb.GetBoardOutline();

        outline.IsFallback.Should().BeTrue();
        outline.Outer.Should().HaveCount(4);
        RingAreaMm2(outline.Outer).Should().BeApproximately(50 * 30, 0.5);
    }

    [Fact]
    public void EmptyBoard_ReturnsEmptyOutline()
    {
        var outline = new KiCadPcb().GetBoardOutline();
        outline.IsEmpty.Should().BeTrue();
        outline.Outer.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(RealWorldPcbs))]
    public async Task RealWorldBoards_ProduceSaneOutline(string relativePath)
    {
        var full = Path.Combine(TestDataDir, relativePath);
        var pcb = await PcbReader.ReadAsync(full);

        var hasEdge = pcb.GraphicLines.Any(l => l.LayerName == "Edge.Cuts")
                   || pcb.GraphicArcs.Any(a => a.LayerName == "Edge.Cuts")
                   || pcb.GraphicRects.Any(r => r.LayerName == "Edge.Cuts")
                   || pcb.GraphicCircles.Any(c => c.LayerName == "Edge.Cuts");
        if (!hasEdge)
            return; // nothing to stitch on this board

        var outline = pcb.GetBoardOutline();
        outline.Outer.Should().NotBeEmpty();
        // A real board outline encloses a positive, non-trivial area.
        RingAreaMm2(outline.Outer).Should().BeGreaterThan(1.0);
    }

    private static string TestDataDir => Path.Combine(
        Path.GetDirectoryName(typeof(BoardOutlineTests).Assembly.Location)!, "TestData", "RealWorld");

    public static IEnumerable<object[]> RealWorldPcbs()
    {
        if (!Directory.Exists(TestDataDir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(TestDataDir, "*.kicad_pcb", SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(TestDataDir, f)];
    }
}
