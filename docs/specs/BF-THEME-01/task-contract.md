# Task Contract — BF-THEME-01

## 1. Metadata

- Title: One versioned light UI theme for Studio and generated starters
- Kind: fullstack
- Scope: proposed after reference review. User directed architecture/design review before file moves; this draft is not implementation approval.
- Source: [business baseline](../../architecture/business-baseline.md) and [reference review](../studio-reference-review.md).

Status: DRAFT

## 2. Business outcome

Studio and the independent starter use consistent semantic colors and typography without a dependency from the delivered package to Studio.

## 3. Actors and permissions

Workspace users consume the theme. Maintainers edit one reviewed versioned token source. No user theme switch or new permission.

## 4. Use cases and business rules

UC1: edit canonical light tokens → checked deterministic Studio/template CSS snapshots. UC2: generate starter → emitted bounded CSS snapshot loads independently. UC3: drift/invalid token → quality check fails without publishing.

## 5. Invariants and data effects

Theme is presentation metadata, never request data. Existing color values and business IDs stay unchanged. No API/database effects.

## 6. Error and edge cases

Malformed, duplicate, unsupported or missing token fails before generated files are accepted; snapshot drift fails check; no arbitrary CSS or external URLs.

## 7. Scope and non-goals

Light baseline only, no Tailwind/Nx/etc. migration, dynamic tenant theme, new package, graph editor, runtime rollout beyond existing generated shell or deployment.

## 8. Independent acceptance criteria

AC-T01: reordering tokens renders identical bytes. AC-T02: mismatched projections fail read-only check. AC-T03: emitted starter consumes its own generated CSS, contains no Studio import. AC-T04: existing Studio control border uses strong semantic token; checked pairs meet 4.5:1 text or 3:1 relevant control/focus criteria.

## 9. Approved assumptions and open questions

Confirm token ownership and in-flight path conflicts before work. Dark mode, font assets, job-pinned theme profiles and new packages are separate decisions.

## 10. Traceability

Business light consistency → canonical JSON → PresentationTokens exporter → Studio and generated shell → projection/unit and starter smoke tests.
