using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Geometry;

namespace OriginalCircuit.KiCad.Models.Pcb;

/// <summary>
/// The physical board outline stitched from a board's <c>Edge.Cuts</c> geometry: an outer boundary
/// ring plus zero or more cutout (hole) rings, each a closed polygon of world-space points with
/// curved primitives tessellated to chords.
/// </summary>
/// <remarks>
/// Unlike Altium, KiCad has no board-outline object; the edge is loose <c>Edge.Cuts</c> lines, arcs,
/// circles, rectangles, and curves. <see cref="KiCadPcb.GetBoardOutline(double)"/> collects those,
/// tessellates the curved ones, and chains their endpoints into ordered closed loops. When no closed
/// loop can be formed, it falls back to the bounding rectangle of the board geometry and sets
/// <see cref="IsFallback"/>.
/// </remarks>
public sealed class KiCadBoardOutline
{
    internal KiCadBoardOutline(IReadOnlyList<CoordPoint> outer, IReadOnlyList<IReadOnlyList<CoordPoint>> holes, bool isFallback)
    {
        Outer = outer;
        Holes = holes;
        IsFallback = isFallback;
    }

    /// <summary>The outer boundary ring (the largest closed loop). Empty when the board has no geometry.</summary>
    public IReadOnlyList<CoordPoint> Outer { get; }

    /// <summary>Interior cutout rings (holes/slots), each a closed loop nested inside <see cref="Outer"/>.</summary>
    public IReadOnlyList<IReadOnlyList<CoordPoint>> Holes { get; }

    /// <summary>True when no closed edge loop was found and <see cref="Outer"/> is the geometry bounding rectangle.</summary>
    public bool IsFallback { get; }

    /// <summary>True when there is no usable outline (no geometry at all).</summary>
    public bool IsEmpty => Outer.Count < 3;

    // Endpoints of well-formed KiCad edges meet exactly; a small tolerance covers rounding of
    // tessellated arc endpoints without merging genuinely distinct outline vertices.
    private const double JoinToleranceMm = 0.01;

    internal static KiCadBoardOutline Build(KiCadPcb pcb, double chordToleranceMm)
    {
        const string edge = "Edge.Cuts";
        var openSegments = new List<List<CoordPoint>>();
        var closedRings = new List<List<CoordPoint>>();

        foreach (var line in pcb.GraphicLines)
            if (line.LayerName == edge)
                openSegments.Add([line.Start, line.End]);

        foreach (var arc in pcb.GraphicArcs)
            if (arc.LayerName == edge)
                openSegments.Add(EdgeTessellation.TessellateArc(arc.Start, arc.Mid, arc.End, chordToleranceMm));

        foreach (var bezier in pcb.GraphicBeziers)
            if (bezier.LayerName == edge && bezier.Points.Count > 0)
                openSegments.Add(EdgeTessellation.TessellateCubic(bezier.Points, chordToleranceMm));

        foreach (var track in pcb.Tracks)
            if (track is KiCadPcbTrack t && t.LayerName == edge)
                openSegments.Add([t.Start, t.End]);

        foreach (var arc in pcb.Arcs)
            if (arc is KiCadPcbArc a && a.LayerName == edge)
                openSegments.Add(EdgeTessellation.TessellateArc(a.ArcStart, a.ArcMid, a.ArcEnd, chordToleranceMm));

        // Circles and rectangles are already closed loops on their own.
        foreach (var circle in pcb.GraphicCircles)
            if (circle.LayerName == edge)
                closedRings.Add(EdgeTessellation.TessellateCircle(circle.Center, circle.End, chordToleranceMm));

        foreach (var rect in pcb.GraphicRects)
            if (rect.LayerName == edge)
                closedRings.Add(RectRing(rect.Start, rect.End));

        // Chain the open segments into closed loops.
        closedRings.AddRange(ChainLoops(openSegments));

        // Keep only real rings (>= 3 distinct vertices) and rank by area.
        var rings = closedRings
            .Select(NormalizeRing)
            .Where(r => r.Count >= 3)
            .OrderByDescending(SignedArea, Comparer<double>.Create((x, y) => Math.Abs(x).CompareTo(Math.Abs(y))))
            .ToList();

        if (rings.Count == 0)
            return new KiCadBoardOutline(BoundingRectangle(pcb), [], isFallback: true);

        var outer = rings[0];
        var holes = rings.Skip(1).Cast<IReadOnlyList<CoordPoint>>().ToList();
        return new KiCadBoardOutline(outer, holes, isFallback: false);
    }

