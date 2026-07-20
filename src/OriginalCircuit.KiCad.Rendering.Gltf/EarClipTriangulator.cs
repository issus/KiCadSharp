namespace OriginalCircuit.KiCad.Rendering.Gltf;

/// <summary>
/// Triangulates a simple (non-self-intersecting, hole-free) polygon by ear clipping. Board outlines
/// and KiCad's already-flattened zone fill polygons are simple polygons, so this is sufficient for
/// extruding the substrate and copper. Runs in O(n²), which is ample for board-scale vertex counts.
/// </summary>
internal static class EarClipTriangulator
{
    /// <summary>
    /// Returns triangle vertex indices (three per triangle) into <paramref name="polygon"/>, wound
    /// counter-clockwise. Returns an empty list for degenerate input.
    /// </summary>
    public static List<int> Triangulate(IReadOnlyList<(double X, double Y)> polygon)
    {
        var triangles = new List<int>();
        int n = polygon.Count;
        if (n < 3)
            return triangles;

        // Work on an index ring wound counter-clockwise.
        var ring = new List<int>(n);
        if (SignedArea(polygon) < 0)
            for (int i = n - 1; i >= 0; i--) ring.Add(i);
        else
            for (int i = 0; i < n; i++) ring.Add(i);

        int guard = n * n + 16;
        while (ring.Count > 3 && guard-- > 0)
        {
            bool clipped = false;
            int m = ring.Count;
            for (int i = 0; i < m; i++)
            {
                int i0 = ring[(i + m - 1) % m];
                int i1 = ring[i];
                int i2 = ring[(i + 1) % m];
                var a = polygon[i0];
                var b = polygon[i1];
                var c = polygon[i2];

                // Ear must be a convex corner (CCW cross > 0).
                if (Cross(a, b, c) <= 0)
                    continue;

                bool anyInside = false;
                for (int j = 0; j < m; j++)
                {
                    int v = ring[j];
                    if (v == i0 || v == i1 || v == i2)
                        continue;
                    if (PointInTriangle(polygon[v], a, b, c))
                    {
                        anyInside = true;
                        break;
                    }
                }
                if (anyInside)
                    continue;

                triangles.Add(i0);
                triangles.Add(i1);
                triangles.Add(i2);
                ring.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped)
                break; // degenerate polygon; stop rather than loop forever
        }

        if (ring.Count == 3)
        {
            triangles.Add(ring[0]);
            triangles.Add(ring[1]);
            triangles.Add(ring[2]);
        }
        return triangles;
    }

    private static double SignedArea(IReadOnlyList<(double X, double Y)> p)
    {
        double area = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            area += a.X * b.Y - b.X * a.Y;
        }
        return area / 2.0;
    }

    private static double Cross((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool PointInTriangle((double X, double Y) p, (double X, double Y) a, (double X, double Y) b, (double X, double Y) c)
    {
        double d1 = Cross(p, a, b);
        double d2 = Cross(p, b, c);
        double d3 = Cross(p, c, a);
        bool hasNeg = d1 < 0 || d2 < 0 || d3 < 0;
        bool hasPos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(hasNeg && hasPos); // inside (or on edge) when all cross products share a sign
    }
}
