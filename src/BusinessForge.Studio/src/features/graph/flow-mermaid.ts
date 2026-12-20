import type { FlowDraftNode, FlowDraftState, FlowNodeKind } from './flow-canvas';

export const FLOW_MERMAID_SAMPLES: readonly { id: string; label: string; code: string }[] = [
  {
    id: 'approval',
    label: 'Approval Branch',
    code: `flowchart TD
  start([Start]) --> check{flag == true}
  check -->|true| approved([End])
  check -->|false| rejected([End])`,
  },
  {
    id: 'retry-loop',
    label: 'Retry Loop',
    code: `flowchart TD
  start([Start]) --> loop[[While retry == true]]
  loop --> done([End])`,
  },
];

export function flowDraftToMermaid(draft: FlowDraftState): string {
  const lines: string[] = ['flowchart TD'];
  for (const node of draft.nodes) {
    const safeLabel = node.label.replace(/"/g, "'");
    if (node.kind === 'Start' || node.kind === 'End') {
      lines.push(`  ${node.id}(["${safeLabel}"])`);
    } else if (node.kind === 'If') {
      lines.push(`  ${node.id}{"${safeLabel}"}`);
    } else {
      lines.push(`  ${node.id}[["${safeLabel}"]]`);
    }
  }
  for (const edge of draft.edges) {
    const branch = edge.branch ? `|${edge.branch}|` : '';
    lines.push(`  ${edge.source} -->${branch} ${edge.target}`);
  }
  return lines.join('\n');
}

function inferKind(token: string, rawLabel: string): FlowNodeKind {
  const lower = rawLabel.toLowerCase();
  if (token.startsWith('([') && (lower.includes('start') || lower === 'bắt đầu')) return 'Start';
  if (token.startsWith('([')) return 'End';
  if (token.startsWith('{')) return 'If';
  if (token.startsWith('[[')) return lower.includes('dowhile') ? 'DoWhile' : 'While';
  if (lower.includes('start')) return 'Start';
  if (lower.includes('end')) return 'End';
  if (lower.includes('while')) return 'While';
  return 'If';
}

function parseNodeDecl(raw: string): { id: string; kind: FlowNodeKind; label: string } | null {
  const m = /^([A-Za-z0-9_-]+)\s*(\(\[.*?\]\)|\{.*?\}|\[\[.*?\]\]|\[.*?\])?$/.exec(raw.trim());
  if (!m) return null;
  const id = m[1];
  const shape = m[2] ?? '';
  const inner = shape
    .replace(/^\(\["?|"\]\)$|^\[?"?|"\]?$|^\{?"?|"\}?$|^\[\[?"?|"\]\]$/g, '')
    .replace(/^["([\]{}]+|["([\]{}]+$/g, '')
    .trim();
  const label = inner || id;
  return { id, kind: inferKind(shape, label), label };
}

export function parseMermaidToFlowDraft(
  code: string,
  base?: FlowDraftState,
): { ok: true; draft: FlowDraftState } | { ok: false; error: string } {
  const lines = code.split(/\r?\n/).map((l) => l.trim()).filter((l) => l && !l.startsWith('%%'));
  if (lines.length === 0 || !lines[0].toLowerCase().startsWith('flowchart')) {
    return { ok: false, error: 'Mermaid Flow phải bắt đầu bằng "flowchart TD" hoặc "flowchart LR".' };
  }
  const nodeMap = new Map<string, FlowDraftNode>();
  const edges: FlowDraftState['edges'] = [];
  let idx = 0;

  const ensureNode = (raw: string) => {
    const parsed = parseNodeDecl(raw);
    if (!parsed) return null;
    if (!nodeMap.has(parsed.id)) {
      const col = idx % 2;
      const row = Math.floor(idx / 2);
      idx += 1;
      nodeMap.set(parsed.id, {
        id: parsed.id,
        kind: parsed.kind,
        label: parsed.label,
        x: 60 + col * 240,
        y: 40 + row * 120,
      });
    }
    return nodeMap.get(parsed.id)!;
  };

  for (let i = 1; i < lines.length; i += 1) {
    const edgeMatch = /^(.+?)\s*-->(?:\|([^|]+)\|)?\s*(.+)$/.exec(lines[i]);
    if (edgeMatch) {
      const src = ensureNode(edgeMatch[1]);
      const dst = ensureNode(edgeMatch[3]);
      if (!src || !dst) return { ok: false, error: `Cú pháp cạnh không hợp lệ ở dòng ${i + 1}.` };
      const rawBranch = edgeMatch[2]?.trim().toLowerCase();
      const branch = rawBranch === 'true' || rawBranch === 'false' ? rawBranch : undefined;
      edges.push({ id: `${src.id}-${dst.id}-${edges.length}`, source: src.id, target: dst.id, branch });
    } else {
      const node = ensureNode(lines[i]);
      if (!node) return { ok: false, error: `Cú pháp node không hợp lệ ở dòng ${i + 1}.` };
    }
  }

  if (nodeMap.size === 0) return { ok: false, error: 'Flow cần ít nhất 1 node.' };
  const nodes = Array.from(nodeMap.values());
  return {
    ok: true,
    draft: {
      nodes,
      edges,
      semanticHistory: base ? [...base.semanticHistory, { nodes: base.nodes, edges: base.edges }] : [],
      layoutHistory: base?.layoutHistory ?? [],
    },
  };
}
