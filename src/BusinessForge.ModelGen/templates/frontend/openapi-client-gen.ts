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
  let lastExpiredToken: string | null = null;

  function notifyUnauthorizedOnce(token: string | null) {
    lastExpiredToken = token;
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
        if (token !== lastExpiredToken) sessionExpiredNotified = false;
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
        notifyUnauthorizedOnce(token);
      } else {
        sessionExpiredNotified = false;
        lastExpiredToken = null;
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
  if (Array.isArray(schema.type)) {
    const mapped = schema.type
      .map((entry) => (entry === 'null' ? 'null' : mapSchemaToTs({...schema, type: entry})))
      .filter((value, idx, arr) => arr.indexOf(value) === idx);
    return mapped.length > 0 ? mapped.join(' | ') : 'unknown';
  }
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

interface OpenApiParamSpec {
  readonly name: string;
  readonly in: string;
  readonly required?: boolean;
  readonly schema?: Record<string, unknown>;
}

const HTTP_METHODS = new Set(['get', 'put', 'post', 'delete', 'options', 'head', 'patch', 'trace']);

function formatPropKey(name: string): string {
  return /^[A-Za-z_$][A-Za-z0-9_$]*$/.test(name) ? name : JSON.stringify(name);
}

function collectOperationParams(
  pathParamsRaw: unknown,
  opParamsRaw: unknown,
): readonly OpenApiParamSpec[] {
  const merged = new Map<string, OpenApiParamSpec>();
  for (const list of [pathParamsRaw, opParamsRaw]) {
    if (!Array.isArray(list)) continue;
    for (const raw of list) {
      if (!raw || typeof raw !== 'object') continue;
      const p = raw as Record<string, unknown>;
      if (typeof p.name !== 'string' || typeof p.in !== 'string') continue;
      merged.set(`${p.in}:${p.name}`, {
        name: p.name,
        in: p.in,
        required: p.required === true,
        schema: p.schema && typeof p.schema === 'object' ? (p.schema as Record<string, unknown>) : undefined,
      });
    }
  }
  return [...merged.values()];
}

function renderParamObjectType(params: readonly OpenApiParamSpec[], forceRequired: boolean): string {
  const fields = params.map((p) => {
    const opt = forceRequired || p.required ? '' : '?';
    return `readonly ${formatPropKey(p.name)}${opt}: ${mapSchemaToTs(p.schema)}`;
  });
  return `{ ${fields.join('; ')} }`;
}

function renderOperationOptionsType(
  pathParams: readonly OpenApiParamSpec[],
  queryParams: readonly OpenApiParamSpec[],
  headerParams: readonly OpenApiParamSpec[],
  bodySchema: Record<string, unknown> | undefined,
  bodyRequired: boolean,
): {readonly typeExpr: string; readonly required: boolean} {
  const omitKeys: string[] = ["'body'"];
  if (headerParams.length > 0) omitKeys.push("'headers'");
  const parts: string[] = [];
  if (pathParams.length > 0) {
    parts.push(`readonly pathParams: ${renderParamObjectType(pathParams, true)}`);
  }
  if (queryParams.length > 0) {
    const req = queryParams.some((p) => p.required);
    parts.push(`readonly query${req ? '' : '?'}: ${renderParamObjectType(queryParams, false)}`);
  }
  if (headerParams.length > 0) {
    const req = headerParams.some((p) => p.required);
    parts.push(
      `readonly headers${req ? '' : '?'}: ${renderParamObjectType(headerParams, false)} & Record<string, string | undefined>`,
    );
  }
  if (bodySchema !== undefined) {
    parts.push(`readonly body${bodyRequired ? '' : '?'}: ${mapSchemaToTs(bodySchema)}`);
  }
  const required =
    pathParams.length > 0 ||
    queryParams.some((p) => p.required) ||
    headerParams.some((p) => p.required) ||
    bodyRequired;
  return {
    typeExpr: `Omit<RequestInit, ${omitKeys.join(' | ')}> & { ${parts.join('; ')} }`,
    required,
  };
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

const REQUEST_HELPER_CODE = [
  "interface OperationRequestOptions extends Omit<RequestInit, 'body' | 'headers'> {",
  '  readonly pathParams?: Readonly<Record<string, unknown>>;',
  '  readonly query?: Readonly<Record<string, unknown>>;',
  '  readonly headers?: HeadersInit | Readonly<Record<string, string | undefined>>;',
  '  readonly body?: unknown;',
  '}',
  '',
  'function buildOperationRequest(',
  '  pathTemplate: string,',
  '  method: string,',
  '  options?: OperationRequestOptions,',
  '): {readonly url: string; readonly init: RequestInit} {',
  '  const {pathParams, query, body, headers: rawHeaders, ...restInit} = options ?? {};',
  '  let url = pathTemplate;',
  '  if (pathParams) {',
  '    for (const [key, value] of Object.entries(pathParams)) {',
  '      if (value !== undefined && value !== null) {',
  '        url = url.replaceAll(`{${key}}`, encodeURIComponent(String(value)));',
  '      }',
  '    }',
  '  }',
  '  if (query) {',
  '    const search = new URLSearchParams();',
  '    for (const [key, value] of Object.entries(query)) {',
  '      if (value === undefined || value === null) continue;',
  '      if (Array.isArray(value)) {',
  '        for (const item of value) {',
  '          if (item !== undefined && item !== null) search.append(key, String(item));',
  '        }',
  '      } else {',
  '        search.append(key, String(value));',
  '      }',
  '    }',
  '    const qs = search.toString();',
  "    if (qs) url += (url.includes('?') ? '&' : '?') + qs;",
  '  }',
  '  const headers = new Headers();',
  '  if (rawHeaders instanceof Headers || Array.isArray(rawHeaders)) {',
  '    new Headers(rawHeaders).forEach((value, key) => headers.set(key, value));',
  "  } else if (rawHeaders && typeof rawHeaders === 'object') {",
  '    for (const [key, value] of Object.entries(rawHeaders)) {',
  '      if (value !== undefined && value !== null) headers.set(key, String(value));',
  '    }',
  '  }',
  '  const init: RequestInit = {...restInit, method, headers};',
  '  if (body !== undefined) {',
  "    if (!headers.has('content-type')) headers.set('content-type', 'application/json');",
  '    init.body = JSON.stringify(body);',
  '  }',
  '  return {url, init};',
  '}',
  '',
];

function renderOperationMethods(paths: Record<string, Record<string, unknown>>): {
  readonly code: string;
  readonly diagnostics: ContractDiagnostic[];
} {
  const seenOpIds = new Set<string>();
  const diagnostics: ContractDiagnostic[] = [];
  const methods: string[] = [
    ...REQUEST_HELPER_CODE,
    'export function createApiClients(transport: ApiTransport) {',
    '  return {',
  ];

  for (const pathKey of Object.keys(paths).sort()) {
    const item = paths[pathKey];
    if (!item || typeof item !== 'object') continue;
    for (const methodKey of Object.keys(item).sort()) {
      if (!HTTP_METHODS.has(methodKey.toLowerCase())) continue;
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

      const params = collectOperationParams(item.parameters, op.parameters);
      const pathParams = params.filter((p) => p.in === 'path');
      const queryParams = params.filter((p) => p.in === 'query');
      const headerParams = params.filter((p) => p.in === 'header');
      const reqBody = op.requestBody as Record<string, unknown> | undefined;
      const content = reqBody?.content as Record<string, Record<string, unknown>> | undefined;
      const jsonMedia =
        content?.['application/json'] ??
        (content ? Object.entries(content).find(([k]) => k.includes('json'))?.[1] : undefined);
      const bodySchema =
        jsonMedia?.schema && typeof jsonMedia.schema === 'object'
          ? (jsonMedia.schema as Record<string, unknown>)
          : undefined;
      const hasTypedInputs =
        pathParams.length > 0 || queryParams.length > 0 || headerParams.length > 0 || bodySchema !== undefined;

      const isIdent = /^[A-Za-z_$][A-Za-z0-9_$]*$/.test(opId);
      const propHeader = isIdent ? `async ${opId}` : `${JSON.stringify(opId)}: async `;
      const arrow = isIdent ? '' : ' =>';

      if (!hasTypedInputs) {
        methods.push(
          `    ${propHeader}(init?: RequestInit, signal?: AbortSignal): Promise<Response>${arrow} {`,
          `      return transport.fetch(${JSON.stringify(pathKey)}, { ...init, method: ${JSON.stringify(methodKey.toUpperCase())} }, signal);`,
          '    },',
        );
        continue;
      }

      const opts = renderOperationOptionsType(
        pathParams,
        queryParams,
        headerParams,
        bodySchema,
        reqBody?.required === true,
      );
      methods.push(
        `    ${propHeader}(init${opts.required ? '' : '?'}: ${opts.typeExpr}, signal?: AbortSignal): Promise<Response>${arrow} {`,
        `      const req = buildOperationRequest(${JSON.stringify(pathKey)}, ${JSON.stringify(methodKey.toUpperCase())}, init);`,
        '      return transport.fetch(req.url, req.init, signal ?? init?.signal ?? undefined);',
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
