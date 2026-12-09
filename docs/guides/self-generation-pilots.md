# BusinessForge self-generation pilots

These internal manifests exercise the same compiler as apps generated for
users. None replaces the live Control API catalog or updates Studio's public
CRM/HRM/Inventory sample definitions.

| Pilot | Canonical manifest | Behavior to verify |
| --- | --- | --- |
| Architecture Profile Catalog | [forge_profile_catalog.json](../../business/internal/forge_profile_catalog.json) | Workspace Viewer GET, generated entity/context/client/list; no writes. |
| Read-only Template Catalog | [forge_template_catalog.json](../../business/internal/forge_template_catalog.json) | Workspace Viewer GET and workspace/role isolation. |
| Validated Template Catalog | [forge_template_validation.json](../../business/internal/forge_template_validation.json) | Explicit Create grant; form and API validation; invalid request writes nothing; successful Create persists. |

Use the [application factory CLI](cli.md#application-factory-cli)
with the selected manifest and a new output directory. Modify the manifest,
not generated models, endpoints, clients or React views. Test against
disposable PostgreSQL. Browser fixtures can prove UI behavior, not deployed
OIDC or live PostgreSQL behavior by themselves. Do not apply an initial app
migration to the Control API metadata store.

Earlier pilot setups and test evidence:
[Profile](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/self-generation-profile-catalog.md),
[Read-only template](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/self-generation-template-catalog.md),
[Validated Create](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/self-generation-template-validation.md).
