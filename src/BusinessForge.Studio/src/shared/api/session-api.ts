import {ApiError, parseApiError} from './api-error.ts';
import type {AuthStage} from './api-error.ts';
export {ApiError} from './api-error.ts';

import type {CaseDraft,CaseRun,SavedCase} from '../contracts/acceptance-cases';
import type {ApprovalReceipt,ApprovalRequest,StoredPermissionReview} from '../contracts/studio-authoring';

export type Project = { id: string; name: string; description: string; entityCount: number; file: string };
export type Session = { token: string; userId: string; workspaceId: string; role: string };
export type ProjectDraft = { slug: string; name: string; description?: string };
type Fetcher = typeof fetch;

async function request<T>(path: string, options: RequestInit, token: string | undefined, fetcher: Fetcher, stage?: AuthStage): Promise<T> {
  const headers = new Headers(options.headers);
  headers.set('accept', 'application/json, application/problem+json');
  if (options.body) headers.set('content-type', 'application/json');
  if (token) headers.set('authorization', 'Bearer ' + token);
  let response: Response;
  try {
    response = await fetcher(path, { ...options, headers, cache: 'no-store' });
  } catch (error) {
    if (!stage || options.signal?.aborted || (error instanceof Error && error.name === 'AbortError')) throw error;
    throw new ApiError(0, 'NETWORK_ERROR', 'NETWORK_ERROR', stage);
  }
  if (!response.ok) throw await parseApiError(response, stage);
  if (!stage) return response.json() as Promise<T>;
  try {
    return await response.json() as T;
  } catch {
    throw new ApiError(response.status, 'INVALID_API_RESPONSE', 'INVALID_API_RESPONSE', stage);
  }
}

function invalidAuthResponse(stage: AuthStage): never {
  throw new ApiError(200, 'INVALID_API_RESPONSE', 'INVALID_API_RESPONSE', stage);
}

