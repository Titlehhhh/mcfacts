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
dotnet pack src/McFacts.Cli -c Release -o ./nupkg
dotnet tool install --global --add-source ./nupkg mcfacts
mcfacts versions --data ../minecraft-data --format toon
```

## Commands

```text
packets [--filter text]                      types [--filter text]
native-types                                 types-by-kind
usage [--top N] [--kind packet|type|shape|native]
users <id>                                   deps <id>
packet <packet-id>                           type <type-id>
composition <packet-id>
ids <packet-id>                              ids --pv N [--ns play] [--direction toClient|toServer]
chunks [--kind all|packet|type] [--filter text] [--max-chars N]
stats                                        versions
entity-types [--pv N] [--filter text]
order                                        graph [--ns play] [--direction toClient] [--include-types false]
data build-cache
```

Every command takes `--data <checkout root>` and `--format json|toon` (default `json`).

Exit codes: `0` ok, `1` unexpected error, `2` invalid args, `3` not found, `4` load error,
`5` invalid format.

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
