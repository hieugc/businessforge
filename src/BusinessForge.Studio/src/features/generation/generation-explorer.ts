import type {ArtifactPreview, GenerationExplorerGateway, GenerationJobView, OpenArtifactRequest} from '../../shared/contracts/studio-authoring';
import type {ArtifactRef, GenerationJob, Session} from '../../shared/api/session-api';

export const MAX_INLINE_PREVIEW_BYTES = 2 * 1024 * 1024;
const TERMINAL_STATUSES = new Set(['completed', 'succeeded', 'failed', 'cancelled', 'timedout', 'blocked']);
const TEXT_EXTENSIONS = ['.json', '.txt', '.log', '.md', '.cs', '.ts', '.tsx', '.py', '.yml', '.yaml', '.xml', '.trx'];

export class StaleArtifactError extends Error {
  readonly code: string;
  constructor(code: string, message: string) {
    super(message);
    this.code = code;
    this.name = 'StaleArtifactError';
  }
}

export interface BuildTestCheck {
  readonly name: string;
  readonly status: 'Passed' | 'Failed' | 'NotRun' | 'Skipped' | 'Blocked';
  readonly message?: string;
  readonly sourcePath?: string;
  readonly line?: number;
}

export interface BuildTestReportView {
  readonly overallStatus: string;
  readonly checks: readonly BuildTestCheck[];
  readonly counts: {readonly passed: number; readonly failed: number; readonly skipped: number; readonly notRun: number};
}

export function isTerminalJobStatus(status: string): boolean {
  return TERMINAL_STATUSES.has(status.trim().toLowerCase());
}

export function extractJobPhase(job: GenerationJob): string | null {
  const record = job as unknown as Record<string, unknown>;
  if (typeof record.phase === 'string' && record.phase.trim()) return record.phase;
  return job.status || null;
}

export function isTextArtifactPath(relativePath: string): boolean {
  const lower = relativePath.toLowerCase();
  return TEXT_EXTENSIONS.some(ext => lower.endsWith(ext));
}

async function computeSha256Hex(buffer: ArrayBuffer): Promise<string> {
  const digest = await crypto.subtle.digest('SHA-256', buffer);
  return Array.from(new Uint8Array(digest), b => b.toString(16).padStart(2, '0')).join('');
}

function waitAbortable(ms: number, signal: AbortSignal): Promise<void> {
  if (signal.aborted) return Promise.resolve();
  return new Promise(resolve => {
    const timer = setTimeout(() => {
      signal.removeEventListener('abort', onAbort);
      resolve();
    }, ms);
    const onAbort = () => {
      clearTimeout(timer);
      resolve();
    };
    signal.addEventListener('abort', onAbort, {once: true});
  });
}

function normalizeCheckStatus(raw: unknown): BuildTestCheck['status'] {
  if (typeof raw !== 'string') return 'NotRun';
  switch (raw.trim().toLowerCase()) {
    case 'passed': return 'Passed';
    case 'failed': return 'Failed';
    case 'skipped': return 'Skipped';
    case 'blocked': return 'Blocked';
    default: return 'NotRun';
  }
}

export function parseBuildTestReport(data: unknown): BuildTestReportView | null {
  if (typeof data !== 'object' || data === null || Array.isArray(data)) return null;
  const record = data as Record<string, unknown>;
  const rawSteps = Array.isArray(record.steps)
    ? record.steps
    : Array.isArray(record.checks)
      ? record.checks
      : null;
  if (!rawSteps && typeof record.status !== 'string') return null;

  const checks: BuildTestCheck[] = [];
  let passed = 0;
  let failed = 0;
  let skipped = 0;
  let notRun = 0;

  for (const item of rawSteps ?? []) {
    if (typeof item !== 'object' || item === null || Array.isArray(item)) continue;
    const entry = item as Record<string, unknown>;
    const name = typeof entry.name === 'string' && entry.name.trim() ? entry.name : 'step';
    const status = normalizeCheckStatus(entry.status);
    if (status === 'Passed') passed++;
    else if (status === 'Failed') failed++;
    else if (status === 'Skipped') skipped++;
    else if (status === 'NotRun') notRun++;

    // Only include source line links when structured source mapping actually exists.
    const sourcePath = typeof entry.sourcePath === 'string' && entry.sourcePath.trim() ? entry.sourcePath : undefined;
    const line = typeof entry.line === 'number' && Number.isInteger(entry.line) && entry.line > 0 ? entry.line : undefined;
    const message = typeof entry.message === 'string' && entry.message.trim() ? entry.message : undefined;
    checks.push({
      name,
      status,
      ...(message ? {message} : {}),
      ...(sourcePath && line ? {sourcePath, line} : {}),
    });
  }

  const counter = (key: 'passed' | 'failed' | 'skipped', fromChecks: number) => {
    const value = record[key];
    return !rawSteps && typeof value === 'number' && Number.isSafeInteger(value) && value >= 0 ? value : fromChecks;
  };
  return {
    overallStatus: typeof record.status === 'string' ? record.status : 'NotRun',
    checks,
    counts: {passed: counter('passed', passed), failed: counter('failed', failed), skipped: counter('skipped', skipped), notRun},
  };
}

