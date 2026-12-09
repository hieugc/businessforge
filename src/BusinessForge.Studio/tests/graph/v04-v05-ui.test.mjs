import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import test from 'node:test';
import {computeReverseImpact, loadPinnedSourceSpan} from '../../src/features/graph/impact-analysis.ts';
import {reconcileSelection, renderSequence} from '../../src/features/graph/graph-views.ts';
import {projectManifestToGraph} from '../../src/features/graph/manifest-to-graph.ts';

const crmModel = JSON.parse(readFileSync(new URL('../../../../business/projects/crm.json', import.meta.url), 'utf8'));
const hrmModel = JSON.parse(readFileSync(new URL('../../../../business/projects/hrm.json', import.meta.url), 'utf8'));
const inventoryModel = JSON.parse(readFileSync(new URL('../../../../business/projects/inventory.json', import.meta.url), 'utf8'));

// Canonical CRM uses workspace membership, not an HRM request. Synthetic
// declared steps keep graph integration/call projection covered independently.
function crmGraphFixture() {
  const model = structuredClone(crmModel);
  const assign = model.features.find((feature) => feature.id === 'CRM.LEADS.ASSIGN');
  assert.ok(assign, 'fixture must have an AssignLead feature');
  assign.steps.push('external-api:HRM', 'call-feature:EnsureLeadAssignable');
  return model;
}

const rev = {
  projectId: 'crm',
  repositoryId: 'repo-1',
  commitSha: '1'.repeat(40),
  manifestSha256: 'a'.repeat(64),
};

test('V-05 reverse impact returns both feature paths sharing a validator and terminates cleanly on cyclic graphs', () => {
  const graph = {
    schemaVersion: '1.0',
    revision: rev,
    partial: false,
    missingInputs: [],
    nodes: [
      {id: 'crm::feature:CRM.LEADS.ASSIGN', kind: 'Feature', label: 'AssignLead', stableId: 'CRM.LEADS.ASSIGN'},
      {id: 'crm::feature:CRM.LEADS.QUALIFY', kind: 'Feature', label: 'Qualify', stableId: 'CRM.LEADS.QUALIFY'},
      {id: 'crm::symbol:LeadValidator', kind: 'Method', label: 'LeadValidator'},
      {id: 'crm::rule:R_AMOUNT', kind: 'Rule', label: 'PositiveAmount'},
    ],
    edges: [
      {id: 'e1', fromId: 'crm::feature:CRM.LEADS.ASSIGN', toId: 'crm::symbol:LeadValidator', kind: 'calls', evidence: 'static', evidenceRef: 'LeadService.cs'},
      {id: 'e2', fromId: 'crm::feature:CRM.LEADS.QUALIFY', toId: 'crm::symbol:LeadValidator', kind: 'calls', evidence: 'static', evidenceRef: 'LeadService.cs'},
      {id: 'e3', fromId: 'crm::symbol:LeadValidator', toId: 'crm::rule:R_AMOUNT', kind: 'validates', evidence: 'declared', evidenceRef: 'crm.json'},
      // Introduce a cycle back into LeadValidator to verify termination
      {id: 'e4', fromId: 'crm::rule:R_AMOUNT', toId: 'crm::symbol:LeadValidator', kind: 'cycle', evidence: 'static', evidenceRef: 'LeadValidator.cs'},
    ],
  };

  const result = computeReverseImpact(graph, 'crm::rule:R_AMOUNT');
  assert.deepEqual(
    result.paths.map((p) => p.featureId).sort(),
    ['CRM.LEADS.ASSIGN', 'CRM.LEADS.QUALIFY'],
  );
  assert.equal(result.truncated, false);
});

test('V-05 openPinnedSourceSpan rejects path traversal and reports missing pinned SHA as unavailable', async () => {
  const traversal = await loadPinnedSourceSpan(
    {repositoryId: 'repo-1', commitSha: '1'.repeat(40), path: '../secrets.txt', startLine: 1, startColumn: 1, endLine: 1, endColumn: 10},
    async () => 'should not read',
    new AbortController().signal,
  );
  assert.equal(traversal.status, 'unavailable');

  for (const unsafePath of ['/etc/passwd', '%2e%2e/secret.cs', 'C:\\secret.cs']) {
    const blocked = await loadPinnedSourceSpan(
      {repositoryId: 'repo-1', commitSha: '1'.repeat(40), path: unsafePath, startLine: 1, startColumn: 1, endLine: 1, endColumn: 10},
      async () => 'should not read',
      new AbortController().signal,
    );
    assert.equal(blocked.status, 'unavailable', `Expected ${unsafePath} to be rejected`);
  }

  const missingSha = await loadPinnedSourceSpan(
    {repositoryId: 'repo-1', commitSha: '2'.repeat(40), path: 'src/Lead.cs', startLine: 4, startColumn: 1, endLine: 8, endColumn: 20},
    async () => null,
    new AbortController().signal,
  );
  assert.equal(missingSha.status, 'unavailable');
  assert.match(missingSha.reason ?? '', /Reindex required/i);
});

