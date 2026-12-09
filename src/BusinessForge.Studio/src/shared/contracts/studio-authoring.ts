import type {
  artifactDownload, commitProjectRevision, createProject, getArtifactJson, getGenerationJob, listProjects,
  ArtifactRef, GenerationJob, Project, ProjectManifest, Session,
} from '../api/session-api';
import type {ContractDiagnostic, ContractResult, GrantAction, StructuredValue} from './generated-frontend';

// Tasks: ST-01
export interface ProjectCatalogState {
  readonly projects: readonly Project[];
  readonly loading: boolean;
  readonly error: ContractDiagnostic | null;
  reload(signal?: AbortSignal): Promise<void>;
}
export interface RepositoryBinding {
  readonly remoteUrl: string;
  readonly branch: string;
  readonly projectRoot: string;
}
export interface Versioned<T> { readonly value: T; readonly version: string }
export interface ProjectCatalogGateway {
  list: typeof listProjects;
  create: typeof createProject;
  loadRepositoryBinding(session: Session, projectId: string, signal: AbortSignal): Promise<Versioned<RepositoryBinding> | null>;
  saveRepositoryBinding(session: Session, projectId: string, binding: RepositoryBinding,
    expectedVersion: string, signal: AbortSignal): Promise<Versioned<RepositoryBinding>>;
}

// Tasks: ST-03
export interface RuleSelection {
  readonly featureId: string;
  readonly fieldId: string;
  readonly operator: string;
  readonly operand: StructuredValue;
}
export interface RuleDraft<TManifestRule> {
  readonly id: string;
  readonly rule: TManifestRule;
}
export type RuleEdit<TManifestRule> =
  | {readonly kind: 'upsert'; readonly draft: RuleDraft<TManifestRule>}
  | {readonly kind: 'remove'; readonly id: string};
export interface FeatureRuleEditor<TManifest extends object, TManifestRule, TManifestFeature> {
  buildRuleDraft(model: TManifest, selection: RuleSelection): ContractResult<RuleDraft<TManifestRule>>;
  applyRuleEdit(model: TManifest, edit: RuleEdit<TManifestRule>): ContractResult<TManifest>;
  applyFeatureEdit(model: TManifest, edit: {readonly featureId: string; readonly value: TManifestFeature}): ContractResult<TManifest>;
  saveRevision: typeof commitProjectRevision;
}

// Tasks: ST-04
export interface OperationPreview {
  readonly method: string;
  readonly path: string;
  readonly operationId: string;
  readonly parameters: readonly {
    readonly inputId: string; readonly wireName: string; readonly in: 'path' | 'query' | 'body'; readonly typeRef: string;
  }[];
  readonly responses: readonly {readonly status: number; readonly typeRef?: string; readonly errorCode?: string}[];
  readonly validationRuleIds: readonly string[];
}
export type RevisionValidationInput = Pick<ProjectManifest, 'projectId' | 'canonicalSnapshot' | 'digest'> & {
  readonly baseRevisionId: ProjectManifest['revisionId'];
};
export interface RevisionValidationResult {
  readonly status: 'accepted' | 'rejected' | 'unavailable';
  readonly diagnostics: readonly ContractDiagnostic[];
}
export interface ApiValidationDesigner<TManifest extends object> {
  buildOperationPreview(model: TManifest, featureId: string): ContractResult<OperationPreview>;
  validateDraft(session: Session, input: RevisionValidationInput, signal: AbortSignal): Promise<RevisionValidationResult>;
  saveRevision: typeof commitProjectRevision;
}

// Tasks: ST-05
type Scope = {readonly scopeKind: 'global' | 'workspace'} | {readonly scopeKind: 'owner'; readonly scopeFieldId: string};
export type PermissionGrantRef = Scope & {readonly roleId: string; readonly featureId: string; readonly action: GrantAction};
export interface PermissionChange {
  readonly kind: 'added' | 'removed' | 'broadened' | 'narrowed' | 'changed';
  readonly before?: PermissionGrantRef;
  readonly after?: PermissionGrantRef;
  readonly inherited: boolean;
}
export interface ApprovalRequest {
  readonly projectId: string;
  readonly revisionId: string;
  readonly digest: string;
  readonly expectedHeadRevisionId: string;
}
export interface ApprovalReceipt {
  readonly revisionId: string;
  readonly digest: string;
  readonly approvedAt: string;
  readonly approvedBy: string;
}
export type EffectiveScope = {readonly scopeKind: 'global'|'workspace'|'owner';readonly scopeFieldId: string|null};
export interface EffectivePermissionChange {
  readonly roleId:string;
  readonly featureId:string;
  readonly action:GrantAction;
  readonly kind:'Added'|'Removed'|'ScopeChanged';
  readonly before:EffectiveScope|null;
  readonly after:EffectiveScope|null;
}
export interface StoredPermissionReview {
  readonly projectId:string;
  readonly revisionId:string;
  readonly parentRevisionId:string|null;
  readonly headRevisionId:string|null;
  readonly digest:string;
  readonly changes:readonly EffectivePermissionChange[];
}
export interface RevisionReview<TManifest extends object> {
  comparePermissions(before: TManifest, after: TManifest): ContractResult<readonly PermissionChange[]>;
  approveRevision(session: Session, request: ApprovalRequest, signal: AbortSignal): Promise<ApprovalReceipt>;
}

// Tasks: ST-06
export interface GenerationJobView {
  readonly job: GenerationJob;
  readonly phase: string | null;
  readonly terminal: boolean;
  readonly artifacts: readonly ArtifactRef[];
}
export type ArtifactPreview =
  | {readonly kind: 'json'; readonly data: unknown}
  | {readonly kind: 'text'; readonly text: string}
  | {readonly kind: 'download'; readonly content: Blob};
export interface OpenArtifactRequest {
  readonly jobId: GenerationJob['id'];
  readonly artifactId: ArtifactRef['id'];
  readonly expectedSha256: ArtifactRef['sha256'];
  readonly view: ArtifactPreview['kind'];
}
export interface GenerationExplorerGateway {
  load: typeof getGenerationJob;
  readJson: typeof getArtifactJson;
  download: typeof artifactDownload;
  watch(session: Session, jobId: GenerationJob['id'], options: {readonly pollMs: number},
    signal: AbortSignal): AsyncIterable<GenerationJobView>;
  openArtifact(session: Session, request: OpenArtifactRequest, signal: AbortSignal): Promise<ArtifactPreview>;
}
