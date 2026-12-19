import test from 'node:test';
import assert from 'node:assert/strict';
import { parseMermaidSequence } from '../../src/features/graph/sequence-svg.ts';

test('parseMermaidSequence extracts participants and ordered solid/dashed messages', () => {
  const mermaid = [
    'sequenceDiagram',
    'participant Studio',
    'participant ControlApi',
    'Studio->>ControlApi: POST /revisions',
    'ControlApi-->>Studio: 201 Created',
  ].join('\n');

  const parsed = parseMermaidSequence(mermaid);
  assert.deepEqual(parsed.participants, ['Studio', 'ControlApi']);
  assert.equal(parsed.messages.length, 2);
  assert.deepEqual(parsed.messages[0], { from: 'Studio', to: 'ControlApi', label: 'POST /revisions', dashed: false });
  assert.deepEqual(parsed.messages[1], { from: 'ControlApi', to: 'Studio', label: '201 Created', dashed: true });
});
