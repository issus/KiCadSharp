# ADR 0002: Defaults seeded by the `KiCadLibrary.Create*` factories

## Status

Accepted

## Context

`KiCadLibrary.CreatePcb/CreateSch/CreateSymLib/CreateFootprint` return new, empty documents. KiCad
files carry a format `version`, a `generator`/`generator_version`, and (for boards) a layer table,
paper size, and net 0. Choosing these defaults is a judgment call: the values are not derivable from
an empty model, but a document missing them is not a file KiCad will open cleanly.

## Decision

The factories seed the following:

| Field | PCB | Schematic | Symbol lib | Footprint |
|---|---|---|---|---|
| `version` | `20231120` | `20231120` | `20231120` | `20231120` |
| `generator` | `pcbnew` | `eeschema` | `kicad_symbol_editor` | `pcbnew` |
| `generator_version` | `8.0` | `8.0` | `8.0` | `8.0` |

- **Version `20231120`** is `*Reader.MaxTestedVersion` — the newest format this library is validated to
  round-trip. Seeding the tested version (rather than a newer nightly) keeps created files inside the
  round-trip guarantee.
- **`generator` uses KiCad's own tool tokens** (`pcbnew`/`eeschema`/`kicad_symbol_editor`), written as
  quoted strings (`GeneratorIsSymbol = false`, the KiCad 7/8 form), so downstream KiCad tooling treats
  the files as ordinary native output. Callers who want provenance can overwrite `Generator`.
- **`CreatePcb` additionally seeds** the canonical 2-layer copper + technical layer table, `paper "A4"`,
  a board thickness of 1.6 mm, and net 0 (the mandatory unconnected net). It does **not** seed a
  `setup`/stackup block — pcbnew fills sensible defaults on open, and an incomplete stackup is worse
  than none.

## Consequences

- Created documents open in KiCad 7/8/9 without a version-mismatch warning.
- The defaults are a starting point, not a policy: every seeded field is a public settable property.
- When `KiCadSaveOptions` gains a target-version knob (spec §2.4.4), the seeded version should follow the
  requested version instead of the constant.
