import type {
  ApiTransport,
  ClientGenerationInput,
  ContractDiagnostic,
  ContractResult,
  GeneratedClientArtifact,
  OpenApiClientGenerator,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';

export interface ApiProblem {
  readonly status: number;
  readonly title: string;
  readonly detail?: string;
  readonly traceId?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}

export class ApiProblemError extends Error {
  readonly problem: ApiProblem;

  constructor(problem: ApiProblem) {
    super(problem.detail ?? problem.title);
    this.name = 'ApiProblemError';
    this.problem = problem;
  }
}

export interface ApiTransportConfig {
  readonly baseUrl: string;
  readonly getAccessToken: () => string | null | Promise<string | null>;
  readonly onSessionExpired?: () => void;
  readonly fetchImpl?: typeof fetch;
}

export function isAbortError(error: unknown): boolean {
  return error instanceof Error && (error.name === 'AbortError' || error.name === 'TimeoutError');
}

export function createApiTransport(config: ApiTransportConfig): ApiTransport {
  const fetcher = config.fetchImpl ?? fetch;
  let sessionExpiredNotified = false;

  function notifyUnauthorizedOnce() {
    if (sessionExpiredNotified) return;
    sessionExpiredNotified = true;
    config.onSessionExpired?.();
  }

  return {
    async fetch(input: RequestInfo | URL, init?: RequestInit, signal?: AbortSignal): Promise<Response> {
      const target =
        typeof input === 'string' && input.startsWith('/')
          ? `${config.baseUrl.replace(/\/$/, '')}${input}`
          : input;
      const headers = new Headers(init?.headers);
      const token = await config.getAccessToken();
      if (token) {
        sessionExpiredNotified = false;
        headers.set('authorization', `Bearer ${token}`);
      }
      const response = await fetcher(target, {
        ...init,
        headers,
        signal: signal ?? init?.signal,
        redirect: 'error',
        cache: 'no-store',
      });
      if (response.status === 401) {
        notifyUnauthorizedOnce();
      }
      return response;
    },
  };
}

export async function parseProblemResponse(response: Response): Promise<ApiProblem> {
  const traceId = response.headers.get('x-trace-id') ?? undefined;
  const fallback: ApiProblem = {status: response.status, title: `HTTP ${response.status}`, traceId};
  const body = (await response.json().catch(() => null)) as Record<string, unknown> | null;
  if (!body || typeof body !== 'object') return fallback;
  return {
    status: typeof body.status === 'number' ? body.status : response.status,
    title: typeof body.title === 'string' ? body.title : fallback.title,
    detail: typeof body.detail === 'string' ? body.detail : undefined,
    traceId: typeof body.traceId === 'string' ? body.traceId : traceId,
    errors:
      body.errors && typeof body.errors === 'object' && !Array.isArray(body.errors)
        ? (body.errors as Readonly<Record<string, readonly string[]>>)
        : undefined,
  };
}

async function sha256Hex(text: string): Promise<string> {
  const bytes = new TextEncoder().encode(text);
  const digest = await crypto.subtle.digest('SHA-256', bytes);
  return Array.from(new Uint8Array(digest), (b) => b.toString(16).padStart(2, '0')).join('');
}

function mapSchemaToTs(schema: Record<string, unknown> | undefined): string {
  if (!schema) return 'unknown';
  if (typeof schema.$ref === 'string') return schema.$ref.split('/').pop() ?? 'unknown';
  if (schema.type === 'array') {
    const itemType = mapSchemaToTs(schema.items as Record<string, unknown> | undefined);
    return `readonly ${itemType}[]`;
  }
  if (schema.type === 'integer' || schema.type === 'number') return 'number';
  if (schema.type === 'boolean') return 'boolean';
  if (schema.type === 'string') {
    if (Array.isArray(schema.enum) && schema.enum.every((v) => typeof v === 'string')) {
      return schema.enum.map((v) => JSON.stringify(v)).join(' | ');
    }
    return 'string';
  }
  if (typeof schema.const === 'string') return JSON.stringify(schema.const);
  return 'Record<string, unknown>';
}

function renderDtoInterfaces(schemas: Record<string, unknown>): string {
  const lines: string[] = [];
  for (const schemaName of Object.keys(schemas).sort()) {
    const schema = schemas[schemaName];
    if (!schema || typeof schema !== 'object') continue;
    const record = schema as Record<string, unknown>;
    const requiredSet = new Set(Array.isArray(record.required) ? record.required.map(String) : []);
    const props = (record.properties ?? {}) as Record<string, Record<string, unknown>>;
    lines.push(`export interface ${schemaName} {`);
    for (const propName of Object.keys(props).sort()) {
      const opt = requiredSet.has(propName) ? '' : '?';
      lines.push(`  readonly ${propName}${opt}: ${mapSchemaToTs(props[propName])};`);
    }
    lines.push('}');
    lines.push('');
  }
  return lines.join('\n');
}

function renderOperationMethods(paths: Record<string, Record<string, unknown>>): {
  readonly code: string;
  readonly diagnostics: ContractDiagnostic[];
} {
  const seenOpIds = new Set<string>();
  const diagnostics: ContractDiagnostic[] = [];
  const methods: string[] = ['export function createApiClients(transport: ApiTransport) {', '  return {'];

  for (const pathKey of Object.keys(paths).sort()) {
    const item = paths[pathKey];
    if (!item || typeof item !== 'object') continue;
    for (const methodKey of Object.keys(item).sort()) {
      const op = item[methodKey] as Record<string, unknown> | undefined;
      if (!op || typeof op !== 'object') continue;
      const opId = typeof op.operationId === 'string' ? op.operationId.trim() : '';
      if (!opId) {
        diagnostics.push({
          code: 'MISSING_OPERATION_ID',
          path: `paths.${pathKey}.${methodKey}`,
          message: `Missing operationId for ${methodKey.toUpperCase()} ${pathKey}.`,
        });
        continue;
      }
      if (seenOpIds.has(opId.toLowerCase())) {
        diagnostics.push({
          code: 'DUPLICATE_OPERATION_ID',
          path: `paths.${pathKey}.${methodKey}.operationId`,
          message: `Duplicate operationId '${opId}'.`,
        });
        continue;
      }
      seenOpIds.add(opId.toLowerCase());
      methods.push(
        `    async ${opId}(init: RequestInit | undefined, signal?: AbortSignal): Promise<Response> {`,
        `      return transport.fetch(${JSON.stringify(pathKey)}, { ...init, method: ${JSON.stringify(methodKey.toUpperCase())} }, signal);`,
        '    },',
      );
    }
  }
  methods.push('  };', '}', '');
  return {code: methods.join('\n'), diagnostics};
}

export function createOpenApiClientGenerator(
  writeOutput?: (relativePath: string, content: string) => Promise<void>,
): OpenApiClientGenerator {
  return {
    async generate(input: ClientGenerationInput, signal: AbortSignal): Promise<ContractResult<GeneratedClientArtifact>> {
      if (signal.aborted) throw new DOMException('Aborted', 'AbortError');
      if (!input.nswagVersion.trim() || !input.configPath.trim()) {
        return {
          ok: false,
          diagnostics: [{code: 'INVALID_CLIENT_CONFIG', path: 'configPath', message: 'Pinned NSwag version and configPath are required.'}],
        };
      }
      let doc: Record<string, unknown>;
      try {
        doc = JSON.parse(input.openApiJson) as Record<string, unknown>;
      } catch {
        return {
          ok: false,
          diagnostics: [{code: 'INVALID_OPENAPI_JSON', path: 'openApiJson', message: 'OpenAPI specification is not valid JSON.'}],
        };
      }
      const computedSourceSha = await sha256Hex(input.openApiJson);
      if (input.sourceSha256 && input.sourceSha256 !== computedSourceSha) {
        return {
          ok: false,
          diagnostics: [{
            code: 'OPENAPI_CHECKSUM_MISMATCH',
            path: 'sourceSha256',
            message: `OpenAPI SHA-256 mismatch: expected ${input.sourceSha256}, got ${computedSourceSha}.`,
          }],
        };
      }
      const components = (doc.components ?? {}) as Record<string, unknown>;
      const schemas = (components.schemas ?? {}) as Record<string, unknown>;
      const paths = (doc.paths ?? {}) as Record<string, Record<string, unknown>>;
      const ops = renderOperationMethods(paths);
      if (ops.diagnostics.length > 0) return {ok: false, diagnostics: ops.diagnostics};

      const relativePath = `${input.outputDirectory.replace(/\/$/, '')}/api-client.generated.ts`;
      const content = [
        `// Generated from OpenAPI SHA-256 ${computedSourceSha} using NSwag ${input.nswagVersion}`,
        `export interface ApiTransport { fetch(input: RequestInfo | URL, init?: RequestInit, signal?: AbortSignal): Promise<Response>; }`,
        '',
        renderDtoInterfaces(schemas),
        ops.code,
      ].join('\n');

      if (writeOutput) await writeOutput(relativePath, content);
      const artifactSha = await sha256Hex(content);
      return {
        ok: true,
        value: {
          sourceSha256: computedSourceSha,
          files: [{relativePath, sha256: artifactSha}],
        },
      };
    },
  };
}
