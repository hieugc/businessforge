# Technical review and acceptance gates

## Acceptance check

1. Run the focused checks for the task, then `bash scripts/verify.sh`. Record the revision, commands, results, and coverage gaps. [Quality gates](quality-gates.md) · [Task acceptance rules](../../tasks/ACCEPTANCE.md)
2. For platform changes that affect the local demo, run `bash scripts/run-demo.sh`, check `/health`, and exercise the affected Studio and API path with the configured workspace credentials. [Repository quickstart](../../README.md#commands-in-order)
3. For generation changes, regenerate from pinned inputs, compare outputs, check custom-source preservation, and collect separate build, conformance, and test results. [Generation and template policy](../architecture/generation/dependency-and-generation-policy.md)
4. For publication, review the candidate and verify the outgoing commit before any fast-forward push. [GitHub publication](github-publication.md)

## Explicit limitations

- Starter verification covers the supported generated source and reported gates. Generated business acceptance execution and production readiness remain open.
- Migration preview emits review artifacts. Applying a migration is a separate operation requiring review.
- Use the current architecture overview and task registry to check capability status. [Architecture](../architecture/platform/system-architecture.md) · [Task registry](../../tasks/README.md)

## OSS and package-license acceptance

Pin direct dependencies and review resolved transitive licenses. Review template dependencies separately from the template's own license. Use the approved policy and the dependency audit for the current set of license decisions. [OSS architecture decision](../architecture/generation/oss-first-adr.md) · [Dependency inventory](../guides/dependencies.md)
