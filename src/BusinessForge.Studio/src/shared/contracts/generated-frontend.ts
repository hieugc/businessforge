import type {ComponentType, ReactElement} from 'react';

// Compile-time ports for the starter generator/UI projection, not a second API client.
export interface ContractDiagnostic {
  readonly code: string;
  readonly path: string;
  readonly message: string;
}
export type ContractResult<T> =
  | {readonly ok: true; readonly value: T}
  | {readonly ok: false; readonly diagnostics: readonly ContractDiagnostic[]};

// Tasks: FE-01 FE-03 FE-04
export type ResourceRoute =
  | {readonly kind: 'list' | 'create'; readonly featureId: string}
  | {readonly kind: 'detail' | 'edit'; readonly featureId: string; readonly id: string};
export interface ResourceDescriptor {
  readonly featureId: string;
  readonly name: string;
  readonly entity: string;
  readonly listOperationId: string;
  readonly detailOperationId?: string;
  readonly createOperationId?: string;
  readonly updateOperationId?: string;
}
export type AuthState =
  | {readonly status: 'anonymous'}
  | {readonly status: 'authenticated'; readonly workspaceId: string; readonly subjectId: string};
export interface StarterAuthProvider {
  check(signal: AbortSignal): Promise<AuthState>;
  // Accept a validated internal route, never an arbitrary redirect URL.
  beginSignIn(returnRoute: ResourceRoute): Promise<void>;
}
export interface ResourceRoutePattern {
  readonly kind: ResourceRoute['kind'];
  readonly featureId: string;
  readonly fragmentPattern: string;
}
export interface ResourceRouteTable {
  readonly entries: readonly ResourceRoutePattern[];
  match(fragment: string): ResourceRoute | null;
  href(route: ResourceRoute): string;
}
export interface ResourceShell {
  buildRoutes(resources: readonly ResourceDescriptor[], capabilities: CapabilitySnapshot): ContractResult<ResourceRouteTable>;
  render(props: {readonly routes: ResourceRouteTable; readonly auth: StarterAuthProvider}): ReactElement;
}

// Tasks: FE-02
export interface ClientGenerationInput {
  readonly openApiJson: string;
  readonly sourceSha256: string;
  readonly nswagVersion: string;
  readonly configPath: string;
  readonly outputDirectory: string;
}
export interface GeneratedClientArtifact {
  readonly sourceSha256: string;
  readonly files: readonly {readonly relativePath: string; readonly sha256: string}[];
}
export interface OpenApiClientGenerator {
  generate(input: ClientGenerationInput, signal: AbortSignal): Promise<ContractResult<GeneratedClientArtifact>>;
}
export interface ApiTransport {
  fetch(input: RequestInfo | URL, init?: RequestInit, signal?: AbortSignal): Promise<Response>;
}

// Tasks: FE-03
export type RecordScreenMode = 'list' | 'detail' | 'create' | 'edit';
export type StructuredValue = string | number | boolean | null;
export interface FieldMetadata {
  readonly id: string;
  readonly wireName: string;
  readonly typeRef: string;
  readonly label: string;
  readonly required: boolean;
  readonly readOnly: boolean;
}
export type FieldView =
  | {readonly kind: 'column'; readonly field: FieldMetadata}
  | {readonly kind: 'input'; readonly field: FieldMetadata; readonly control: 'text' | 'number' | 'date' | 'boolean' | 'enum' | 'lookup'};
export interface ResourceListOptions {
  readonly page: number;
  readonly pageSize: number;
  // Allowed filter/sort keys and operators come from this operation's generated spec.
  readonly filters?: readonly {readonly fieldId: string; readonly operator: string; readonly value: StructuredValue}[];
  readonly sort?: readonly {readonly fieldId: string; readonly direction: 'asc' | 'desc'}[];
}
export interface RecordSnapshot<Row> {
  readonly row: Row;
  readonly etag: string | null;
  readonly canUpdate: boolean;
}
// Bind ListPage to the feature's generated page type; shared must not import a feature.
export interface ResourceCrudClient<Row, CreateBody, UpdateBody, ListPage> {
  list(options: ResourceListOptions, signal: AbortSignal): Promise<ListPage>;
  detail?(id: string, signal: AbortSignal): Promise<RecordSnapshot<Row>>;
  create?(input: CreateBody, signal: AbortSignal): Promise<Row>;
  update?(id: string, input: UpdateBody, ifMatch: string, signal: AbortSignal): Promise<RecordSnapshot<Row>>;
}
export interface ResourceScreenFactory {
  buildFieldView(field: FieldMetadata, mode: RecordScreenMode): ContractResult<FieldView>;
  renderForm(props: {readonly resource: ResourceDescriptor; readonly mode: 'create'} |
    {readonly resource: ResourceDescriptor; readonly mode: 'edit'; readonly id: string}): ReactElement;
}

// Tasks: FE-04
export type GrantAction = 'List' | 'Read' | 'Create' | 'Update' | 'Delete' | 'Execute';
export interface CapabilitySnapshot {
  readonly workspaceId: string;
  readonly revision: string;
  readonly entries: readonly {readonly featureId: string; readonly action: GrantAction; readonly allowed: boolean}[];
}
export interface WorkflowRecordRef {
  readonly featureId: string;
  readonly recordId: string;
}
export interface TransitionCapability {
  readonly transitionId: string;
  readonly label: string;
  readonly requiresConfirmation: boolean;
}
export interface WorkflowTransitionCommand {
  readonly record: WorkflowRecordRef;
  readonly transitionId: string;
  readonly expectedVersion: string;
  readonly idempotencyKey: string;
}
export interface WorkflowTransitionResult {
  readonly stateId: string;
  readonly version: string;
  readonly transitions: readonly TransitionCapability[];
}
export interface PermissionActions {
  loadCapabilities(signal: AbortSignal): Promise<CapabilitySnapshot>;
  visibleResources(resources: readonly ResourceDescriptor[], capabilities: CapabilitySnapshot): readonly ResourceDescriptor[];
  availableTransitions(record: WorkflowRecordRef, signal: AbortSignal): Promise<readonly TransitionCapability[]>;
  invokeTransition(command: WorkflowTransitionCommand, signal: AbortSignal): Promise<WorkflowTransitionResult>;
}

// Tasks: FE-05
export interface ExtensionSlotVersion {
  readonly key: string;
  readonly propsVersion: string;
}
export interface ExtensionValidation {
  readonly added: readonly string[];
  readonly removed: readonly string[];
  readonly incompatible: readonly string[];
  readonly diagnostics: readonly ContractDiagnostic[];
}
// Bind Slots to each generated app's own slot map. Do not redeclare its component props.
export interface FrontendExtensionPolicy<Slots extends Record<string, object>> {
  resolve<K extends Extract<keyof Slots, string>>(
    registry: {[S in keyof Slots]?: ComponentType<Slots[S]>}, key: K,
  ): ComponentType<Slots[K]> | undefined;
  validate(
    previous: readonly ExtensionSlotVersion[],
    next: readonly ExtensionSlotVersion[],
    bindings: {[S in keyof Slots]?: ComponentType<Slots[S]>},
  ): ExtensionValidation;
}
