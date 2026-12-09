# Interface and Function Contract — BF-FACTORY-P2-01

## Boundary declaration
| ID | Interface/type | Namespace/module | Owning layer | Source file | EXISTING/NEW/PROPOSED |
|---|---|---|---|---|---|
| IF-01 | `StarterAdapterRegistry` | `Engine.Generation` | Engine | `src/BusinessForge.Engine/Generation/StarterAdapterRegistry.cs` | EXISTING (extend plugin ABI) |
| IF-02 | `FactoryTools` | `BusinessForge.Mcp` | MCP | `tools/BusinessForge.Mcp/FactoryTools.cs` | EXISTING (extend role tools) |

## Method inventory
| Method ID | Declaring interface | Exact signature | Caller | Implementation | Side effects | Cancellation |
|---|---|---|---|---|---|---|
| FN-01 | `StarterAdapterRegistry` | `RegisterExternalPlugin(pluginManifest, adapter)` | Host / CLI | `StarterAdapterRegistry.cs` | Validates capability & ownership | N/A |

## Dependency rules
| From | To | Allowed? | Reason / architecture rule |
|---|---|---|---|
| Plugin | `StarterAdapterRegistry` | YES | Versioned public extension ABI |

## Compile and contract checks
- Compile command: `dotnet test tests/BusinessForge.Engine.Tests -c Release -nodeReuse:false`
- Contract test project: `tests/BusinessForge.Engine.Tests`
- DI registration: `StarterAdapterRegistry` + `Mcp` host
- Runtime wiring entry point: `ApplicationGeneratorCli.cs`
- Negative test proving invalid behavior is rejected: Duplicate plugin ID or colliding output path rejected
