# mcfacts

Protocol facts for the Minecraft **Java** protocol from the command line: packet and type
schemas, numeric wire ids per protocol version, packet composition, usage/dependency graphs —
printed as JSON or [TOON](https://github.com/toon-format/toon).

Extracted from [Titlehhhh/minecraft-protocol-fs](https://github.com/Titlehhhh/minecraft-protocol-fs):
facts about the Minecraft protocol.

`mcfacts` is a read-only surface over a [minecraft-data](https://github.com/PrismarineJS/minecraft-data)
checkout. It does not generate code and it does not own the data: it answers questions about
the protocol as `minecraft-data` describes it.

## Requirements

- .NET SDK 11 — pinned in `global.json`
- a `minecraft-data` checkout: `git clone https://github.com/PrismarineJS/minecraft-data`

## Pointing at the data

The checkout location is resolved at run time — nothing is baked into the binary at build
time. In priority order:

1. `--data <checkout root>` — the folder that **contains** `data/` (not `data/` itself);
2. the `MCFACTS_DATA` environment variable, same meaning;
3. neither set → the command stops with a message telling you to use one of the two.

## Run

```powershell
# from the repository root; --data points at the minecraft-data checkout root
dotnet run --project src/McFacts.Cli -- versions --data ../minecraft-data --format toon
dotnet run --project src/McFacts.Cli -- packet play.toClient.teams --data ../minecraft-data --format toon
dotnet run --project src/McFacts.Cli -- ids play.toClient.teams --data ../minecraft-data --format toon
```

Set `MCFACTS_DATA` once in the shell to drop `--data` from every call:

```powershell
$env:MCFACTS_DATA = "C:\path\to\minecraft-data"
dotnet run --project src/McFacts.Cli -- stats --format toon
```

Install as a local/global tool (build output only — the package is not published to a feed):

```powershell
dotnet pack src/McFacts.Cli -c Release
dotnet tool install --global --prerelease --add-source ./artifacts/packages mcfacts
mcfacts versions --data ../minecraft-data --format toon
```

`--prerelease` is needed because the version (`0.1.0-alpha.1`) is a prerelease; pin it with
`--version 0.1.0-alpha.1` instead if you prefer.

## Packaging: pointer package plus RID packages

The CLI is Native AOT, so every shipped binary is platform-specific. The project packs a
small **pointer package** (`mcfacts.<version>.nupkg`, metadata only) that lists one
**RID package** per platform (`mcfacts.<rid>.<version>.nupkg`, one self-contained native
binary). `dotnet tool install` reads the pointer, picks the package for the current machine
and runs the native binary; installing the same pointer on another OS picks that OS's package.

`ToolPackageRuntimeIdentifiers` lists the platforms the package supports:

```text
win-x64; linux-x64; linux-arm64; osx-arm64; osx-x64
```

Native AOT cannot cross-compile between operating systems, so a machine can only build the
package(s) for its own OS. Plain `dotnet pack` creates the pointer package and the RID packages
this host can build; on Windows that is only `win-x64`.

```powershell
# pointer package + every RID this host can publish (win-x64 on Windows)
dotnet pack src/McFacts.Cli -c Release

# one RID, on a host with the same OS
dotnet pack src/McFacts.Cli -c Release -r linux-x64      # Linux x64 runner
dotnet pack src/McFacts.Cli -c Release -r linux-arm64    # Linux arm64 runner
dotnet pack src/McFacts.Cli -c Release -r osx-arm64      # macOS arm64 runner
dotnet pack src/McFacts.Cli -c Release -r osx-x64        # macOS x64 runner
```

All packages land in `artifacts/packages/`. A release needs the pointer package plus every RID
package; build the pointer once on any host and each RID package on its matching runner.
Release packages carry no `*.pdb`.

`dotnet build` without a RID is unaffected: it still produces the framework-dependent
development output.

## Commands

`mcfacts --help` is the canonical list, including every option and its default; each subcommand
also answers `<command> --help`. At a glance:

| Command | Answers |
| --- | --- |
| `packets`, `types`, `native-types`, `types-by-kind` | What exists, optionally filtered, grouped by kind |
| `packet`, `type` | The schema of one packet or type in every protocol range it exists in |
| `usage`, `users`, `deps` | Who uses a target, and what a packet or type depends on |
| `composition` | The named types a packet is composed of |
| `ids` | Numeric wire ids of one packet, or of every packet at one protocol version |
| `chunks` | Deterministic RAG text chunks built from packets and types |
| `stats`, `versions`, `entity-types` | Counts, protocol-number-to-release mapping, entity registries |
| `order`, `graph` | Type build order and the packet/type dependency graph |
| `validate` | Data-integrity check: problems on stderr, exit code 5 |
| `data build-cache` | Precompute the model next to a checkout |

Every command takes `--data <checkout root>` and `--format json|toon` (default `json`).

Exit codes: `0` ok, `1` unexpected error, `2` invalid args, `3` not found,
`4` data load error, `5` data validation failed.

An invalid option value — `--format`, `--kind`, `--pv`, `--top`, `--max-chars`, or a missing
argument — is invalid args (`2`), never a data error: the CLI checks the request before it
touches the checkout.

## Precomputed model cache

Parsing every `protocol.json` and rebuilding the versioned type histories is the expensive part
of a run. `mcfacts data build-cache --data <checkout root>` stores that model once in
`<checkout root>/.mcfacts/model-v<format>-<fingerprint>.bin` (about 0.6 MB); every later
command reads it instead of parsing the data again, which roughly halves `stats` and a third of
`packet`/`ids`.

The cache is optional and local to the checkout: it is never part of the tool package and
nothing requires it. A missing, unreadable, corrupt or stale file only costs a normal load. The
file name carries a fingerprint of `dataPaths.json`, the size and modification time of every
in-range `protocol.json`, and the protocol-number-to-file mapping, so editing the data (or
switching to another checkout) invalidates it automatically; run `data build-cache` again to
rebuild it.

## Layout

```text
src/McFacts.Protodef       ProtoDef JSON model (containers, switches, mappers, arrays, bitfields, primitives)
src/McFacts.MinecraftData  run-time resolution of the minecraft-data checkout (--data / MCFACTS_DATA)
src/McFacts.ProtoCore      loads and validates versioned protocol.json files
src/McFacts.Protocol       protocol access layer: histories, queries, composition, graph, JSON/TOON output
src/McFacts.Cli            the mcfacts command
```

## Build

```powershell
dotnet build McFacts.slnx
```
