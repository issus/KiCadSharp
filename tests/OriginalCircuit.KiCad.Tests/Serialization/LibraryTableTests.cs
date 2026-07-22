using FluentAssertions;
using OriginalCircuit.KiCad.Models;
using OriginalCircuit.KiCad.SExpression;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Serialization;

public class LibraryTableTests
{
    private const string SymLibTable = """
        (sym_lib_table
          (version 7)
          (lib (name "Device")(type "KiCad")(uri "${KICAD9_SYMBOL_DIR}/Device.kicad_sym")(options "")(descr "Device symbols"))
          (lib (name "MyLib")(type "KiCad")(uri "${KIPRJMOD}/MyLib.kicad_sym")(options "")(descr ""))
        )
        """;

    [Fact]
    public void Parse_ReadsEntriesAndVersion()
    {
        var table = LibraryTableReader.Parse(SExpressionReader.Read(SymLibTable));

        table.RootToken.Should().Be("sym_lib_table");
        table.IsFootprintTable.Should().BeFalse();
        table.Version.Should().Be(7);
        table.Libraries.Should().HaveCount(2);

        var device = table["Device"]!;
        device.Type.Should().Be("KiCad");
        device.Uri.Should().Be("${KICAD9_SYMBOL_DIR}/Device.kicad_sym");
        device.Description.Should().Be("Device symbols");
    }

    [Fact]
    public void ResolveUri_ExpandsPathVariables()
    {
        var table = LibraryTableReader.Parse(SExpressionReader.Read(SymLibTable));
        var vars = new Dictionary<string, string> { ["KIPRJMOD"] = "/home/me/proj" };

        table.ResolvePath("MyLib", vars).Should().Be("/home/me/proj/MyLib.kicad_sym");
        // Unknown variable is left intact rather than blanked.
        KiCadLibraryTable.ResolveUri("${NOPE}/x", vars).Should().Be("${NOPE}/x");
    }

    [Fact]
    public void RoundTrip_PreservesEntries()
    {
        var first = LibraryTableReader.Parse(SExpressionReader.Read(SymLibTable));
        var text = LibraryTableWriter.WriteToString(first);
        var second = LibraryTableReader.Parse(SExpressionReader.Read(text));

        second.Version.Should().Be(first.Version);
        second.Libraries.Select(l => (l.Name, l.Uri))
            .Should().Equal(first.Libraries.Select(l => (l.Name, l.Uri)));

        // Write is a stable fixed point.
        LibraryTableWriter.WriteToString(second).Should().Be(text);
    }

    [Fact]
    public void FootprintTable_DetectedByRootToken()
    {
        var fp = LibraryTableReader.Parse(SExpressionReader.Read(
            "(fp_lib_table (lib (name \"Lib\")(type \"KiCad\")(uri \"x.pretty\")(options \"\")(descr \"\")))"));
        fp.IsFootprintTable.Should().BeTrue();
    }
}
