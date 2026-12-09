import test from 'node:test';
import assert from 'node:assert/strict';
import {
  escapeMermaidLabel,
  reconcileSelection,
  renderSequence,
  toFlowGraph,
} from '../../src/features/graph/graph-views.ts';

const rev1 = {projectId: 'crm', repositoryId: 'r1', commitSha: 'a'.repeat(40), manifestSha256: '1'.repeat(64)};
const rev2 = {projectId: 'crm', repositoryId: 'r1', commitSha: 'b'.repeat(40), manifestSha256: '2'.repeat(64)};

const sampleGraph = {
  schemaVersion: '1.0',
  revision: rev1,
  partial: false,
  missingInputs: [],
  nodes: [
    {id: 'entity:Lead', kind: 'Entity', label: 'Lead', stableId: 'Lead'},
    {id: 'entity:Contact', kind: 'Entity', label: 'Contact', stableId: 'Contact'},
    {id: 'feature:AssignLead', kind: 'Feature', label: 'AssignLead <script>alert(1)</script>;', stableId: 'CRM.LEADS.ASSIGN'},
  ],
  edges: [
    {
      id: 'rel:Contacts',
      fromId: 'entity:Lead',
      toId: 'entity:Contact',
      kind: 'relationship',
      evidence: 'declared',
      evidenceRef: 'Contacts',
      cardinality: 'one-to-many',
      fkFieldIds: ['Contact.LeadId'],
    },
    {
      id: 'call:AssignLead->Lead',
      fromId: 'feature:AssignLead',
      toId: 'entity:Lead',
      kind: 'updates',
      evidence: 'static',
      evidenceRef: 'AssignLeadHandler.cs:14',
    },
  ],
};

test('V-04: ERD projects metadata cardinality, preserves node selection across tabs, and aborts stale revision layout', async () => {
  const erd = await toFlowGraph(
    sampleGraph,
    {view: 'erd', revision: rev1, selectedId: 'feature:AssignLead', zoom: 1, filters: []},
    new AbortController().signal,
  );
  assert.deepEqual(erd.nodes.map(n => n.id), ['entity:Contact', 'entity:Lead']);
  assert.equal(erd.edges.length, 1);
  assert.equal(erd.edges[0].cardinality, 'one-to-many');
  assert.deepEqual(erd.edges[0].fkFieldIds, ['Contact.LeadId']);

  // Selection on same revision is retained even if ERD tab does not render that node.
  assert.equal(
    reconcileSelection({view: 'erd', revision: rev1, selectedId: 'feature:AssignLead', zoom: 1, filters: []}, sampleGraph),
    'feature:AssignLead',
  );
  // Changing revision drops selection if the node disappeared in the new revision.
  assert.equal(
    reconcileSelection(
      {view: 'business', revision: rev1, selectedId: 'entity:Removed', zoom: 1, filters: []},
      {...sampleGraph, revision: rev2},
    ),
    undefined,
  );

  // Mismatched revision or aborted signal fails closed rather than overwriting newer view.
  await assert.rejects(
    () => toFlowGraph(sampleGraph, {view: 'business', revision: rev2, zoom: 1, filters: []}, new AbortController().signal),
    /RevisionMismatch/,
  );
  const aborted = new AbortController();
  aborted.abort();
  await assert.rejects(
    () => toFlowGraph(sampleGraph, {view: 'business', revision: rev1, zoom: 1, filters: []}, aborted.signal),
    /Aborted/,
  );
});

test('V-04: Mermaid sequence escapes special characters as plain text and preserves evidence kinds', () => {
  const seq = renderSequence('CRM.LEADS.ASSIGN', sampleGraph);
  assert.equal(seq.errorCode, undefined);
  assert.deepEqual(seq.evidenceKinds, ['static']);
  assert.match(seq.mermaidText, /participant P0 as AssignLead &lt;script&gt;alert\(1\)&lt;\/script&gt;/);
  assert.equal(seq.mermaidText.includes('<script>'), false);
  assert.equal(escapeMermaidLabel('a<b>;"c"\nd'), "a&lt;b&gt; 'c' d");
  assert.equal(escapeMermaidLabel('hello\rworld%%{init}%%'), 'hello world {init}');
  assert.equal(escapeMermaidLabel('line1\r\nline2').includes('\r'), false);
  assert.equal(escapeMermaidLabel('%%{init: {"theme": "dark"}}%%').includes('%%'), false);
});
