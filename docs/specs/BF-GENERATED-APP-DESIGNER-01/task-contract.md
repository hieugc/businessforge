# Task Contract — BF-GENERATED-APP-DESIGNER-01

Status: DRAFT
- **Existing**: `ModelGen/templates/frontend/{ResourceScreens.tsx,QueryShell.tsx,CreateForm.tsx,EditForm.tsx,PermissionActions.tsx,extensionRegistry.ts,resource-routing.ts}`.
- **Invariant**: UI actions/buttons/routes are emitted **only** when the corresponding API operation, feature, and permission grant exist in Business IR (`FE-01..05`).
- **Worked Example**: `crm.json` `CRM.LEADS.LIST` → `QueryShell` table + search; `CRM.LEADS.CREATE` → `CreateForm`; `CRM.LEADS.ASSIGN` → capability-gated `PermissionActions` button; custom slot `crm.leads.summary` preserved across regeneration.
