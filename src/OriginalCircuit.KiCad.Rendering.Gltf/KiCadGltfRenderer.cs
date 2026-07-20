using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.Mech.GLTF;
using OriginalCircuit.Mech.GLTF.Step;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Tessellation;

namespace OriginalCircuit.KiCad.Rendering.Gltf;

/// <summary>
/// Exports a KiCad board to a glTF/GLB 3D model. This first version extrudes the FR-4 substrate
/// (from the stitched Edge.Cuts outline) and the top/bottom copper (zone fills + tracks); it reuses
/// the shared Mech.GLTF pipeline for glTF assembly (mesh/material de-duplication, sRGB→linear,
/// Z-up-mm → Y-up-m axis conversion).
/// </summary>
public sealed class KiCadGltfRenderer
{
    private const string TopCopper = "F.Cu";
    private const string BottomCopper = "B.Cu";

    /// <summary>Builds the board scene graph (substrate + copper nodes) in millimetres, Z up.</summary>
    /// <param name="board">The board to export.</param>
    /// <param name="settings">Export options; defaults when null.</param>
    /// <returns>The root scene node.</returns>
    public SceneNode BuildScene(KiCadPcb board, KiCadGltfRenderSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(board);
        settings ??= new KiCadGltfRenderSettings();

        double thickness = board.BoardThickness.ToMm();
        if (thickness <= 0)
            thickness = settings.FallbackBoardThicknessMm;

        var children = new List<SceneNode>();
        var outline = board.GetBoardOutline(settings.ArcChordToleranceMm);

        if (settings.IncludeSubstrate && !outline.IsEmpty)
        {
            var substrate = new GltfMeshAccumulator();
            substrate.ExtrudeRing(ToXY(outline.Outer), 0, thickness);
            var mesh = substrate.ToMesh(new Material(ToRgba(settings.SubstrateColor), "FR4 Substrate"));
            if (mesh is not null)
                children.Add(new SceneNode("Substrate", Matrix4.Identity, mesh, []));
        }

        if (settings.IncludeCopper)
        {
            var copperMaterial = new Material(ToRgba(settings.CopperColor), "Gold Plating");
            double ct = settings.CopperThicknessMm;
            var top = new GltfMeshAccumulator();
            var bottom = new GltfMeshAccumulator();

            foreach (var zone in board.Zones)
                foreach (var fill in zone.FilledPolygons)
                {
                    if (fill.Points.Count < 3)
                        continue;
                    if (fill.LayerName == TopCopper)
                        top.ExtrudeRing(ToXY(fill.Points), thickness, thickness + ct);
                    else if (fill.LayerName == BottomCopper)
                        bottom.ExtrudeRing(ToXY(fill.Points), -ct, 0);
                }

            foreach (var track in board.Tracks.OfType<KiCadPcbTrack>())
            {
                var ring = TrackRing(track);
                if (ring is null)
                    continue;
                if (track.LayerName == TopCopper)
                    top.ExtrudeRing(ring, thickness, thickness + ct);
                else if (track.LayerName == BottomCopper)
                    bottom.ExtrudeRing(ring, -ct, 0);
            }

            var topMesh = top.ToMesh(copperMaterial);
            if (topMesh is not null)
                children.Add(new SceneNode(TopCopper, Matrix4.Identity, topMesh, []));
            var bottomMesh = bottom.ToMesh(copperMaterial);
            if (bottomMesh is not null)
                children.Add(new SceneNode(BottomCopper, Matrix4.Identity, bottomMesh, []));
        }

        return new SceneNode("Board", Matrix4.Identity, null, children);
    }

    /// <summary>Builds the board as a GLB (binary glTF) byte array.</summary>
    public byte[] BuildGlb(KiCadPcb board, KiCadGltfRenderSettings? settings = null)
    {
        var scene = BuildScene(board, settings);
        return GltfWriter.WriteGlb(StepGltf.ToGltf(scene));
    }

    /// <summary>Exports the board to a GLB file.</summary>
    public ValueTask RenderAsync(KiCadPcb board, string path, KiCadGltfRenderSettings? settings = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        var scene = BuildScene(board, settings);
        StepGltf.ExportGlb(scene, path);
        return ValueTask.CompletedTask;
    }

    /// <summary>Exports the board as GLB to a stream.</summary>
    public async ValueTask RenderAsync(KiCadPcb board, Stream output, KiCadGltfRenderSettings? settings = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        var glb = BuildGlb(board, settings);
        await output.WriteAsync(glb, ct).ConfigureAwait(false);
    }

    private static List<(double X, double Y)> ToXY(IReadOnlyList<CoordPoint> ring)
    {
        var result = new List<(double X, double Y)>(ring.Count);
        foreach (var p in ring)
            result.Add((p.X.ToMm(), -p.Y.ToMm())); // flip Y: KiCad is Y-down
        return result;
    }

    private static List<(double X, double Y)>? TrackRing(KiCadPcbTrack track)
    {
        double ax = track.Start.X.ToMm(), ay = -track.Start.Y.ToMm();
        double bx = track.End.X.ToMm(), by = -track.End.Y.ToMm();
        double dx = bx - ax, dy = by - ay;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-9)
            return null;
        double half = track.Width.ToMm() / 2.0;
        double px = -dy / len * half, py = dx / len * half;
        return
        [
            (ax + px, ay + py),
            (bx + px, by + py),
            (bx - px, by - py),
            (ax - px, ay - py),
        ];
    }

    private static Rgba ToRgba(uint argb)
    {
        double a = ((argb >> 24) & 0xFF) / 255.0;
        double r = ((argb >> 16) & 0xFF) / 255.0;
        double g = ((argb >> 8) & 0xFF) / 255.0;
        double b = (argb & 0xFF) / 255.0;
        return new Rgba(r, g, b, a);
    }
}
