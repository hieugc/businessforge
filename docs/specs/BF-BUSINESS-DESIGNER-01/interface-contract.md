# Interface Contract — BF-BUSINESS-DESIGNER-01

Reuses `IProjectRevisionValidator` (`src/BusinessForge.Application/Features/Projects/Validate/IProjectRevisionValidator.cs`) and `IManifestCompiler` (`src/BusinessForge.ModelGen/Compilation/IManifestCompiler.cs`).

```ts
export interface FeatureOperationDraft {
  readonly id: string; // Stable ID preserved across renames
  featureId: string;
  operationId: string;
  kind: 'query' | 'command' | 'crud' | 'action';
  method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  path: string;
  implementation: 'generated' | 'custom';
}

export function upsertFeatureOperation(manifest: unknown, op: FeatureOperationDraft): { ok: true; manifest: unknown } | { ok: false; errors: string[] };
```
