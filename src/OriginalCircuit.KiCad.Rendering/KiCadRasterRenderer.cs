using OriginalCircuit.Eda.Models;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Models.Sch;
using OriginalCircuit.Eda.Rendering;
using OriginalCircuit.Eda.Rendering.Raster;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Models.Sch;
using SkiaSharp;

namespace OriginalCircuit.KiCad.Rendering;

/// <summary>
/// Renders KiCad components to raster images (PNG) using SkiaSharp.
/// Implements <see cref="ISchLibRenderer"/> and <see cref="IPcbLibRenderer"/> for integration with the shared renderer interfaces.
/// </summary>
public sealed class KiCadRasterRenderer : RasterRendererBase, ISchLibRenderer, IPcbLibRenderer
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
    /// Renders a whole board to a PNG stream (auto-zoomed to the board outline unless
    /// <see cref="RenderOptions.AutoZoom"/> is disabled).
    /// </summary>
    /// <param name="board">The board to render.</param>
    /// <param name="output">The stream to write the PNG to.</param>
    /// <param name="options">Image size, background, and zoom options.</param>
    /// <param name="boardSettings">Board render options (substrate, edge, layer filter).</param>
    /// <param name="ct">Cancellation token.</param>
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

        var background = ColorHelper.EdaColorToArgb(options.BackgroundColor);

        using var bitmap = new SKBitmap(options.Width, options.Height);
        using var canvas = new SKCanvas(bitmap);
        using var context = new SkiaRenderContext(canvas);
        context.Clear(background);

        var transform = new CoordTransform
        {
            ScreenWidth = options.Width,
            ScreenHeight = options.Height,
            Scale = options.Scale,
        };
        if (options.AutoZoom)
            transform.AutoZoom(KiCadPcbRenderer.ComputeBounds(board));

        var renderer = new KiCadPcbRenderer(transform, background);
        renderer.RenderDocument(board, context, boardSettings);

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        data.SaveTo(output);

        return ValueTask.CompletedTask;
    }

    /// <summary>Renders a whole board to a PNG file.</summary>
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