export async function login(username: string, password: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Session> {
  const result = await request<{token: string}>('/api/auth/login', {
    method: 'POST', signal, redirect: 'error', body: JSON.stringify({username, password})
  }, undefined, fetcher, 'login');
  if (typeof result?.token !== 'string' || !result.token.trim()) invalidAuthResponse('login');
  const user = await request<Omit<Session, 'token'>>('/api/auth/me', {signal, redirect:'error'}, result.token, fetcher, 'session');
  if (!user || ![user.userId, user.workspaceId, user.role].every(value => typeof value === 'string' && value.trim())) {
    invalidAuthResponse('session');
  }
  return { ...user, token: result.token };
}

export function listProjects(token: string, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project[]> {
  return request('/api/projects', {signal}, token, fetcher);
}

export function createProject(token: string, draft: ProjectDraft, signal?: AbortSignal, fetcher: Fetcher = fetch): Promise<Project> {
  return request('/api/projects', {method:'POST', signal, body: JSON.stringify(draft)}, token, fetcher);
}

function projectSlug(value:string) {
  if(!/^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/.test(value)) throw new Error('Invalid project identifier');
  return value;
}
export async function getProjectManifest(token:string,projectId:string,signal?:AbortSignal,fetcher:Fetcher=fetch):Promise<ProjectManifest> {
  return request('/api/projects/'+projectSlug(projectId)+'/manifest',{signal,redirect:'error'},token,fetcher);
}
export async function commitProjectRevision(
  token:string,projectId:string,baseRevisionId:string|null,canonicalSnapshot:string,digest:string,
  signal?:AbortSignal,fetcher:Fetcher=fetch
):Promise<ProjectRevision> {
  return request('/api/projects/'+projectSlug(projectId)+'/revisions',{
    method:'POST',signal,redirect:'error',
    body:JSON.stringify({baseRevisionId,canonicalSnapshot,digest})
  },token,fetcher);
}
export function loadStoredPermissionReview(token:string,projectId:string,revisionId:string,
  signal:AbortSignal,fetcher:Fetcher=fetch):Promise<StoredPermissionReview> {
  return request('/api/projects/'+projectSlug(projectId)+'/revisions/'+guid(revisionId)+'/permission-review',
    {signal,redirect:'error'},token,fetcher);
}

export function approveProjectRevision(token:string,input:ApprovalRequest,
  signal:AbortSignal,fetcher:Fetcher=fetch):Promise<ApprovalReceipt> {
  const {projectId,revisionId,expectedHeadRevisionId,digest}=input;
  if(!/^[a-f0-9]{64}$/i.test(digest))throw new Error('Invalid revision digest');
  return request('/api/projects/'+projectSlug(projectId)+'/revision-approvals',{
    method:'POST',signal,redirect:'error',
    body:JSON.stringify({revisionId:guid(revisionId),expectedHeadRevisionId:guid(expectedHeadRevisionId),digest})
  },token,fetcher);
}

export async function enqueueGeneration(
  token:string,projectId:string,manifestVersion:string,manifestSha256:string,idempotencyKey:string,
  signal?:AbortSignal,fetcher:Fetcher=fetch
):Promise<GenerationJob> {
  if(!idempotencyKey || idempotencyKey.length>200) throw new Error('Invalid idempotency key');
  return request('/api/projects/'+projectSlug(projectId)+'/generation-jobs',{
    method:'POST',signal,redirect:'error',
    headers:{'Idempotency-Key':idempotencyKey},
    body:JSON.stringify({manifestVersion,manifestSha256})
  },token,fetcher);
}

export type ArtifactRef = {id:string;kind:string;relativePath:string;sha256:string;sizeBytes:number};
export type ProjectManifest = {projectId:string;schemaVersion:string;revisionId:string|null;digest:string;canonicalSnapshot:string};
export type ProjectRevision = {id:string;workspaceId:string;projectId:string;parentRevisionId:string|null;digest:string;canonicalSnapshot:string;createdAt:string};
export type GenerationJob = {id:string;status:string;projectId:string;revisionId?:string;manifestVersion:string;manifestSha256:string;attemptCount?:number;architectureProfileId?:string;architectureProfileVersion?:string;architectureProfileSha256?:string;toolchainSha256?:string;artifactRefs:ArtifactRef[]};
function guid(value:string) {
  if(!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)) throw new Error('Invalid identifier');
  return value;
}
function artifactPath(jobId:string,artifactId:string) {
  return '/api/generation-jobs/'+guid(jobId)+'/artifacts/'+guid(artifactId)+'/content';
}
export async function getGenerationJob(token:string,jobId:string,signal?:AbortSignal,fetcher:Fetcher=fetch):Promise<GenerationJob> {
  return request('/api/generation-jobs/'+guid(jobId),{signal,redirect:'error'},token,fetcher);
}
export async function getArtifactJson(token:string,jobId:string,artifactId:string,signal?:AbortSignal,fetcher:Fetcher=fetch):Promise<unknown> {
  return request(artifactPath(jobId,artifactId),{signal,redirect:'error'},token,fetcher);
}
export async function artifactDownload(token:string,jobId:string,artifactId:string,signal?:AbortSignal,fetcher:Fetcher=fetch):Promise<Blob> {
  const response=await fetcher(artifactPath(jobId,artifactId),{signal,redirect:'error',cache:'no-store',headers:{authorization:'Bearer '+token}});
  if(!response.ok) throw await parseApiError(response);
  return response.blob();
}

function casePath(projectId:string,revisionId:string,caseId:string){
  if(!/^[a-z0-9][a-z0-9_-]{0,63}$/.test(caseId))throw new Error('Mã case không hợp lệ.');
  return '/api/projects/'+projectSlug(projectId)+'/revisions/'+guid(revisionId)+'/acceptance-cases/'+caseId;
}
export function loadCase(token:string,projectId:string,revisionId:string,caseId:string,signal:AbortSignal):Promise<SavedCase>{
  return request(casePath(projectId,revisionId,caseId),{signal,redirect:'error'},token,fetch);
}
export function saveCase(token:string,projectId:string,revisionId:string,manifestSha256:string,draft:CaseDraft,signal:AbortSignal):Promise<SavedCase>{
  return request(casePath(projectId,revisionId,draft.caseId),{
    method:'PUT',signal,redirect:'error',body:JSON.stringify({manifestSha256,draft}),
  },token,fetch);
}
export function runCase(token:string,projectId:string,revisionId:string,caseId:string,fixtures:Record<string,unknown>,signal:AbortSignal):Promise<CaseRun>{
  return request(casePath(projectId,revisionId,caseId)+'/run',{
    method:'POST',signal,redirect:'error',body:JSON.stringify({fixtures}),
  },token,fetch);
}
