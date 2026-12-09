import React, { useState } from 'react';
import { useApp, useHostStyles } from '@modelcontextprotocol/ext-apps/react';
import { parseDescriptor, type Descriptor } from './descriptor-guard';

export function FactoryApp() {
  const [descriptor, setDescriptor] = useState<Descriptor | null>(null);
  const [diffSummary, setDiffSummary] = useState<string>('');
  const [status, setStatus] = useState<string>('Ready');

  const { app } = useApp({
    appInfo: { name: 'BusinessForge Factory', version: '1.0.0' },
    capabilities: {},
    onAppCreated: (created) => {
      created.ontoolinput = () => setStatus('Running factory tool…');
      created.ontoolresult = (result) => {
        const data = parseDescriptor(result.structuredContent);
        if (data) {
          setDescriptor(data);
          setStatus(`Loaded ${data.project.project_id}`);
        } else {
          setDescriptor(null);
          setStatus('Rejected unknown structured tool result.');
        }
      };
    },
  });

  useHostStyles(app);
  const caps = app?.getHostCapabilities();

  async function runGenerate() {
    if (!app || !descriptor || !caps?.serverTools) return;
    setStatus('Generating…');
    const result = await app.callServerTool({
      name: 'run_generation',
      arguments: {
        project_id: descriptor.project.project_id,
        manifest_sha256: descriptor.manifest_sha256,
        idempotency_key: crypto.randomUUID(),
      },
    });
    const job = result.structuredContent as { job_id?: string } | undefined;
    if (job?.job_id) {
      const diff = await app.callServerTool({ name: 'review_diff', arguments: { job_id: job.job_id } });
      setDiffSummary(JSON.stringify(diff.structuredContent, null, 2));
      setStatus(`Completed ${job.job_id}`);
    }
  }

  async function attachContext() {
    if (!app || !descriptor || !caps?.updateModelContext) return;
    await app.updateModelContext({
      content: [{ type: 'text', text: JSON.stringify(descriptor) }],
    });
  }

  return (
    <main style={{ padding: 16 }}>
      <h2>BusinessForge Factory</h2>
      <p>{status}</p>
      {descriptor && (
        <section>
          <p>
            <strong>{descriptor.project.project_id}</strong> ({descriptor.entity_count} entities)
          </p>
          <button onClick={() => void runGenerate()} disabled={!caps?.serverTools}>
            Run generation
          </button>{' '}
          {caps?.updateModelContext && <button onClick={() => void attachContext()}>Attach context</button>}
        </section>
      )}
      {diffSummary && <pre>{diffSummary}</pre>}
    </main>
  );
}
