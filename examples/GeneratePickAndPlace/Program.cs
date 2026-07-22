// ============================================================================
// Example: Generating a pick-and-place (position) file from a KiCad board
// ============================================================================
//
// Loads a .kicad_pcb and writes a CMD/CPL-style position file: reference, value,
// footprint, X/Y (mm, board coordinates), rotation (degrees), and side (top/
// bottom, from the footprint's placement layer). Power/flag pseudo-parts and
// footprints excluded from position files are skipped.
//
//   dotnet run --project examples/GeneratePickAndPlace -- board.kicad_pcb
//
// ============================================================================

using OriginalCircuit.KiCad.Models.Pcb;
using OriginalCircuit.KiCad.Serialization;

if (args.Length < 1)
{
    Console.WriteLine("Usage: GeneratePickAndPlace <board.kicad_pcb>");
    return;
}

var path = args[0];
if (!File.Exists(path))
{
    Console.Error.WriteLine($"File not found: {path}");
    return;
}

var pcb = await PcbReader.ReadAsync(path);

static string? Property(KiCadPcbComponent c, string name)
{
    foreach (var p in c.Properties)
        if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            return p.Value;
    return null;
}

var rows = new List<(string Ref, string Val, string Fp, double X, double Y, double Rot, string Side)>();
foreach (var c in pcb.Components.OfType<KiCadPcbComponent>())
{
    var reference = Property(c, "Reference");
    if (string.IsNullOrEmpty(reference) || reference.StartsWith('#'))
        continue; // unplaced or power/flag pseudo-part
    if (c.Attributes.HasFlag(FootprintAttribute.ExcludeFromPosFiles) || c.Attributes.HasFlag(FootprintAttribute.BoardOnly))
        continue;

    var side = c.LayerName == "B.Cu" ? "bottom" : "top";
    rows.Add((reference, Property(c, "Value") ?? "", c.Name,
        c.Location.X.ToMm(), c.Location.Y.ToMm(), c.Rotation, side));
}

rows.Sort((a, b) => string.CompareOrdinal(a.Ref, b.Ref));

Console.WriteLine($"Pick-and-place for {Path.GetFileName(path)} — {rows.Count} placement(s)\n");
Console.WriteLine($"{"Ref",-8} {"X(mm)",10} {"Y(mm)",10} {"Rot",6}  Side");
foreach (var r in rows)
    Console.WriteLine($"{r.Ref,-8} {r.X,10:0.###} {r.Y,10:0.###} {r.Rot,6:0.#}  {r.Side}");

var csvPath = Path.ChangeExtension(path, ".pos.csv");
await using (var w = new StreamWriter(csvPath))
{
    await w.WriteLineAsync("Designator,Val,Package,Mid X,Mid Y,Rotation,Layer");
    foreach (var r in rows)
        await w.WriteLineAsync(
            $"{r.Ref},\"{r.Val}\",\"{r.Fp}\",{r.X:0.####}mm,{r.Y:0.####}mm,{r.Rot:0.##},{r.Side}");
}
Console.WriteLine($"\nWrote {csvPath}");
