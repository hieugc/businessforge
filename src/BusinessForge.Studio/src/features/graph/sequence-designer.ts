export interface SequenceParticipant {
  id: string;
  label: string;
  role: 'Actor' | 'UI' | 'API' | 'Database';
}

export interface SequenceMessage {
  id: string;
  fromId: string;
  toId: string;
  type: 'Request' | 'Return';
  label: string;
  operation: string;
  method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  path: string;
  response: string;
}

export interface SequenceFeatureOption {
  id: string;
  label: string;
  operation: string;
  method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  path: string;
}

export interface SequenceDiagramState {
  featureId: string;
  participants: SequenceParticipant[];
  messages: SequenceMessage[];
}

export function extractSequenceFeatures(model: Record<string, unknown> | null): SequenceFeatureOption[] {
  const rawFeatures = Array.isArray(model?.features) ? model.features : [];
  const options: SequenceFeatureOption[] = [];
  for (const item of rawFeatures) {
    if (!item || typeof item !== 'object') continue;
    const f = item as Record<string, unknown>;
    const id = String(f.id ?? f.name ?? '');
    if (!id) continue;
    const ops = Array.isArray(f.operations) ? f.operations : [];
    const firstOp = ops[0] && typeof ops[0] === 'object' ? (ops[0] as Record<string, unknown>) : null;
    const api = firstOp?.api && typeof firstOp.api === 'object' ? (firstOp.api as Record<string, unknown>) : null;
    const rawMethod = String(api?.method ?? 'POST').toUpperCase();
    const method = (rawMethod === 'GET' || rawMethod === 'PUT' || rawMethod === 'DELETE' ? rawMethod : 'POST') as SequenceFeatureOption['method'];
    options.push({
      id,
      label: String(f.label ?? f.name ?? id),
      operation: String(firstOp?.id ?? firstOp?.operationId ?? id),
      method,
      path: String(api?.path ?? `/api/${id.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`),
    });
  }
  if (options.length === 0) {
    options.push({
      id: 'AssignLead',
      label: 'AssignLead',
      operation: 'AssignLead',
      method: 'POST',
      path: '/api/leads/{id}/assign',
    });
  }
  return options;
}

export function buildSequenceForFeature(feature: SequenceFeatureOption): SequenceDiagramState {
  const participants: SequenceParticipant[] = [
    { id: 'actor', label: 'Operator', role: 'Actor' },
    { id: 'ui', label: 'React UI', role: 'UI' },
    { id: 'api', label: '.NET API', role: 'API' },
    { id: 'db', label: 'PostgreSQL', role: 'Database' },
  ];
  const messages: SequenceMessage[] = [
    {
      id: 'msg-1',
      fromId: 'actor',
      toId: 'ui',
      type: 'Request',
      label: feature.label,
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: '200 OK',
    },
    {
      id: 'msg-2',
      fromId: 'ui',
      toId: 'api',
      type: 'Request',
      label: `${feature.method} ${feature.path}`,
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: '200 OK',
    },
    {
      id: 'msg-3',
      fromId: 'api',
      toId: 'db',
      type: 'Request',
      label: `Persist ${feature.operation}`,
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: 'Committed',
    },
    {
      id: 'msg-4',
      fromId: 'db',
      toId: 'api',
      type: 'Return',
      label: 'Committed',
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: '200 OK',
    },
    {
      id: 'msg-5',
      fromId: 'api',
      toId: 'ui',
      type: 'Return',
      label: '200 OK',
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: '200 OK',
    },
    {
      id: 'msg-6',
      fromId: 'ui',
      toId: 'actor',
      type: 'Return',
      label: 'Show success',
      operation: feature.operation,
      method: feature.method,
      path: feature.path,
      response: '200 OK',
    },
  ];
  return { featureId: feature.id, participants, messages };
}

export function sequenceToMermaid(state: SequenceDiagramState): string {
  const lines = ['sequenceDiagram'];
  for (const p of state.participants) {
    lines.push(`  participant ${p.id} as ${p.label}`);
  }
  for (const m of state.messages) {
    const arrow = m.type === 'Return' ? '-->>' : '->>';
    lines.push(`  ${m.fromId}${arrow}${m.toId}: ${m.label}`);
  }
  return lines.join('\n');
}
