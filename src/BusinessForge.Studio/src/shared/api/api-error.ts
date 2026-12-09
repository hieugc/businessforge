export type AuthStage = 'login' | 'session';

export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  readonly stage?: AuthStage;
  readonly traceId?: string;

  constructor(
    status: number,
    message: string,
    code?: string,
    stage?: AuthStage,
    traceId?: string,
  ) {
    super(message);
    this.status = status;
    this.code = code;
    this.stage = stage;
    this.traceId = traceId;
    this.name = 'ApiError';
  }
}

function fallbackCode(status: number, stage?: AuthStage): string {
  switch (status) {
    case 400: case 415: case 422: return 'VALIDATION_FAILED';
    case 401: return stage === 'login' ? 'INVALID_CREDENTIALS' : 'UNAUTHENTICATED';
    case 403: return 'FORBIDDEN';
    case 404: return stage ? 'ROUTE_NOT_FOUND' : 'RESOURCE_NOT_FOUND';
    case 405: return 'METHOD_NOT_ALLOWED';
    case 429: return 'RATE_LIMITED';
    case 502: case 503: case 504: return 'SERVICE_UNAVAILABLE';
    default: return status >= 500 ? 'SERVER_ERROR' : 'REQUEST_REJECTED';
  }
}

export async function parseApiError(response: Response, stage?: AuthStage): Promise<ApiError> {
  const mediaType = response.headers.get('content-type')?.split(';')[0]?.trim().toLowerCase();
  const body: unknown = await response.json().catch(() => null);
  const fields = body && typeof body === 'object' ? body as Record<string, unknown> : {};
  let code = fallbackCode(response.status, stage);
  if (mediaType === 'application/problem+json' && fields.code === 'INTERNAL_ERROR' && response.status === 500) {
    code = 'INTERNAL_ERROR';
  }
  const traceId = mediaType === 'application/problem+json' && typeof fields.traceId === 'string' &&
    /^[A-Za-z0-9._:-]{1,100}$/.test(fields.traceId) ? fields.traceId : undefined;
  // Keep legacy project feedback compatible; auth never renders server-supplied text.
  const message = stage ? code : typeof fields.error === 'string' ? fields.error : 'HTTP ' + response.status;
  return new ApiError(response.status, message, code, stage, traceId);
}
