# MinecraftData Agent Instructions

This project resolves a `minecraft-data` checkout at run time and exposes it as a value.

## Rules

- Treat `minecraft-data` as upstream input data.
- `DataRoot.Resolve` is the only place that knows the resolution rules; loaders take a
  `DataRoot` parameter and never read process-wide state.
- Failures to resolve or read the checkout throw `ProtocolDataException` (a data load error),
  not `InvalidOperationException`.
- Do not update or normalize vendored protocol data unless the task explicitly asks for an
  upstream-data update.
- Raw `minecraft-data`: the rule and its only exceptions live in the facts root `AGENTS.md`.
- Keep generated absolute path helpers out of source-control decisions unless the project
  explicitly changes generation.

