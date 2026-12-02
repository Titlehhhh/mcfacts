# mcfacts AI context

`mcfacts` turns PrismarineJS `minecraft-data` protocol definitions into a queryable protocol
data model and exposes that model through one surface: the `mcfacts` command. It is a protocol
facts provider: it does not generate code itself — consumers of the facts do.

The mental model is:

```text
minecraft-data protocol.json
-> ProtoDef parsing and validation
-> versioned type histories
-> packet/type repository
-> query and serialization services
-> CLI (JSON or TOON on stdout)
```

## Where the data lives

The `minecraft-data` checkout is resolved at run time by `McFacts.MinecraftData`:

1. `--data <checkout root>` — the folder that contains `data/`;
2. the `MCFACTS_DATA` environment variable;
3. otherwise the command fails with a load error naming both options.

Nothing about the checkout is compiled in: there is no generated constants file and no
build-time data copy. `MinecraftPaths.UseDataRoot` is called once by the CLI before any
loading happens.

## Protocol data flow

`minecraft-data` is the upstream data source. The Java protocol files are large generated
ProtoDef JSON documents; they are input data for the loader, not a fact source for authors —
ask the CLI instead.

`McFacts.ProtoCore` loads the versioned `protocol.json` files selected by
`minecraft-data/dataPaths.json`. `McFacts.Protodef` parses the JSON representation into typed
C# nodes such as containers, switches, mappers, arrays, options, buffers, bitfields, and
primitive/custom types.

`McFacts.Protocol` builds the usable protocol access layer:

- `ProtocolDataLoader` loads a configured protocol range.
- `HistoryBuilder` builds versioned histories and collapses adjacent identical structures.
- `ProtocolRepository` separates packet mappers from named protocol types.
- `ProtocolQueryService` exposes packet/type/schema/composition/stats queries.
- `ProtocolGraphBuilder` builds graph nodes and edges over packets, named types, native types,
  and ProtoDef shape nodes.
- `ProtocolRagChunker` emits deterministic structural chunks for embedding/search ingestion.
- `ProtocolSchemaSerializer` emits JSON or TOON.

`ProtocolModelCache` (`data build-cache`) writes the whole model — every unique in-range
`protocol.json` tree plus the type histories that point into it — into
`<checkout root>/.mcfacts/`, and `ProtocolDataLoader.LoadRepositoryAsync` reads it back when the
fingerprint of the data matches. The cache is optional: without it the model is built exactly as
described above.

## Packet and type separation

Packets are not just files or root JSON entries. They are derived from packet mapper types.

`ProtocolRepository` finds type histories whose id ends with `packet`. Each packet mapper is
expected to contain:

- `name`: a `mapper` from protocol packet id to packet name.
- `params`: a `switch` from packet name to packet payload type.

Packet payloads may be `void` or may point at named types. Type resolution is namespace-aware:
the repository tries local namespace names first and then shared/global names. This is why
manual raw-JSON inspection is easy to get wrong.

## CLI

```powershell
dotnet run --project src/McFacts.Cli -- stats --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- packets --filter "player|move" --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- packet play.toClient.keep_alive --data <checkout root> --format toon
dotnet run --project src/McFacts.Cli -- type ArmorTrimMaterial --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- composition play.toClient.keep_alive --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- graph --ns play --direction toClient --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- chunks --kind type --filter command_node --data <checkout root> --format json
```

After `dotnet pack` and `dotnet tool install`, the same commands are `mcfacts <command> ...`.

## Current CLI commands

```text
packets [--filter text] [--format json|toon]
types [--filter text] [--format json|toon]
native-types [--format json|toon]
types-by-kind [--format json|toon]
usage [--top N] [--kind packet|type|shape|native] [--format json|toon]
users <packet|type|native|shape-id> [--format json|toon]
deps <packet|type-id> [--format json|toon]
packet <packet-id> [--format json|toon]
type <type-id> [--format json|toon]
composition <packet-id> [--format json|toon]
ids <packet-id> [--format json|toon]
ids --pv <N> [--ns namespace] [--direction toClient|toServer] [--format json|toon]
chunks [--kind all|packet|type] [--filter text] [--max-chars N] [--format json|toon]
stats [--format json|toon]
versions [--format json|toon]
entity-types [--pv N] [--filter text] [--format json|toon]
order [--format json|toon]
graph [--ns play] [--direction toClient] [--include-types false] [--format json|toon]
data build-cache [--format json|toon]
```

Every command accepts `--data <checkout root>` (see "Where the data lives").

Exit codes:

```text
0 ok
1 unexpected error
2 invalid args
3 not found
4 load error
5 invalid format
```

## Known design boundaries

- The protocol access layer (`McFacts.Protocol`) is the single source for CLI answers
  and for any future surface.
- Code generation is out of scope. `mcfacts` provides protocol facts; code is generated by
  consumers of those facts.
- The CLI stays thin over the protocol access layer.
- Raw `minecraft-data` is not a fact source for authors: use the CLI, and treat a missing
  answer as a CLI gap. Reading raw files is limited to loader/parser work by human
  developers.
- Avoid internal shorthand for the protocol access layer in public prose. Prefer
  `protocol core`, `protocol access layer`, or `protocol data model`.
