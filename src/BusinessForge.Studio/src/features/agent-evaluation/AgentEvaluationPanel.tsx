import { useCallback, useEffect, useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { DataTable } from '../../shared/ui/DataTable';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import {
  agentEvaluationApi,
  type BenchmarkScenarioItem,
  type EvaluationModelItem,
  type EvaluationRunItem,
  type ModelComparisonRow,
  type SkillEffectivenessRow,
} from '../../shared/api/agent-platform-api';

type EvalTab = 'comparison' | 'models' | 'benchmarks' | 'runs' | 'tokens' | 'skills' | 'regressions';

const scoreFields = [
  'requirementUnderstanding', 'specificationCompleteness', 'architectureCorrectness', 'interfaceCompliance',
  'businessLogicCorrectness', 'codeQuality', 'testQuality', 'security', 'runtimeCorrectness', 'uiUxCompliance',
  'toolUsageEfficiency', 'tokenConsumption', 'taskCompletionTime', 'retryCountScore', 'regressionRateScore',
];
const measuredCounters = ['promptTokens', 'completionTokens', 'durationMs', 'retryCount', 'regressionCount'];

function parseMeasuredEvidence(source: string) {
  const measured: Record<string, unknown> | null = JSON.parse(source);
  const scores = measured?.scores as Record<string, unknown> | undefined;
  const validScores = scores && !Array.isArray(scores) && scoreFields.every(field => {
    const value = scores[field];
    return typeof value === 'number' && Number.isFinite(value) && value >= 0 && value <= 100;
  });
  const validCounters = measured && measuredCounters.every(field => {
    const value = measured[field];
    return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
  });
  if (!validScores || !validCounters || typeof measured?.explicitCriticalFailure !== 'boolean') {
    throw new Error('Complete measured evidence requires all 15 scores (0–100), token counts, duration, retries, regressions, and a critical failure flag.');
  }
  return measured;
}

export interface AgentEvaluationPanelProps {
  token: string;
  role: string;
  onSignOut?: () => void;
}

export function AgentEvaluationPanel({ token, role, onSignOut }: AgentEvaluationPanelProps) {
  const [tab, setTab] = useState<EvalTab>('comparison');
  const [models, setModels] = useState<EvaluationModelItem[]>([]);
  const [scenarios, setScenarios] = useState<BenchmarkScenarioItem[]>([]);
  const [runs, setRuns] = useState<EvaluationRunItem[]>([]);
  const [comparison, setComparison] = useState<ModelComparisonRow[]>([]);
  const [skills, setSkills] = useState<SkillEffectivenessRow[]>([]);
  const [newModelId, setNewModelId] = useState('');
  const [newProvider, setNewProvider] = useState('google');
  const [newTier, setNewTier] = useState('Standard');
  const [scenCode, setScenCode] = useState('');
  const [scenTitle, setScenTitle] = useState('');
  const [runModelId, setRunModelId] = useState('');
  const [runScenarioId, setRunScenarioId] = useState('');
  const [skillMode, setSkillMode] = useState<'None' | 'SingleRelevant' | 'MultipleRelevant'>('SingleRelevant');
  const [tokenSource, setTokenSource] = useState<'ProviderReported' | 'Estimated'>('ProviderReported');
  const [worktreeId, setWorktreeId] = useState('');
  const [measuredEvidence, setMeasuredEvidence] = useState('');
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);

  const canEdit = ['admin', 'editor'].includes(role.toLowerCase());

  const refresh = useCallback(async () => {
    try {
      const [m, s, r, c, sk] = await Promise.all([
        agentEvaluationApi.listModels(token),
        agentEvaluationApi.listScenarios(token),
        agentEvaluationApi.listRuns(token),
        agentEvaluationApi.getComparison(token),
        agentEvaluationApi.getSkillEffectiveness(token),
      ]);
      setModels(m);
      setScenarios(s);
      setRuns(r);
      setComparison(c);
      setSkills(sk);
      if (!runModelId && m[0]) setRunModelId(m[0].modelId);
      if (!runScenarioId && s[0]) setRunScenarioId(s[0].id);
    } catch (err) {
      if (onSignOut && err instanceof Error && err.message.includes('401')) onSignOut();
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to load evaluation data.' });
    }
  }, [onSignOut, token, runModelId, runScenarioId]);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  async function handleRegisterModel(e: React.FormEvent) {
    e.preventDefault();
    if (!newModelId.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      await agentEvaluationApi.registerModel(token, {
        modelId: newModelId.trim(),
        provider: newProvider.trim(),
        displayName: newModelId.trim(),
        tier: newTier,
        inputCostPer1K: 0.001,
        outputCostPer1K: 0.003,
        maxContextTokens: 128000,
      });
      setNewModelId('');
      await refresh();
      setMsg({ kind: 'success', text: 'Registered model in Evaluation Registry.' });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to register model.' });
    } finally {
      setBusy(false);
    }
  }

  async function handleCreateScenario(e: React.FormEvent) {
    e.preventDefault();
    if (!scenCode.trim() || !scenTitle.trim()) return;
    setBusy(true);
    setMsg(null);
    try {
      await agentEvaluationApi.createScenario(token, {
        code: scenCode.trim(),
        title: scenTitle.trim(),
        description: 'Isolated benchmark scenario',
        inputRequirement: scenTitle.trim(),
        approvedSpecRef: 'docs/specs/BF-APPLICATION-FACTORY-01/README.md',
        expectedChecks: ['build', 'unit-tests', 'architecture'],
      });
      setScenCode('');
      setScenTitle('');
      await refresh();
      setMsg({ kind: 'success', text: 'Created benchmark scenario.' });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to create scenario.' });
    } finally {
      setBusy(false);
    }
  }

  async function handleExecuteRun(e: React.FormEvent) {
    e.preventDefault();
    const mId = runModelId || models[0]?.modelId;
    const sId = runScenarioId || scenarios[0]?.id;
    if (!mId || !sId) return;
    setBusy(true);
    setMsg(null);
    try {
      const measured = parseMeasuredEvidence(measuredEvidence);
      const created = await agentEvaluationApi.executeRun(token, {
        scenarioId: sId,
        modelId: mId,
        skillMode,
        loadedSkills: skillMode === 'None' ? [] : measured.loadedSkills,
        worktreeId: worktreeId.trim(),
        scores: measured.scores,
        explicitCriticalFailure: measured.explicitCriticalFailure,
        promptTokens: measured.promptTokens,
        completionTokens: measured.completionTokens,
        tokenSource,
        durationMs: measured.durationMs,
        retryCount: measured.retryCount,
        regressionCount: measured.regressionCount,
        evidenceJson: measured.evidenceJson,
      });
      await refresh();
      setMsg({ kind: 'success', text: `Recorded evaluation run (${created.weightedScore}% weighted score).` });
    } catch (err) {
      setMsg({ kind: 'error', text: err instanceof Error ? err.message : 'Failed to record evaluation run.' });
    } finally {
      setBusy(false);
    }
  }

  const regressions = runs.filter(r => r.criticalFailure || r.regressionCount > 0 || !r.accepted);

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      <PageHeader
        eyebrow="BENCHMARK & SCORING"
        title="Agent & Model Evaluation"
        description="15-dimension weighted scoring, isolated worktree benchmarking, skill effectiveness, and token/cost accounting."
      />
      {msg && <StatusMessage kind={msg.kind} message={msg.text} />}
      <div className="bf-kpi-strip" aria-label="Evaluation summary">
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Models</span>
          <strong className="bf-kpi-card__value">{models.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Scenarios</span>
          <strong className="bf-kpi-card__value">{scenarios.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Runs</span>
          <strong className="bf-kpi-card__value">{runs.length}</strong>
        </div>
        <div className="bf-kpi-card">
          <span className="bf-kpi-card__label">Regressions</span>
          <strong className="bf-kpi-card__value">{regressions.length}</strong>
        </div>
      </div>

      <Tabs
        idBase="agent-eval-tabs"
        label="Evaluation Sections"
        activeId={tab}
        items={[
          { id: 'comparison', label: `Comparison (${comparison.length})` },
          { id: 'models', label: `Model Registry (${models.length})` },
          { id: 'benchmarks', label: `Benchmarks (${scenarios.length})` },
          { id: 'runs', label: `Runs & Scorecards (${runs.length})` },
          { id: 'tokens', label: 'Token & Cost' },
          { id: 'skills', label: `Skill Effectiveness (${skills.length})` },
          { id: 'regressions', label: `Regressions (${regressions.length})` },
        ]}
        onChange={setTab}
      />

      {tab === 'comparison' && (
        <Panel heading="Model Comparison Matrix" variant="surface">
          <DataTable
            caption="Model Comparison Matrix"
            hideCaption
            emptyMessage="No persisted evaluation runs yet."
            rows={comparison}
            rowKey={row=>row.modelId}
            columns={[
              {key:'model',header:'Model',render:row=><strong>{row.modelId}</strong>},
              {key:'runs',header:'Runs',render:row=>row.totalRuns},
              {
                key: 'pass-rate',
                header: 'Pass Rate',
                render: row => (
                  <div style={{ display: 'grid', gap: 4, minWidth: 90 }}>
                    <span>{row.passRate}%</span>
                    <div className="bf-meter-track">
                      <div className="bf-meter-fill" style={{ inlineSize: `${Math.max(0, Math.min(100, row.passRate))}%` }} />
                    </div>
                  </div>
                ),
              },
              {key:'score',header:'Avg Score',render:row=>row.avgWeightedScore},
              {key:'tokens',header:'Tokens/Accepted',render:row=>row.tokensPerAcceptedTask.toLocaleString()},
              {key:'cost',header:'Cost/Accepted',render:row=>'$'+row.costPerAcceptedTaskUsd},
              {key:'failures',header:'Critical Fails',render:row=>row.criticalFailures},
            ]}
          />
        </Panel>
      )}

      {tab === 'models' && (
        <Panel heading="Model Registry" variant="surface">
          <form onSubmit={handleRegisterModel} className="flex gap-2 flex-wrap mb-3 items-end">
            <FormField id="eval-model-id" label="Model ID" value={newModelId} onValueChange={setNewModelId} placeholder="Model ID (e.g. gemini-flash)" required />
            <FormField id="eval-provider" label="Provider" value={newProvider} onValueChange={setNewProvider} placeholder="Provider" required />
            <select aria-label="Model tier" value={newTier} onChange={e => setNewTier(e.target.value)}>
              <option value="Lite">Lite</option>
              <option value="Standard">Standard</option>
              <option value="Pro">Pro</option>
            </select>
            <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Register Model" />
          </form>
          <ul>{models.map(m => <li key={m.id}><strong>{m.modelId}</strong> ({m.provider}, {m.tier})</li>)}</ul>
        </Panel>
      )}

      {tab === 'benchmarks' && (
        <Panel heading="Benchmark Library" variant="surface">
          <form onSubmit={handleCreateScenario} className="flex gap-2 flex-wrap mb-3 items-end">
            <FormField id="eval-scen-code" label="Scenario code" value={scenCode} onValueChange={setScenCode} placeholder="Scenario Code (e.g. BM-01)" required />
            <FormField id="eval-scen-title" label="Benchmark title" value={scenTitle} onValueChange={setScenTitle} placeholder="Title" required />
            <Button type="submit" variant="primary" disabled={!canEdit || busy} label="Add Benchmark" />
          </form>
          <ul>{scenarios.map(s => <li key={s.id}><strong>{s.code}</strong>: {s.title}</li>)}</ul>
        </Panel>
      )}

      {tab === 'runs' && (
        <Panel heading="Evaluation Runs and Scorecards" variant="surface">
          <form onSubmit={handleExecuteRun} style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '12px' }}>
            <select aria-label="Evaluation model" value={runModelId || models[0]?.modelId || ''} onChange={e => setRunModelId(e.target.value)}>
              {models.map(m => <option key={m.id} value={m.modelId}>{m.modelId}</option>)}
            </select>
            <select aria-label="Benchmark scenario" value={runScenarioId || scenarios[0]?.id || ''} onChange={e => setRunScenarioId(e.target.value)}>
              {scenarios.map(s => <option key={s.id} value={s.id}>{s.code} - {s.title}</option>)}
            </select>
            <select aria-label="Skill mode" value={skillMode} onChange={e => setSkillMode(e.target.value as 'None' | 'SingleRelevant' | 'MultipleRelevant')}>
              <option value="None">No Skill</option>
              <option value="SingleRelevant">Single Relevant Skill</option>
              <option value="MultipleRelevant">Multiple Relevant Skills</option>
            </select>
            <select aria-label="Token source" value={tokenSource} onChange={e => setTokenSource(e.target.value as 'ProviderReported' | 'Estimated')}>
              <option value="ProviderReported">ProviderReported</option>
              <option value="Estimated">Estimated</option>
            </select>
            <FormField id="eval-worktree-id" label="Worktree ID" value={worktreeId} onValueChange={setWorktreeId} placeholder="Worktree ID" required />
            <div className="bf-evaluation-evidence">
              <label>
                Measured evidence (JSON)
                <textarea rows={5} value={measuredEvidence} disabled={!canEdit || busy} required
                  onChange={event => setMeasuredEvidence(event.target.value)} spellCheck={false} />
              </label>
              <details>
                <summary>Required evidence fields</summary>
                <p><code>scores</code> contains these dimensions, each from 0 to 100.</p>
                <p><code>{scoreFields.join(', ')}</code></p>
                <p>Include <code>{measuredCounters.join(', ')}</code> as non-negative integers and <code>explicitCriticalFailure</code> as a boolean.</p>
              </details>
            </div>
            <Button type="submit" variant="primary" disabled={!canEdit || busy || models.length === 0 || scenarios.length === 0} label="Record Evaluation Run" />
          </form>
          <div style={{ display: 'grid', gap: '8px' }}>
            {runs.map(r => (
              <div key={r.id} style={{ padding: '8px', border: '1px solid var(--bf-color-border)', borderRadius: '6px' }}>
                <strong>{r.modelId}</strong> · {r.skillMode} · Score: <strong>{r.weightedScore}</strong> ·{' '}
                <Badge tone={r.accepted ? 'success' : 'danger'}>{r.accepted ? 'Accepted' : 'Rejected'}</Badge>{' '}
                · {r.promptTokens + r.completionTokens} tokens ({r.tokenSource}) · worktree <code>{r.worktreeId}</code>
              </div>
            ))}
          </div>
        </Panel>
      )}

      {tab === 'tokens' && (
        <Panel heading="Token & Cost Analytics (ProviderReported vs Estimated)" variant="surface">
          <ul>
            {runs.map(r => (
              <li key={r.id}>
                <strong>{r.modelId}</strong> [{r.tokenSource}]: {r.promptTokens} in + {r.completionTokens} out = ${r.estimatedCostUsd} ({r.durationMs} ms)
              </li>
            ))}
          </ul>
        </Panel>
      )}

      {tab === 'skills' && (
        <Panel heading="Skill Effectiveness Comparison" variant="surface">
          <ul>
            {skills.map(s => (
              <li key={s.skillMode}>
                <strong>{s.skillMode}</strong>: {s.runCount} runs · {s.passRate}% pass · avg score {s.avgWeightedScore} · avg {s.avgTokens} tokens
              </li>
            ))}
          </ul>
        </Panel>
      )}

      {tab === 'regressions' && (
        <Panel heading="Regressions & Critical Failures" variant="surface">
          {regressions.length === 0 ? <p className="bf-muted">Zero regressions or critical failures recorded.</p> : (
            <ul>
              {regressions.map(r => (
                <li key={r.id}>
                  <strong>{r.modelId}</strong>: weighted={r.weightedScore}, criticalFailure={String(r.criticalFailure)}, regressions={r.regressionCount}
                </li>
              ))}
            </ul>
          )}
        </Panel>
      )}
    </div>
  );
}
