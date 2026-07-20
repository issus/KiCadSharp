using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.KiCad.Geometry;

/// <summary>
/// Converts KiCad's curved edge primitives (arcs, circles, cubic curves) into polylines of
/// straight chords, so downstream geometry (board-outline stitching, 2D fill, 3D extrusion) can
/// work with polygons. All math is done in millimetres to keep the fixed-point <see cref="Coord"/>
/// grid from overflowing; the caller-supplied endpoints are preserved exactly so chained segments
/// still meet at shared vertices.
/// </summary>
internal static class EdgeTessellation
{
    private const double TwoPi = 2.0 * Math.PI;

    /// <summary>
    /// Straight-line distance between two points in millimetres. (Note: <see cref="CoordPoint.DistanceTo"/>
    /// returns mils, so this helper is used wherever millimetre distances are needed.)
    /// </summary>
    internal static double MmDistance(CoordPoint a, CoordPoint b)
    {
        double dx = a.X.ToMm() - b.X.ToMm();
        double dy = a.Y.ToMm() - b.Y.ToMm();
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Tessellates a KiCad 3-point arc (start → passing through mid → end) into a polyline that
    /// begins at <paramref name="start"/> and ends at <paramref name="end"/> (both exact), with
    /// interior chords no farther than <paramref name="chordToleranceMm"/> from the true arc.
    /// </summary>
    public static List<CoordPoint> TessellateArc(CoordPoint start, CoordPoint mid, CoordPoint end, double chordToleranceMm)
    {
        var result = new List<CoordPoint> { start };

        double ax = start.X.ToMm(), ay = start.Y.ToMm();
        double mx = mid.X.ToMm(), my = mid.Y.ToMm();
        double bx = end.X.ToMm(), by = end.Y.ToMm();

        // Circumcenter of the three points. If they are collinear, degenerate to a straight chord.
        double d = 2.0 * (ax * (my - by) + mx * (by - ay) + bx * (ay - my));
        if (Math.Abs(d) < 1e-12)
        {
            result.Add(end);
            return result;
        }

        double a2 = ax * ax + ay * ay, m2 = mx * mx + my * my, b2 = bx * bx + by * by;
        double ox = (a2 * (my - by) + m2 * (by - ay) + b2 * (ay - my)) / d;
        double oy = (a2 * (bx - mx) + m2 * (ax - bx) + b2 * (mx - ax)) / d;
        double r = Math.Sqrt((ax - ox) * (ax - ox) + (ay - oy) * (ay - oy));
        if (r < 1e-9)
        {
            result.Add(end);
            return result;
        }

        double sa = Math.Atan2(ay - oy, ax - ox);
        double ma = Math.Atan2(my - oy, mx - ox);
        double ea = Math.Atan2(by - oy, bx - ox);

        // Sweep from start; go the way that passes through mid.
        double toMid = Norm(ma - sa);
        double toEnd = Norm(ea - sa);
        double sweep = toMid <= toEnd ? toEnd : toEnd - TwoPi; // CCW if mid is on the short CCW side, else CW

        int steps = ChordSteps(r, Math.Abs(sweep), chordToleranceMm);
        for (int i = 1; i < steps; i++)
        {
            double ang = sa + sweep * i / steps;
            result.Add(new CoordPoint(Coord.FromMm(ox + r * Math.Cos(ang)), Coord.FromMm(oy + r * Math.Sin(ang))));
        }

        result.Add(end);
        return result;
    }

    /// <summary>
    /// Tessellates a full circle given its centre and a point on its rim into a closed polygon ring
    /// (the first point is not repeated at the end).
    /// </summary>
    public static List<CoordPoint> TessellateCircle(CoordPoint center, CoordPoint pointOnRim, double chordToleranceMm)
    {
        double cx = center.X.ToMm(), cy = center.Y.ToMm();
        double r = MmDistance(center, pointOnRim);
        var ring = new List<CoordPoint>();
        if (r < 1e-9)
        {
            ring.Add(center);
            return ring;
        }

        double start = Math.Atan2(pointOnRim.Y.ToMm() - cy, pointOnRim.X.ToMm() - cx);
        int steps = Math.Max(8, ChordSteps(r, TwoPi, chordToleranceMm));
        for (int i = 0; i < steps; i++)
        {
            double ang = start + TwoPi * i / steps;
            ring.Add(new CoordPoint(Coord.FromMm(cx + r * Math.Cos(ang)), Coord.FromMm(cy + r * Math.Sin(ang))));
        }
        return ring;
    }

    /// <summary>
    /// Tessellates a cubic Bézier (KiCad <c>gr_curve</c>, four control points) into a polyline from
    /// the first control point to the last. Non-cubic point counts are treated as a polyline.
    /// </summary>
    public static List<CoordPoint> TessellateCubic(IReadOnlyList<CoordPoint> controlPoints, double chordToleranceMm)
    {
        if (controlPoints.Count != 4)
            return [.. controlPoints];

        CoordPoint p0 = controlPoints[0], p1 = controlPoints[1], p2 = controlPoints[2], p3 = controlPoints[3];
        // Rough chord estimate from the control polygon length (in millimetres).
        double approxLen = MmDistance(p0, p1) + MmDistance(p1, p2) + MmDistance(p2, p3);
        int steps = Math.Clamp((int)Math.Ceiling(approxLen / Math.Max(chordToleranceMm * 10.0, 0.05)), 4, 256);

        var result = new List<CoordPoint> { p0 };
        for (int i = 1; i < steps; i++)
        {
            double t = (double)i / steps;
            double u = 1 - t;
            double w0 = u * u * u, w1 = 3 * u * u * t, w2 = 3 * u * t * t, w3 = t * t * t;
            double x = w0 * p0.X.ToMm() + w1 * p1.X.ToMm() + w2 * p2.X.ToMm() + w3 * p3.X.ToMm();
            double y = w0 * p0.Y.ToMm() + w1 * p1.Y.ToMm() + w2 * p2.Y.ToMm() + w3 * p3.Y.ToMm();
            result.Add(new CoordPoint(Coord.FromMm(x), Coord.FromMm(y)));
        }
        result.Add(p3);
        return result;
    }

    private static double Norm(double angle)
    {
        while (angle < 0) angle += TwoPi;
        while (angle >= TwoPi) angle -= TwoPi;
        return angle;
    }

    /// <summary>
    /// Number of chord segments needed to approximate an arc of the given radius and absolute sweep
    /// (radians) within the chord tolerance.
    /// </summary>
    private static int ChordSteps(double radiusMm, double sweepRad, double chordToleranceMm)
    {
        if (radiusMm <= chordToleranceMm || sweepRad <= 1e-9)
            return 1;
        // Max angular step for a given sagitta tolerance: 2*acos(1 - tol/r).
        double maxStep = 2.0 * Math.Acos(Math.Clamp(1.0 - chordToleranceMm / radiusMm, -1.0, 1.0));
        if (maxStep <= 1e-9)
            return 1;
        return Math.Max(1, (int)Math.Ceiling(sweepRad / maxStep));
    }
}