    private static List<CoordPoint> RectRing(CoordPoint start, CoordPoint end) =>
    [
        new(start.X, start.Y),
        new(end.X, start.Y),
        new(end.X, end.Y),
        new(start.X, end.Y),
    ];

    /// <summary>
    /// Greedily chains open polyline segments into closed loops by joining endpoints that coincide
    /// within <see cref="JoinToleranceMm"/>. Segment counts for a board edge are small, so a simple
    /// O(n²) nearest-endpoint search is more than adequate and robust to rounding.
    /// </summary>
    private static List<List<CoordPoint>> ChainLoops(List<List<CoordPoint>> segments)
    {
        var loops = new List<List<CoordPoint>>();
        var used = new bool[segments.Count];

        for (int i = 0; i < segments.Count; i++)
        {
            if (used[i] || segments[i].Count < 2)
                continue;
            used[i] = true;
            var loop = new List<CoordPoint>(segments[i]);

            while (true)
            {
                var tail = loop[^1];
                int next = -1;
                bool reversed = false;
                for (int j = 0; j < segments.Count; j++)
                {
                    if (used[j] || segments[j].Count < 2)
                        continue;
                    if (EdgeTessellation.MmDistance(tail, segments[j][0]) <= JoinToleranceMm) { next = j; reversed = false; break; }
                    if (EdgeTessellation.MmDistance(tail, segments[j][^1]) <= JoinToleranceMm) { next = j; reversed = true; break; }
                }
                if (next < 0)
                    break;

                used[next] = true;
                var pts = reversed ? Enumerable.Reverse(segments[next]).ToList() : segments[next];
                for (int k = 1; k < pts.Count; k++)
                    loop.Add(pts[k]);

                if (EdgeTessellation.MmDistance(loop[^1], loop[0]) <= JoinToleranceMm)
                    break; // closed
            }

            if (loop.Count >= 4 && EdgeTessellation.MmDistance(loop[^1], loop[0]) <= JoinToleranceMm)
                loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Drops a trailing point that merely repeats the first, and collapses consecutive duplicates.</summary>
    private static List<CoordPoint> NormalizeRing(List<CoordPoint> ring)
    {
        var result = new List<CoordPoint>(ring.Count);
        foreach (var p in ring)
            if (result.Count == 0 || EdgeTessellation.MmDistance(result[^1], p) > 1e-9)
                result.Add(p);
        if (result.Count > 1 && EdgeTessellation.MmDistance(result[^1], result[0]) <= JoinToleranceMm)
            result.RemoveAt(result.Count - 1);
        return result;
    }

    private static double SignedArea(IReadOnlyList<CoordPoint> ring)
    {
        double area = 0;
        for (int i = 0; i < ring.Count; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            area += a.X.ToMm() * b.Y.ToMm() - b.X.ToMm() * a.Y.ToMm();
        }
        return area / 2.0;
    }

    private static List<CoordPoint> BoundingRectangle(KiCadPcb pcb)
    {
        bool any = false;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

        void Include(CoordPoint p)
        {
            any = true;
            double x = p.X.ToMm(), y = p.Y.ToMm();
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }

        foreach (var l in pcb.GraphicLines) { Include(l.Start); Include(l.End); }
        foreach (var a in pcb.GraphicArcs) { Include(a.Start); Include(a.Mid); Include(a.End); }
        foreach (var c in pcb.GraphicCircles) { Include(c.Center); Include(c.End); }
        foreach (var r in pcb.GraphicRects) { Include(r.Start); Include(r.End); }
        foreach (var t in pcb.Tracks) { Include(t.Start); Include(t.End); }

        // No board geometry to bound at all.
        if (!any)
            return [];

        return
        [
            new(Coord.FromMm(minX), Coord.FromMm(minY)),
            new(Coord.FromMm(maxX), Coord.FromMm(minY)),
            new(Coord.FromMm(maxX), Coord.FromMm(maxY)),
            new(Coord.FromMm(minX), Coord.FromMm(maxY)),
        ];
    }
}
