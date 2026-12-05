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
build-time data copy. `DataRoot.Resolve` is the only place that knows the rules (argument
before environment variable, absolute path, `data/` must exist), the CLI calls it once before
any loading happens, and every loader takes the resolved `DataRoot` as a parameter.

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

The model is built in memory on every run: there is no precomputed artifact to create, keep
invalidated, or ship alongside the checkout.

## Packet and type separation

Packets are not just files or root JSON entries. They are derived from packet mapper types.

`ProtocolRepository` finds type histories whose id ends with `packet`. Each packet mapper is
expected to contain:

- `name`: a `mapper` from protocol packet id to packet name.
- `params`: a `switch` from packet name to packet payload type.

Packet payloads may be `void` or may point at named types. Type resolution is namespace-aware:
the repository tries local namespace names first and then shared/global names. This is why
manual raw-JSON inspection is easy to get wrong.

Type histories are keyed by canonical path: a path declared once is its own key, while several
paths that differ only by case are merged into one history whose key is the first path with its
last segment Pascalized (`play.toClient.foo` → `play.toClient.Foo`). Lookup builds its candidates
with the same function, so a merged key is always resolvable.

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

## CLI commands

The canonical command list is `mcfacts --help`; `README.md` carries a one-line-per-command
overview. There is no second list here to drift from it.

Every command accepts `--data <checkout root>` (see "Where the data lives"). Every command
except `validate` accepts `--format json|toon`; `validate` writes diagnostics, not a payload.

Exit codes:

```text
0 ok
1 unexpected error
2 invalid args
3 not found
4 data load error
5 data validation failed
```

An invalid option value (`--format`, `--kind`, `--pv`, `--top`, `--max-chars`) and a missing
argument are invalid args (`2`): the CLI validates the request, including `--format`, in
`CommandContext` before it loads anything. `--version` always exits 0.

The data-integrity validator (`validate`) reports its problems on stderr and exits 5; a
missing packet, type or protocol version exits 3; anything raised by an internal invariant is
unexpected and exits 1.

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
