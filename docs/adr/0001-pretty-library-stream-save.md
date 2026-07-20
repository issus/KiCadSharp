# ADR 0001: `.pretty` footprint libraries cannot be saved to a single stream

## Status

Accepted

## Context

`OriginalCircuit.Eda.Abstractions.ILibrary` mandates two save overloads:

```csharp
ValueTask SaveAsync(string path, SaveOptions? options = null, CancellationToken ct = default);
ValueTask SaveAsync(Stream stream, SaveOptions? options = null, CancellationToken ct = default);
```

The stream overload is natural for Altium's single-file OLE-compound `.PcbLib`/`.SchLib`. KiCad,
however, models a footprint library as a **`.pretty` directory** containing one `.kicad_mod` file
per footprint. A directory has no single-stream serialization.

## Decision

`KiCadFootprintLibrary.SaveAsync(string path, …)` treats `path` as the target `.pretty` directory,
creating it if needed and writing each footprint as `<FootprintName>.kicad_mod`.

`KiCadFootprintLibrary.SaveAsync(Stream, …)` throws `NotSupportedException` with a message directing
callers to the directory-based overload (or to `FootprintWriter.WriteAsync` for a single footprint).

We deliberately do **not** invent a zip/tar encoding for the stream overload: it would not be a real
KiCad artifact, and no KiCad tooling would consume it. Callers that need a single-blob transport should
choose and own that container format themselves.

By contrast, `KiCadSymLib` (`.kicad_sym`) *is* a single file, so its stream overload works normally.

## Consequences

- Code that is generic over `ILibrary` and calls the stream overload will throw for footprint libraries.
  Callers must use the string/directory overload for `.pretty` libraries.
- `KiCadFootprintLibrary` additionally exposes `DirectoryPath` (the source directory) and a static
  `LoadAsync(directory)` factory, neither of which is on the interface.