export function createGenerationExplorerGateway(deps: {
  readonly load: GenerationExplorerGateway['load'];
  readonly readJson: GenerationExplorerGateway['readJson'];
  readonly download: GenerationExplorerGateway['download'];
}): GenerationExplorerGateway {
  return {
    load: deps.load,
    readJson: deps.readJson,
    download: deps.download,

    async *watch(
      session: Session,
      jobId: GenerationJob['id'],
      options: {readonly pollMs: number},
      signal: AbortSignal,
    ): AsyncIterable<GenerationJobView> {
      const pollMs = Math.max(25, options.pollMs);
      while (!signal.aborted) {
        const job = await deps.load(session.token, jobId, signal);
        if (signal.aborted) return;
        const terminal = isTerminalJobStatus(job.status);
        yield {
          job,
          phase: extractJobPhase(job),
          terminal,
          artifacts: job.artifactRefs,
        };
        if (terminal || signal.aborted) return;
        await waitAbortable(pollMs, signal);
      }
    },

    async openArtifact(
      session: Session,
      request: OpenArtifactRequest,
      signal: AbortSignal,
    ): Promise<ArtifactPreview> {
      const job = await deps.load(session.token, request.jobId, signal);
      if (signal.aborted) throw new DOMException('Aborted', 'AbortError');

      const artifact: ArtifactRef | undefined = job.artifactRefs.find(a => a.id === request.artifactId);
      if (!artifact) {
        throw new StaleArtifactError('ARTIFACT_NOT_FOUND', 'Không tìm thấy artifact trong job hiện tại.');
      }
      if (artifact.sha256.toLowerCase() !== request.expectedSha256.toLowerCase()) {
        throw new StaleArtifactError('ARTIFACT_STALE', 'Artifact metadata SHA-256 đã thay đổi so với phiên đang xem.');
      }
      if (request.view !== 'download') {
        if (artifact.sizeBytes > MAX_INLINE_PREVIEW_BYTES) {
          throw new StaleArtifactError('PREVIEW_TOO_LARGE', 'Artifact vượt quá ngưỡng xem trực tiếp; hãy tải xuống.');
        }
        if (!isTextArtifactPath(artifact.relativePath)) {
          throw new StaleArtifactError('BINARY_PREVIEW_BLOCKED', 'Artifact nhị phân chỉ hỗ trợ tải xuống.');
        }
      }

      const blob = await deps.download(session.token, request.jobId, request.artifactId, signal);
      if (signal.aborted) throw new DOMException('Aborted', 'AbortError');
      const buffer = await blob.arrayBuffer();
      const actualSha = await computeSha256Hex(buffer);
      if (actualSha !== request.expectedSha256.toLowerCase()) {
        throw new StaleArtifactError('ARTIFACT_SHA_MISMATCH', 'Nội dung artifact không khớp SHA-256 đã kiểm.');
      }

      if (request.view === 'download') {
        return {kind: 'download', content: blob};
      }
      const text = new TextDecoder('utf-8', {fatal: true}).decode(buffer);
      if (request.view === 'json') {
        return {kind: 'json', data: JSON.parse(text) as unknown};
      }
      return {kind: 'text', text};
    },
  };
}
