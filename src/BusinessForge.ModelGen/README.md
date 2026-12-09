# ModelGen

This is the compiler and CLI for BusinessForge's versioned business definitions.
`Program.cs` only composes the command with its ports and maps errors to the CLI
exit code. Keep the same project path when calling it from MSBuild or scripts.

| Folder | Responsibility |
| --- | --- |
| `Cli/` | Select validation, previews or generation. Own user-facing output and exit behavior. |
| `Parsing/` | CLI flag validation and low-level JSON readers. |
| `Compilation/` | Through `IManifestCompiler`, validate the entire batch and build typed IR and preview data before any output is written. |
| `Validation/`, `Binding/` | Check semantics and resolve business symbols, permissions, rules and relationships. |
| `IR/` | Typed business definitions, generation plans and revision comparison. No console or filesystem writes. |
| `Emitters/` | Render target artifacts. `IModelSourceEmitter` returns C#/TypeScript text from the validated manifest snapshot; typed IR drives the EF, inspection and seed paths. |
| `Execution/` | Run or simulate an execution graph; share stage planning between direct execution and code emission. |
| `Output/` | Write only changed generated files as UTF-8 without BOM. |
| `templates/` | Compiler-owned backend and frontend templates; existing paths are consumed by generation scripts. |

Generation flow: options → `IManifestCompiler` → `IModelSourceEmitter` → output.
Preview commands do not write generated files. Flow simulation remains fixture-only;
it does not dispatch real business callables. The existing model emitter keeps
the validated JSON projection for output compatibility; do not add independent
business definitions to it.

From the repository root, run `dotnet build src/BusinessForge.ModelGen -c Release`
and `bash scripts/verify.sh` to check the compiler and its integration.
