# Reuse Decision — BF-THEME-01

Decision: EXTEND

## Search evidence

Use [source review](../studio-reference-review.md): semantic tokens from shadcn/Primer, CSS variables already in Studio, existing .NET GenerationArtifacts for output.

## Decision rationale

Extend existing CSS system, compiler and verify scripts. Reject a new CSS framework, package or parallel Studio style source.

## If creating a reusable tool/template

No new external generator. An internal .NET renderer serves both consumers; keep its format and manifest version deterministic.