test('V-04/V-05 projectManifestToGraph projects ERD and explicitly declared call/integration edges', () => {
  const graph = projectManifestToGraph(crmGraphFixture(), rev);
  assert.equal(graph.partial, true);
  assert.ok(graph.nodes.some((n) => n.stableId === 'CRM.LEADS.ASSIGN' && n.kind === 'Feature'));
  assert.ok(graph.edges.some((e) => e.cardinality === 'one-to-many' && e.fromId.endsWith('Lead') && e.toId.endsWith('Contact')));
  assert.ok(graph.edges.some((e) => e.kind === 'external-api' && e.toId.endsWith('external-api:HRM')));
  assert.ok(graph.edges.some((e) => e.kind === 'calls' && e.toId.endsWith('EnsureLeadAssignable')));
  assert.ok(graph.edges.some((e) => e.kind === 'validates' && e.fromId.endsWith('CRM.LEADS.ASSIGN') && e.toId.endsWith('LEAD_AMOUNT_MIN')));
  assert.equal(
    graph.edges.some((e) => e.fromId.endsWith('CRM.LEADS.ASSIGN') && e.toId.endsWith('CONTACT_EMAIL_DOMAIN')),
    false,
  );
  assert.ok(graph.nodes.some((n) => n.kind === 'Workflow' && n.stableId === 'CRM.LEADS.LIFECYCLE'));
  assert.ok(graph.edges.some((e) => e.kind === 'triggers' && e.fromId.endsWith('CRM.LEADS.QUALIFY') && e.toId.endsWith('CRM.LEADS.LIFECYCLE')));
  const impact = computeReverseImpact(graph, `${rev.projectId}::entity:Lead`);
  assert.ok(impact.paths.some((p) => p.featureId === 'CRM.LEADS.ASSIGN'));
});

test('V-04/V-05 projectManifestToGraph projects hrm.json and inventory.json entities and ERD relationships', () => {
  const hrmGraph = projectManifestToGraph(hrmModel, {...rev, projectId: 'hrm'});
  assert.ok(hrmGraph.nodes.some((n) => n.kind === 'Entity' && n.label === 'Employee'));
  assert.ok(hrmGraph.nodes.some((n) => n.kind === 'Entity' && n.label === 'LeaveRequest'));
  assert.ok(
    hrmGraph.edges.some(
      (e) =>
        e.cardinality === 'one-to-many' &&
        e.fromId === 'hrm::entity:Employee' &&
        e.toId === 'hrm::entity:LeaveRequest' &&
        e.fkFieldIds?.includes('LeaveRequest.EmployeeId'),
    ),
  );

  const invGraph = projectManifestToGraph(inventoryModel, {...rev, projectId: 'inventory'});
  assert.ok(invGraph.nodes.some((n) => n.kind === 'Entity' && n.label === 'Product'));
  assert.ok(invGraph.nodes.some((n) => n.kind === 'Entity' && n.label === 'StockItem'));
  assert.ok(
    invGraph.edges.some(
      (e) =>
        e.cardinality === 'one-to-many' &&
        e.fromId === 'inventory::entity:Product' &&
        e.toId === 'inventory::entity:StockItem' &&
        e.fkFieldIds?.includes('StockItem.ProductId'),
    ),
  );
});

test('V-04 renderSequence projects CRM.LEADS.ASSIGN interactions and reconcileSelection retains selection across tabs', () => {
  const graph = projectManifestToGraph(crmGraphFixture(), rev);
  const seq = renderSequence('CRM.LEADS.ASSIGN', graph);
  assert.equal(seq.errorCode, undefined);
  assert.match(seq.mermaidText ?? '', /validates \(declared\)/);
  assert.match(seq.mermaidText ?? '', /LEAD_AMOUNT_MIN/);
  assert.match(seq.mermaidText ?? '', /external-api:HRM/);
  assert.match(seq.mermaidText ?? '', /background:Notify/);
  assert.match(seq.mermaidText ?? '', /persists \(declared\)/);
  assert.match(seq.mermaidText ?? '', /participant P\d+ as Lead\b/);

  const selectedId = 'crm::feature:CRM.LEADS.ASSIGN';
  const afterErd = reconcileSelection({view: 'business', revision: rev, selectedId, zoom: 1, filters: []}, graph);
  assert.equal(afterErd, selectedId);
  const afterSequence = reconcileSelection({view: 'erd', revision: rev, selectedId: afterErd, zoom: 1, filters: []}, graph);
  assert.equal(afterSequence, selectedId);
  const afterBusiness = reconcileSelection({view: 'sequence', revision: rev, selectedId: afterSequence, zoom: 1, filters: []}, graph);
  assert.equal(afterBusiness, selectedId);

  const twoHopGraph = {
    ...graph,
    edges: [
      ...graph.edges,
      {
        id: 'crm::edge:EnsureLeadAssignable->LEAD_AMOUNT_MIN',
        fromId: 'crm::method:EnsureLeadAssignable',
        toId: 'crm::rule:LEAD_AMOUNT_MIN',
        kind: 'validates',
        evidence: 'static',
        evidenceRef: 'EnsureLeadAssignable.cs:12',
      },
    ],
  };
  const twoHopSeq = renderSequence('CRM.LEADS.ASSIGN', twoHopGraph);
  assert.match(twoHopSeq.mermaidText ?? '', /EnsureLeadAssignable/);
  assert.deepEqual(twoHopSeq.evidenceKinds, ['declared', 'static']);
  const staticLines = (twoHopSeq.mermaidText ?? '').split('\n').filter((line) => line.includes('validates (static)'));
  assert.equal(staticLines.length, 1);
});

test('canonical CRM does not project an undeclared AssignLead HRM call', () => {
  const graph = projectManifestToGraph(crmModel, rev);
  const sequence = renderSequence('CRM.LEADS.ASSIGN', graph);
  assert.equal(sequence.errorCode, undefined);
  assert.doesNotMatch(sequence.mermaidText ?? '', /external-api:HRM/);
});
