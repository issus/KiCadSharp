using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.KiCad.Rendering.Gltf;

/// <summary>
/// Accumulates flat-shaded triangles for one material and produces a <see cref="TriangleMesh"/>.
/// Provides polygon extrusion (a closed 2D ring swept between two Z planes) for building the board
/// substrate and copper slabs. Coordinates are in millimetres with Z up.
/// </summary>
internal sealed class GltfMeshAccumulator
{
    private readonly List<Vec3> _positions = [];
    private readonly List<Vec3> _normals = [];
    private readonly List<int> _indices = [];

    public bool IsEmpty => _indices.Count == 0;

    /// <summary>
    /// Extrudes a closed 2D ring (millimetre X/Y) into a prism between <paramref name="zBottom"/> and
    /// <paramref name="zTop"/>: a triangulated top cap, a bottom cap, and side walls.
    /// </summary>
    public void ExtrudeRing(IReadOnlyList<(double X, double Y)> ring, double zBottom, double zTop)
    {
        if (ring.Count < 3)
            return;

        // Normalize to counter-clockwise so cap and wall winding/normals are consistent.
        var poly = SignedArea(ring) < 0 ? [.. Reverse(ring)] : new List<(double X, double Y)>(ring);
        var capTris = EarClipTriangulator.Triangulate(poly);
        if (capTris.Count == 0)
            return;

        // Top cap (+Z) and bottom cap (-Z, reversed winding).
        for (int t = 0; t < capTris.Count; t += 3)
        {
            var a = poly[capTris[t]];
            var b = poly[capTris[t + 1]];
            var c = poly[capTris[t + 2]];
            AddTriangle(
                new Vec3(a.X, a.Y, zTop), new Vec3(b.X, b.Y, zTop), new Vec3(c.X, c.Y, zTop),
                new Vec3(0, 0, 1));
            AddTriangle(
                new Vec3(a.X, a.Y, zBottom), new Vec3(c.X, c.Y, zBottom), new Vec3(b.X, b.Y, zBottom),
                new Vec3(0, 0, -1));
        }

        // Side walls: one quad (two triangles) per edge, outward normal.
        for (int i = 0; i < poly.Count; i++)
        {
            var p0 = poly[i];
            var p1 = poly[(i + 1) % poly.Count];
            double dx = p1.X - p0.X, dy = p1.Y - p0.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-9)
                continue;
            var normal = new Vec3(dy / len, -dx / len, 0); // outward for a CCW ring

            var b0 = new Vec3(p0.X, p0.Y, zBottom);
            var b1 = new Vec3(p1.X, p1.Y, zBottom);
            var t1 = new Vec3(p1.X, p1.Y, zTop);
            var t0 = new Vec3(p0.X, p0.Y, zTop);
            AddTriangle(b0, b1, t1, normal);
            AddTriangle(b0, t1, t0, normal);
        }
    }

    /// <summary>Builds the accumulated triangles into a single-material mesh, or null when empty.</summary>
    public TriangleMesh? ToMesh(Material material)
    {
        if (IsEmpty)
            return null;
        var part = new MeshPart(0, _indices.Count, material, 0);
        return new TriangleMesh(_positions, _normals, _indices, [part]);
    }

    private void AddTriangle(Vec3 v0, Vec3 v1, Vec3 v2, Vec3 normal)
    {
        int baseIndex = _positions.Count;
        _positions.Add(v0);
        _positions.Add(v1);
        _positions.Add(v2);
        _normals.Add(normal);
        _normals.Add(normal);
        _normals.Add(normal);
        _indices.Add(baseIndex);
        _indices.Add(baseIndex + 1);
        _indices.Add(baseIndex + 2);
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

    private static IEnumerable<(double X, double Y)> Reverse(IReadOnlyList<(double X, double Y)> p)
    {
        for (int i = p.Count - 1; i >= 0; i--)
            yield return p[i];
    }
}
