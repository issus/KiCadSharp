using FluentAssertions;
using OriginalCircuit.Eda.Models.Pcb;
using OriginalCircuit.Eda.Models.Sch;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Models.Sch;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Facade;

public class KiCadLibraryTests : IDisposable
{
    private readonly string _tempDir;

    public KiCadLibraryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "KiCadLibraryTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* best effort */ }
        GC.SuppressFinalize(this);
    }

    private static async ValueTask<KiCadPcb> ReparsePcb(string text)
    {
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        return await PcbReader.ReadAsync(ms);
    }

    // ── Create* factories seed valid, round-trippable documents ───────────────

    [Fact]
    public async Task CreatePcb_SeedsDefaultsAndRoundTrips()
    {
        var pcb = (KiCadPcb)KiCadLibrary.CreatePcb();

        pcb.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        pcb.Generator.Should().Be("pcbnew");
        pcb.LayerDefinitions.Should().Contain(l => l.CanonicalName == "F.Cu")
            .And.Contain(l => l.CanonicalName == "Edge.Cuts");
        pcb.Nets.Should().Contain(n => n.Number == 0);

        // Serialize and parse back — a created board must be readable.
        var text = KiCadLibrary.WriteToString(pcb);
        text.Should().StartWith("(kicad_pcb");

        var reparsed = await ReparsePcb(text);
        reparsed.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        reparsed.LayerDefinitions.Count.Should().Be(pcb.LayerDefinitions.Count);
        reparsed.HasErrors.Should().BeFalse();
    }

    [Fact]
    public async Task CreateSch_SeedsDefaultsAndRoundTrips()
    {
        var sch = (KiCadSch)KiCadLibrary.CreateSch();

        sch.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        sch.Generator.Should().Be("eeschema");
        sch.Uuid.Should().NotBeNullOrEmpty();

        var text = KiCadLibrary.WriteToString(sch);
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var reparsed = await SchReader.ReadAsync(ms);
        reparsed.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        reparsed.HasErrors.Should().BeFalse();
    }

    [Fact]
    public async Task CreateSymLib_SeedsDefaultsAndRoundTrips()
    {
        var lib = (KiCadSymLib)KiCadLibrary.CreateSymLib();

        lib.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        lib.Generator.Should().Be("kicad_symbol_editor");

        var text = KiCadLibrary.WriteToString(lib);
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var reparsed = await SymLibReader.ReadAsync(ms);
        reparsed.Version.Should().Be(KiCadLibrary.DefaultFormatVersion);
        reparsed.HasErrors.Should().BeFalse();
    }

    [Fact]
    public async Task CreateFootprint_SeedsNameAndRoundTrips()
    {
        var fp = (KiCadPcbComponent)KiCadLibrary.CreateFootprint("R_0805_2012Metric");
        fp.Name.Should().Be("R_0805_2012Metric");

        var text = KiCadLibrary.WriteToString(fp);
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var reparsed = await FootprintReader.ReadAsync(ms);
        reparsed.Name.Should().Be("R_0805_2012Metric");
    }

    [Fact]
    public async Task WriteToString_MatchesWriteAsync()
    {
        var pcb = (KiCadPcb)KiCadLibrary.CreatePcb();

        var viaString = KiCadLibrary.WriteToString(pcb);

        using var ms = new MemoryStream();
        await PcbWriter.WriteAsync(pcb, ms);
        var viaStream = System.Text.Encoding.UTF8.GetString(ms.ToArray());

        viaString.Should().Be(viaStream);
    }

    // ── OpenAsync dispatch ────────────────────────────────────────────────────

    [Fact]
    public async Task OpenAsync_DispatchesByExtension()
    {
        var pcbPath = Path.Combine(_tempDir, "board.kicad_pcb");
        await PcbWriter.WriteAsync((KiCadPcb)KiCadLibrary.CreatePcb(), pcbPath);
        (await KiCadLibrary.OpenAsync(pcbPath)).Should().BeAssignableTo<IPcbDocument>();

        var schPath = Path.Combine(_tempDir, "sheet.kicad_sch");
        await SchWriter.WriteAsync((KiCadSch)KiCadLibrary.CreateSch(), schPath);
        (await KiCadLibrary.OpenAsync(schPath)).Should().BeAssignableTo<ISchDocument>();

        var symPath = Path.Combine(_tempDir, "syms.kicad_sym");
        await SymLibWriter.WriteAsync((KiCadSymLib)KiCadLibrary.CreateSymLib(), symPath);
        (await KiCadLibrary.OpenAsync(symPath)).Should().BeAssignableTo<ISchLibrary>();

        var modPath = Path.Combine(_tempDir, "fp.kicad_mod");
        await FootprintWriter.WriteAsync((KiCadPcbComponent)KiCadLibrary.CreateFootprint("FP"), modPath);
        (await KiCadLibrary.OpenAsync(modPath)).Should().BeAssignableTo<IPcbComponent>();
    }

    [Fact]
    public async Task OpenAsync_UnsupportedExtension_Throws()
    {
        var proPath = Path.Combine(_tempDir, "proj.kicad_pro");
        await File.WriteAllTextAsync(proPath, "{}");
        await Assert.ThrowsAsync<NotSupportedException>(async () => await KiCadLibrary.OpenAsync(proPath));
    }

    // ── .pretty footprint library ─────────────────────────────────────────────

    [Fact]
    public async Task FootprintLibrary_SaveThenLoad_RoundTrips()
    {
        var prettyDir = Path.Combine(_tempDir, "MyLib.pretty");

        var lib = (KiCadFootprintLibrary)KiCadLibrary.CreateFootprintLib();
        lib.Add((KiCadPcbComponent)KiCadLibrary.CreateFootprint("R_0805"));
        lib.Add((KiCadPcbComponent)KiCadLibrary.CreateFootprint("C_0603"));
        await lib.SaveAsync(prettyDir);

        Directory.EnumerateFiles(prettyDir, "*.kicad_mod").Should().HaveCount(2);

        var reloaded = await KiCadFootprintLibrary.LoadAsync(prettyDir);
        reloaded.Count.Should().Be(2);
        reloaded.Contains("R_0805").Should().BeTrue();
        reloaded.Contains("C_0603").Should().BeTrue();
        reloaded["R_0805"].Should().NotBeNull();
        reloaded.HasErrors.Should().BeFalse();
    }

    [Fact]
    public async Task FootprintLibrary_OpenAsyncOnPrettyDir_ReturnsPcbLibrary()
    {
        var prettyDir = Path.Combine(_tempDir, "Opened.pretty");
        var lib = (KiCadFootprintLibrary)KiCadLibrary.CreateFootprintLib();
        lib.Add((KiCadPcbComponent)KiCadLibrary.CreateFootprint("LED_0805"));
        await lib.SaveAsync(prettyDir);

        var opened = await KiCadLibrary.OpenAsync(prettyDir);
        opened.Should().BeAssignableTo<IPcbLibrary>();
        ((IPcbLibrary)opened).Count.Should().Be(1);
    }

    [Fact]
    public async Task FootprintLibrary_SaveToStream_Throws()
    {
        var lib = (KiCadFootprintLibrary)KiCadLibrary.CreateFootprintLib();
        using var ms = new MemoryStream();
        await Assert.ThrowsAsync<NotSupportedException>(async () => await lib.SaveAsync(ms));
    }

    [Fact]
    public void FootprintLibrary_Remove_And_AddNonKiCad_Behavior()
    {
        var lib = new KiCadFootprintLibrary();
        lib.Add((KiCadPcbComponent)KiCadLibrary.CreateFootprint("X"));
        lib.Contains("X").Should().BeTrue();
        lib.Remove("X").Should().BeTrue();
        lib.Remove("missing").Should().BeFalse();
    }
}
