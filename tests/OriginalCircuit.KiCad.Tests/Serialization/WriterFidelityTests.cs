using System.Text;
using FluentAssertions;
using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;
using Xunit;

namespace OriginalCircuit.KiCad.Tests.Serialization;

/// <summary>
/// Byte-level fidelity guarantees for the writer: KiCad files are UTF-8 without a BOM and end
/// with a single trailing newline, and <c>WriteToString</c> reproduces those bytes exactly.
/// </summary>
public class WriterFidelityTests
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private static KiCadPcb MinimalPcb()
    {
        var pcb = new KiCadPcb { Version = 20231120, Generator = "pcbnew", GeneratorVersion = "8.0" };
        pcb.AddNet(0, "");
        return pcb;
    }

    [Fact]
    public async Task WriteAsync_EmitsNoByteOrderMark()
    {
        var pcb = MinimalPcb();
        using var ms = new MemoryStream();
        await PcbWriter.WriteAsync(pcb, ms);
        var bytes = ms.ToArray();

        bytes.Take(3).Should().NotEqual(Utf8Bom);
        // First character is the opening paren of the root node.
        bytes[0].Should().Be((byte)'(');
        // KiCad files end with exactly one trailing newline.
        bytes[^1].Should().Be((byte)'\n');
    }

    [Fact]
    public async Task WriteToString_EqualsOnDiskBytes()
    {
        var pcb = MinimalPcb();

        var text = PcbWriter.WriteToString(pcb);

        using var ms = new MemoryStream();
        await PcbWriter.WriteAsync(pcb, ms);
        var fromStream = Encoding.UTF8.GetString(ms.ToArray());

        text.Should().Be(fromStream);
        text.Should().EndWith("\n");
        text.Should().NotStartWith("﻿");
    }
}
