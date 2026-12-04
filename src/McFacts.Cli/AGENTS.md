# McFacts.Cli Agent Instructions

This project is the normal stdout command-line surface for agents and scripts.

## Rules

- Keep stdout reserved for the requested payload.
- Write errors and usage to stderr.
- Preserve documented exit codes:
  `0` ok, `1` unexpected error, `2` invalid args, `3` not found, `4` data load error,
  `5` data validation failed. An invalid option value is `2`, never a data error.
- Keep the CLI thin over `ProtocolDataLoader`, `ProtocolQueryService`, and
  `ProtocolGraphBuilder`.
- Resolve the data checkout once, at the top of the run, through `DataRoot.Resolve`; do not
  resolve paths inside command handling. Handlers receive the resolved `DataRoot`.
- Validate options in one place. Each run builds one `CommandContext`
  (`CommandContext.Create`), which validates `--format` and exposes the lazily loaded
  repository, usage queries and catalogue. Handlers take the context plus plain values, never
  `ParseResult` or `Option<T>`.
- Loading is lazy and happens in the context: `versions` and `validate` must not build the
  protocol model, and a malformed request (for example `ids` without an id or `--pv`,
  `--ns` without `--pv`, or `validate --format`) must fail with `2` before any file is read.
- `McFacts.Cli` is packed as the `mcfacts` tool (`PackAsTool`, `ToolCommandName`), so keep
  stdout free of build banners and diagnostic chatter.

## Smoke Checks

```powershell
dotnet run --project src/McFacts.Cli -- stats --data <checkout root> --format json
dotnet run --project src/McFacts.Cli -- packet play.toClient.keep_alive --data <checkout root> --format toon
dotnet run --project src/McFacts.Cli -- packet definitely_missing_packet --data <checkout root> --format json
```
