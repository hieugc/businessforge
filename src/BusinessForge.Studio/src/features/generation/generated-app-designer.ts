export interface GeneratedScreenPlanInput {
  resourceId: string;
  operations: Array<'List' | 'Read' | 'Create' | 'Update' | 'Delete' | 'Action'>;
  grants: string[];
  customSlots?: string[];
}

export interface GeneratedScreenPlan {
  resourceId: string;
  routes: string[];
  actions: string[];
  preservedSlots: string[];
}

export function planGeneratedAppScreens(input: GeneratedScreenPlanInput): GeneratedScreenPlan {
  const grantSet = new Set(input.grants);
  const routes: string[] = [];
  const actions: string[] = [];

  if (input.operations.includes('List') && grantSet.has(`${input.resourceId}.LIST`)) {
    routes.push(`/${input.resourceId}`);
    actions.push('QueryShell');
  }
  if (input.operations.includes('Read') && grantSet.has(`${input.resourceId}.READ`)) {
    routes.push(`/${input.resourceId}/:id`);
  }
  if (input.operations.includes('Create') && grantSet.has(`${input.resourceId}.CREATE`)) {
    routes.push(`/${input.resourceId}/new`);
    actions.push('CreateForm');
  }
  if (input.operations.includes('Update') && grantSet.has(`${input.resourceId}.UPDATE`)) {
    routes.push(`/${input.resourceId}/:id/edit`);
    actions.push('EditForm');
  }
  if (input.operations.includes('Action') && grantSet.has(`${input.resourceId}.ASSIGN`)) {
    actions.push('PermissionActions:ASSIGN');
  }

  return {
    resourceId: input.resourceId,
    routes,
    actions,
    preservedSlots: [...(input.customSlots ?? [])],
  };
}
