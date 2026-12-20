import test from 'node:test';
import assert from 'node:assert/strict';
import { flowDraftToMermaid, parseMermaidToFlowDraft, FLOW_MERMAID_SAMPLES } from '../../src/features/graph/flow-mermaid.ts';
import { createEmptyFlowDraft } from '../../src/features/graph/flow-canvas.ts';

test('FL-MM-01: flowDraftToMermaid and parseMermaidToFlowDraft round-trip nodes and branches', () => {
  const sample = FLOW_MERMAID_SAMPLES[0].code;
  const parsed = parseMermaidToFlowDraft(sample, createEmptyFlowDraft());
  assert.equal(parsed.ok, true);
  if (parsed.ok) {
    assert.equal(parsed.draft.nodes.length, 4);
    assert.equal(parsed.draft.edges.length, 3);
    assert.equal(parsed.draft.edges[1].branch, 'true');
    const serialized = flowDraftToMermaid(parsed.draft);
    assert.ok(serialized.startsWith('flowchart TD'));
    assert.ok(serialized.includes('-->|true|'));
  }
});

test('FL-MM-02: parseMermaidToFlowDraft rejects missing flowchart header', () => {
  const res = parseMermaidToFlowDraft('erDiagram\n  A ||--o{ B : has');
  assert.equal(res.ok, false);
});
