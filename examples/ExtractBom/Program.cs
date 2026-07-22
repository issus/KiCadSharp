// ============================================================================
// Example: Extracting a Bill of Materials from a KiCad board
// ============================================================================
//
// Loads a .kicad_pcb, groups its placed footprints into BOM lines with
// KiCadBomBuilder, and prints a grouped table plus CSV. Footprints marked
// exclude-from-BOM/board-only are dropped and DNP parts are grouped separately.
//
//   dotnet run --project examples/ExtractBom -- board.kicad_pcb
//
// ============================================================================

using OriginalCircuit.KiCad.Connectivity;
using OriginalCircuit.KiCad.Serialization;

if (args.Length < 1)
{
    Console.WriteLine("Usage: ExtractBom <board.kicad_pcb>");
    return;
}

var path = args[0];
if (!File.Exists(path))
{
    Console.Error.WriteLine($"File not found: {path}");
    return;
}

var pcb = await PcbReader.ReadAsync(path);
var bom = KiCadBomBuilder.FromBoard(pcb);

Console.WriteLine($"BOM for {Path.GetFileName(path)}");
Console.WriteLine($"  {bom.Lines.Count} line(s), {bom.TotalComponents} component(s), " +
                  $"{bom.PopulatedComponents} populated\n");

Console.WriteLine($"{"Qty",-4} {"Value",-16} {"Footprint",-34} References");
Console.WriteLine(new string('-', 90));
foreach (var line in bom.Lines)
{
    var value = line.Value.Length > 15 ? line.Value[..15] : line.Value;
    var fp = (line.Footprint ?? "").Length > 33 ? line.Footprint![..33] : line.Footprint ?? "";
    var dnp = line.Dnp ? " [DNP]" : "";
    Console.WriteLine($"{line.Quantity,-4} {value,-16} {fp,-34} {string.Join(", ", line.References)}{dnp}");
}

// CSV
var csvPath = Path.ChangeExtension(path, ".bom.csv");
await using (var w = new StreamWriter(csvPath))
{
    await w.WriteLineAsync("Reference,Value,Footprint,Quantity,DNP");
    foreach (var line in bom.Lines)
        await w.WriteLineAsync(
            $"\"{string.Join(" ", line.References)}\",\"{line.Value}\",\"{line.Footprint}\",{line.Quantity},{(line.Dnp ? "yes" : "no")}");
}
Console.WriteLine($"\nWrote {csvPath}");
