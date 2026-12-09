import {commitProjectRevision,enqueueGeneration,getProjectManifest} from '../../shared/api/session-api';
import type {GenerationJob,ProjectManifest,ProjectRevision} from '../../shared/api/session-api';

export interface ProjectRevisionGateway {
  load(token:string,projectId:string,signal:AbortSignal):Promise<ProjectManifest>;
  commit(token:string,projectId:string,baseRevisionId:string|null,canonicalSnapshot:string,digest:string,
    signal:AbortSignal):Promise<ProjectRevision>;
  enqueue(token:string,projectId:string,schemaVersion:string,digest:string,idempotencyKey:string,
    signal:AbortSignal):Promise<GenerationJob>;
}

export const projectRevisionGateway:ProjectRevisionGateway={
  load:getProjectManifest,
  commit:commitProjectRevision,
  enqueue:enqueueGeneration,
};
