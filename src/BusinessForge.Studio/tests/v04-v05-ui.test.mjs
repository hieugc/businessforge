import assert from 'node:assert/strict';
import test from 'node:test';
import {computeReverseImpact, loadPinnedSourceSpan} from '../src/features/graph/impact-analysis.ts';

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

  const missingSha = await loadPinnedSourceSpan(
    {repositoryId: 'repo-1', commitSha: '2'.repeat(40), path: 'src/Lead.cs', startLine: 4, startColumn: 1, endLine: 8, endColumn: 20},
    async () => null,
    new AbortController().signal,
  );
  assert.equal(missingSha.status, 'unavailable');
  assert.match(missingSha.reason ?? '', /Reindex required/i);
});
