using OriginalCircuit.Eda.Models;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Models.Sch;
using OriginalCircuit.Eda.Rendering;
using OriginalCircuit.Eda.Rendering.Svg;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Models.Sch;

namespace OriginalCircuit.KiCad.Rendering;

/// <summary>
/// Renders KiCad components to SVG vector graphics.
/// Implements <see cref="ISchLibRenderer"/> and <see cref="IPcbLibRenderer"/> for integration with the shared renderer interfaces.
/// </summary>
public sealed class KiCadSvgRenderer : SvgRendererBase, ISchLibRenderer, IPcbLibRenderer
{
    /// <inheritdoc />
    protected override void RenderComponent(IComponent component, IRenderContext context, CoordTransform transform)
    {
        if (component is KiCadSchComponent sch)
        {
            var renderer = new KiCadSchRenderer(transform);
            renderer.Render(sch, context);
        }
        else if (component is KiCadPcbComponent pcb)
        {
            var renderer = new KiCadPcbRenderer(transform);
            renderer.Render(pcb, context);
        }
    }

    /// <inheritdoc />
    ValueTask ISchLibRenderer.RenderAsync(
        ISchComponent component,
        Stream output,
        RenderOptions? options,
        CancellationToken ct)
    {
        return RenderAsync(component, output, options, ct);
    }

    /// <inheritdoc />
    ValueTask IPcbLibRenderer.RenderAsync(
        IPcbComponent component,
        Stream output,
        RenderOptions? options,
        CancellationToken ct)
    {
        return RenderAsync(component, output, options, ct);
    }

    /// <summary>
    /// Renders a whole board to an SVG stream (auto-zoomed to the board outline unless
    /// <see cref="RenderOptions.AutoZoom"/> is disabled).
    /// </summary>
    public ValueTask RenderBoardAsync(
        KiCadPcb board,
        Stream output,
        RenderOptions? options = null,
        KiCadPcbRenderSettings? boardSettings = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(output);
        options ??= new RenderOptions();

        var width = (double)options.Width;
        var height = (double)options.Height;

        var context = new SvgRenderContext(width, height);
        context.Clear(ColorHelper.EdaColorToArgb(options.BackgroundColor));

        var transform = new CoordTransform
        {
            ScreenWidth = width,
            ScreenHeight = height,
            Scale = options.Scale,
        };
        if (options.AutoZoom)
            transform.AutoZoom(KiCadPcbRenderer.ComputeBounds(board));

        var renderer = new KiCadPcbRenderer(transform, ColorHelper.EdaColorToArgb(options.BackgroundColor));
        renderer.RenderDocument(board, context, boardSettings);

        context.WriteTo(output);
        return ValueTask.CompletedTask;
    }

    /// <summary>Renders a whole board to an SVG file.</summary>
    public async ValueTask RenderBoardAsync(
        KiCadPcb board,
        string path,
        RenderOptions? options = null,
        KiCadPcbRenderSettings? boardSettings = null,
        CancellationToken ct = default)
    {
        await using var stream = new FileStream(
            path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await RenderBoardAsync(board, stream, options, boardSettings, ct).ConfigureAwait(false);
    }
}
