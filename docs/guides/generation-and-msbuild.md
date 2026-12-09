# Business-to-code generation and MSBuild orchestration

Run from the repository root after bootstrapping dependencies. [Repository quickstart](../../README.md#commands-in-order) · [Model editing example](../../README.md#model--net--typescript-using-msbuild)

```bash
dotnet msbuild BusinessForge.Build.proj -t:ValidateBusiness
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
```

## MSBuild targets and implementation status

| Target | Action |
|---|---|
| `ValidateBusiness` | Validate manifests with NJsonSchema and semantic checks. |
| `GenerateModels` | Validate, then generate C# and TypeScript models and export EF Core context source. |
| `BuildBackend` | Generate models and build the .NET solution. |
| `BuildFrontend` | Generate models and build Studio with the TypeScript and Vite toolchain. |
| `FullBuild` | Run both builds. The default configuration is Release. |

ModelGen validates v1 manifests and compiles typed Business IR for supported features. Its current emitters write models to `src/BusinessForge.GeneratedModels/Generated/` and `src/BusinessForge.Studio/src/generated/`. EF Core contexts are exported under `src/BusinessForge.GeneratedModels/Generated/Persistence/`. [Build project](../../BusinessForge.Build.proj)

## Starter generation and verification

Use the application factory CLI for separate generation of a starter .NET/React solution. Use `bash scripts/verify.sh` for the platform Release checks, including lint and contract tests. The catalog and verification targets below are also implemented. [Starter CLI](cli.md#application-factory-cli) · [Quality gates](../operations/quality-gates.md) · [Generation policy](../architecture/generation/dependency-and-generation-policy.md#msbuild-target-contract)

## Reproducible toolchain and dependency pins

Use the .NET SDK pinned in `global.json` and the Node 22 toolchain from the quality guide. Bootstrap installs from the Studio and lint pnpm lockfiles and pins the Clean Architecture template to `10.8.0`. Review the template's transitive package licenses separately before using it for generation. [Bootstrap script](../../scripts/init.sh) · [Dependency policy](../architecture/generation/oss-first-adr.md)

## v2 upgrade status

Factory view metadata and standalone previews use a separate script over the existing pinned ModelGen; runtime Flow manifests cannot be exported as executable apps yet. [Runnable scope](../architecture/platform/v2-flow-upgrade.md#modelview-inventory-and-generation).

## Template Catalog and local pipeline

| Target | Steps |
| --- | --- |
| `GenerateTemplateCatalog` | Regenerate the native catalog outputs. |
| `CheckTemplateCatalog` | Compare a fresh catalog projection without editing repo files. |
| `CatalogPipeline` | Generate the catalog, then verify the workspace. |
| `VerifyWorkspace` | Run workspace verification without regenerating native files. |
| `VerifyWorkspaceFull` | Install locked pnpm dependencies and run extended generation checks. |

Run any target with `dotnet msbuild BusinessForge.Build.proj -t:<target>`.
macOS/Linux use Bash; Windows uses PowerShell 7 delegating to Git for Windows
Bash. Override with `-p:PipelineShell=bash` or `-p:PipelineShell=pwsh`.
None of these targets commits, pushes or applies a migration.
