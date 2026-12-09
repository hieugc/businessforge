export interface ManifestGraphInput {
  readonly project?: unknown;
  readonly entities?: readonly {readonly id?: unknown; readonly name?: unknown}[];
  readonly relationships?: readonly {
    readonly name?: unknown;
    readonly from?: unknown;
    readonly to?: unknown;
    readonly cardinality?: unknown;
    readonly foreignKey?: unknown;
  }[];
  readonly rules?: readonly unknown[];
  readonly features?: readonly unknown[];
  readonly workflows?: readonly unknown[];
}
import type {BusinessGraph, BusinessGraphEdge, BusinessGraphNode, RevisionRef} from './graph-views';

type RecordLike = Record<string, unknown>;

function isRecord(value: unknown): value is RecordLike {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function str(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

function toKebabCardinality(raw: string): BusinessGraphEdge['cardinality'] | undefined {
  switch (raw) {
    case 'oneToOne':
      return 'one-to-one';
    case 'oneToMany':
      return 'one-to-many';
    case 'manyToOne':
      return 'many-to-one';
    case 'manyToMany':
      return 'many-to-many';
    default:
      return undefined;
  }
}

export function projectManifestToGraph(
  model: ManifestGraphInput,
  revision: RevisionRef,
): BusinessGraph {
  const ns = revision.projectId || str(model.project) || 'project';
  const nodeMap = new Map<string, BusinessGraphNode>();
  const edgeMap = new Map<string, BusinessGraphEdge>();

  const addNode = (node: BusinessGraphNode) => {
    if (!nodeMap.has(node.id)) nodeMap.set(node.id, node);
  };
  const addEdge = (edge: BusinessGraphEdge) => {
    if (!edgeMap.has(edge.id)) edgeMap.set(edge.id, edge);
  };

  for (const entity of model.entities ?? []) {
    const name = str(entity.name);
    if (!name) continue;
    addNode({
      id: `${ns}::entity:${name}`,
      kind: 'Entity',
      label: name,
      stableId: str(entity.id) || name,
    });
  }

  for (const rel of model.relationships ?? []) {
    const from = str(rel.from);
    const to = str(rel.to);
    if (!from || !to) continue;
    const fromId = `${ns}::entity:${from}`;
    const toId = `${ns}::entity:${to}`;
    const card = toKebabCardinality(str(rel.cardinality));
    const fk = str(rel.foreignKey);
    addEdge({
      id: `${ns}::rel:${str(rel.name) || `${from}-${to}`}`,
      fromId,
      toId,
      kind: `rel:${str(rel.cardinality) || 'oneToMany'}`,
      evidence: 'declared',
      evidenceRef: str(rel.name) || `${from}->${to}`,
      ...(card ? {cardinality: card} : {}),
      ...(fk ? {fkFieldIds: [`${to}.${fk}`]} : {}),
    });
  }

  const rules = Array.isArray(model.rules) ? model.rules.filter(isRecord) : [];
  for (const rule of rules) {
    const rId = str(rule.id);
    if (!rId) continue;
    const rNodeId = `${ns}::rule:${rId}`;
    const errorCode = str(rule.errorCode);
    addNode({
      id: rNodeId,
      kind: 'Rule',
      label: errorCode && errorCode !== rId ? `${rId} (${errorCode})` : rId,
      stableId: rId,
    });
    const fId = str(rule.featureId);
    const eId = str(rule.entityId);
    if (fId) {
      addEdge({
        id: `${ns}::edge:${fId}->${rId}`,
        fromId: `${ns}::feature:${fId}`,
        toId: rNodeId,
        kind: 'validates',
        evidence: 'declared',
        evidenceRef: rId,
      });
    } else if (eId) {
      addEdge({
        id: `${ns}::edge:${eId}->${rId}`,
        fromId: `${ns}::entity:${eId}`,
        toId: rNodeId,
        kind: 'validates',
        evidence: 'declared',
        evidenceRef: rId,
      });
    }
  }

  const features = Array.isArray(model.features) ? model.features.filter(isRecord) : [];
  const featureIdByRef = new Map<string, string>();
  for (const feature of features) {
    const fId = str(feature.id) || str(feature.name);
    if (!fId) continue;
    featureIdByRef.set(fId, fId);
    if (str(feature.name)) featureIdByRef.set(str(feature.name), fId);
  }

  for (const feature of features) {
    const fId = str(feature.id) || str(feature.name);
    if (!fId) continue;
    const fNodeId = `${ns}::feature:${fId}`;
    addNode({
      id: fNodeId,
      kind: 'Feature',
      label: str(feature.name) || fId,
      stableId: fId,
    });

    const entityId = str(feature.entityId);
    if (entityId) {
      addEdge({
        id: `${ns}::edge:${fId}->entity:${entityId}`,
        fromId: fNodeId,
        toId: `${ns}::entity:${entityId}`,
        kind: str(feature.kind) === 'query' ? 'queries' : 'persists',
        evidence: 'declared',
        evidenceRef: fId,
      });
    }

    const steps = Array.isArray(feature.steps) ? feature.steps.map(str).filter(Boolean) : [];
    for (const step of steps) {
      if (step === 'validate') {
        for (const rule of rules) {
          const rId = str(rule.id);
          if (!rId) continue;
          const rf = str(rule.featureId);
          const re = str(rule.entityId);
          if ((rf && rf === fId) || (!rf && entityId && re === entityId)) {
            addEdge({
              id: `${ns}::edge:${fId}->${rId}`,
              fromId: fNodeId,
              toId: `${ns}::rule:${rId}`,
              kind: 'validates',
              evidence: 'declared',
              evidenceRef: rId,
            });
          }
        }
      } else if (step.startsWith('call-feature:')) {
        const target = step.slice('call-feature:'.length).trim();
        if (!target) continue;
        const matchedFeatureId = featureIdByRef.get(target);
        const targetNodeId = matchedFeatureId ? `${ns}::feature:${matchedFeatureId}` : `${ns}::method:${target}`;
        if (!matchedFeatureId) {
          addNode({id: targetNodeId, kind: 'Method', label: target, stableId: target});
        }
        addEdge({
          id: `${ns}::edge:${fId}->calls:${target}`,
          fromId: fNodeId,
          toId: targetNodeId,
          kind: 'calls',
          evidence: 'declared',
          evidenceRef: fId,
        });
      } else if (step.startsWith('external-api:') || step.startsWith('background:')) {
        const targetId = `${ns}::integration:${step}`;
        addNode({id: targetId, kind: 'Integration', label: step, stableId: step});
        addEdge({
          id: `${ns}::edge:${fId}->${step}`,
          fromId: fNodeId,
          toId: targetId,
          kind: step.startsWith('background:') ? 'background' : 'external-api',
          evidence: 'declared',
          evidenceRef: fId,
        });
      }
    }
  }

  const workflows = Array.isArray(model.workflows) ? model.workflows.filter(isRecord) : [];
  for (const wf of workflows) {
    const wfId = str(wf.id) || str(wf.name);
    if (!wfId) continue;
    const wfNodeId = `${ns}::workflow:${wfId}`;
    addNode({
      id: wfNodeId,
      kind: 'Workflow',
      label: str(wf.name) || wfId,
      stableId: wfId,
    });
    const transitions = Array.isArray(wf.transitions) ? wf.transitions.filter(isRecord) : [];
    for (const tr of transitions) {
      const rawTrigger = str(tr.triggerId);
      if (!rawTrigger) continue;
      const triggerId = featureIdByRef.get(rawTrigger) ?? rawTrigger;
      const trId = str(tr.id) || triggerId;
      addEdge({
        id: `${ns}::edge:${triggerId}->workflow:${wfId}:${trId}`,
        fromId: `${ns}::feature:${triggerId}`,
        toId: wfNodeId,
        kind: 'triggers',
        evidence: 'declared',
        evidenceRef: trId,
      });
    }
  }

  return {
    schemaVersion: '1.0',
    revision,
    partial: true,
    missingInputs: ['csharp-index', 'typescript-index', 'runtime-traces'],
    nodes: [...nodeMap.values()].sort((a, b) => a.id.localeCompare(b.id)),
    edges: [...edgeMap.values()].sort((a, b) => a.id.localeCompare(b.id)),
  };
}
