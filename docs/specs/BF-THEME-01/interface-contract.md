# Interface and Function Contract — BF-THEME-01

## Boundary declaration

Existing Engine owns presentation projection; no public runtime port or DTO.

## Method inventory

`PresentationTokens.Render(JsonElement): string` is pure. `PresentationTokens.Run(string[] args): int` checks or writes fixed projection paths from repository root. Existing `FrontendGeneration.EmitFrontend` uses rendered snapshot.

## Function call graph

~~~mermaid
flowchart LR
 C[Token CLI] --> R[Render]
 G[FrontendGeneration] --> R
 R --> CSS[Stable CSS text]
~~~

## Dependency rules

No API calls, DB state, network fonts or new package. Validate names and constrained CSS values before writing.

## Compile and contract checks

Compile Engine; validate invalid schema, ordering, known token contrast, committed projection consistency and emitted starter import.
