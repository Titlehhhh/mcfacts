# McFacts.Cli Agent Instructions

This project is the normal stdout command-line surface for agents and scripts.

## Rules

- Keep stdout reserved for the requested payload.
- Write errors and usage to stderr.
- Preserve documented exit codes.
- Keep the CLI thin over `ProtocolDataLoader`, `ProtocolQueryService`, and
  `ProtocolGraphBuilder`.
- Resolve the data checkout once, at the top of the run, through
  `MinecraftPaths.UseDataRoot(...)`; do not resolve paths inside command handling.
- `McFacts.Cli` is packed as the `mcfacts` tool (`PackAsTool`, `ToolCommandName`), so keep
  stdout free of build banners and diagnostic chatter.

## Smoke Checks

```powershell
dotnet run --project src/McFacts.Cli -- stats --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- packet play.toClient.keep_alive --data <checkout root> --format toon
dotnet run --project src/McFacts.Cli -- packet definitely_missing_packet --data <checkout root> --format json
```
