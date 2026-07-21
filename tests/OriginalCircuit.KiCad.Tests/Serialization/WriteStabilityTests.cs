using FluentAssertions;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Serialization;

/// <summary>
/// Proves the writer is a stable fixed point: once KiCadSharp has written a document, reading it back
/// through the model and writing it again is byte-identical. This is the guarantee that the canonical,
/// KiCad-exact number formatting is deterministic and carries no original-text replay — a second pass
/// can never drift.
/// </summary>
public class WriteStabilityTests
{
    private static string TestDataDir => Path.Combine(
        Path.GetDirectoryName(typeof(WriteStabilityTests).Assembly.Location)!, "TestData", "RealWorld");

    private static IEnumerable<object[]> Files(string extension)
    {
        if (!Directory.Exists(TestDataDir))
            yield break;
        foreach (var f in Directory.EnumerateFiles(TestDataDir, "*" + extension, SearchOption.AllDirectories))
            yield return [Path.GetRelativePath(TestDataDir, f)];
    }

    public static IEnumerable<object[]> Pcbs() => Files(".kicad_pcb");
    public static IEnumerable<object[]> Schs() => Files(".kicad_sch");
    public static IEnumerable<object[]> Syms() => Files(".kicad_sym");
    public static IEnumerable<object[]> Mods() => Files(".kicad_mod");

    [Theory]
    [MemberData(nameof(Pcbs))]
    public async Task Pcb_WriteIsIdempotent(string relativePath)
    {
        var path = Path.Combine(TestDataDir, relativePath);
        var first = PcbWriter.WriteToString(await PcbReader.ReadAsync(path));
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(first));
        var second = PcbWriter.WriteToString(await PcbReader.ReadAsync(ms));
        second.Should().Be(first, $"'{relativePath}' must be a stable fixed point");
    }

    [Theory]
    [MemberData(nameof(Schs))]
    public async Task Sch_WriteIsIdempotent(string relativePath)
    {
        var path = Path.Combine(TestDataDir, relativePath);
        var first = SchWriter.WriteToString(await SchReader.ReadAsync(path));
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(first));
        var second = SchWriter.WriteToString(await SchReader.ReadAsync(ms));
        second.Should().Be(first, $"'{relativePath}' must be a stable fixed point");
    }

    [Theory]
    [MemberData(nameof(Syms))]
    public async Task SymLib_WriteIsIdempotent(string relativePath)
    {
        var path = Path.Combine(TestDataDir, relativePath);
        var first = SymLibWriter.WriteToString(await SymLibReader.ReadAsync(path));
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(first));
        var second = SymLibWriter.WriteToString(await SymLibReader.ReadAsync(ms));
        second.Should().Be(first, $"'{relativePath}' must be a stable fixed point");
    }

    [Theory]
    [MemberData(nameof(Mods))]
    public async Task Footprint_WriteIsIdempotent(string relativePath)
    {
        var path = Path.Combine(TestDataDir, relativePath);
        var first = FootprintWriter.WriteToString(await FootprintReader.ReadAsync(path));
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(first));
        var second = FootprintWriter.WriteToString(await FootprintReader.ReadAsync(ms));
        second.Should().Be(first, $"'{relativePath}' must be a stable fixed point");
    }
}
