"""Interface declarations for the Git/CLI slice; no command execution or registration."""

from collections.abc import Sequence
from dataclasses import dataclass
from pathlib import Path
from typing import Literal, Protocol, TypedDict


class OperationCancelled(Protocol):
    def __call__(self) -> bool: ...


class ScopedProject(TypedDict):
    workspace_id: str
    project_id: str


class VerifiedSnapshot(TypedDict):
    project: ScopedProject
    revision_id: str | None
    manifest_sha256: str
    inventory_sha256: str
    application: Path


# Tasks: C-01
class ProjectPath(TypedDict):
    path: str


class ProjectSummary(ProjectPath):
    project: str
    description: str
    entityCount: int


@dataclass(frozen=True)
class MetadataSelection:
    kind: Literal["openapi", "typescript", "ef-metadata"]
    relative_path: Path


@dataclass(frozen=True)
class CheckoutImportRequest:
    source: Path
    catalog_root: Path
    manifest_relative: Path
    metadata_slug: str | None = None
    metadata: MetadataSelection | None = None
    reviewed_sha256: str | None = None


class ImportDetails(TypedDict, total=False):
    path: str
    project: str
    source: str
    manifestSha256: str
    reviewSha256: str
    entityCount: int
    diagnostic: str
    detected: dict[str, list[str]]
    scanTruncated: bool


class ImportReview(ImportDetails):
    status: Literal["Preview", "MetadataPreview", "MetadataSelectionRequired",
                    "NoSupportedEntities", "Imported", "Conflict"]


class ProjectCatalogCommands(Protocol):
    def list_projects(self, root: Path) -> Sequence[ProjectSummary]: ...
    def create_project(self, root: Path, slug: str, name: str, description: str = "") -> ProjectPath: ...
    def import_manifest(self, source: Path, root: Path) -> ProjectPath: ...
    def inspect_checkout(self, request: CheckoutImportRequest) -> ImportReview: ...


# Tasks: C-02
class GenerationReceipt(TypedDict):
    status: Literal["Generated"]
    output: str
    stdout: str


class DiffReceiptFields(TypedDict, total=False):
    review: str
    reviewSha256: str


class InventoryDiff(DiffReceiptFields):
    added: list[str]
    removed: list[str]
    modified: list[str]
    unchanged: list[str]


@dataclass(frozen=True)
class DiffReview:
    previous: Path
    receipt: Path
    expected_review_sha256: str


class ApplyReceipt(ProjectPath):
    status: Literal["Applied", "AlreadyApplied"]


class GenerationCommands(Protocol):
    def generate(self, manifest: Path, output: Path, *, previous: Path | None = None,
                 seed_fixture: Path | None = None, verify: bool = False) -> GenerationReceipt: ...
    def diff(self, previous: Path, current: Path, *, receipt: Path | None = None) -> InventoryDiff: ...
    def apply(self, source: Path, target: Path, expected_inventory_sha256: str, *,
              review: DiffReview | None = None) -> ProjectPath: ...
    def apply_reviewed(self, change_set_id: str, target_id: str, expected_base_sha256: str,
                       idempotency_key: str, cancelled: OperationCancelled) -> ApplyReceipt: ...


# Tasks: C-03
TestProfile = Literal["all", "unit", "integration"]


class TestCounts(TypedDict):
    total: int
    executed: int
    passed: int


ToolStatus = Literal["Passed", "Failed", "Cancelled", "Blocked", "TimedOut"]


class ToolArtifact(TypedDict):
    kind: Literal["msbuild-binlog"]
    path: str
    sha256: str
    sizeBytes: int


class ToolStepResult(TypedDict, total=False):
    tests: TestCounts


class ToolStep(ToolStepResult):
    name: str
    command: list[str]
    status: ToolStatus
    durationMs: int
    exitCode: int
    stdout: str
    stderr: str


class ToolReportOptions(TypedDict, total=False):
    profile: TestProfile


class ToolReport(ToolReportOptions):
    status: ToolStatus
    command: Literal["build", "test"]
    configuration: Literal["Release"]
    startedUtc: str
    durationMs: int
    sourceSha256: str
    sourceScope: Literal["build-context-files-v1"]
    artifacts: list[ToolArtifact]
    exitCode: int
    stdout: str
    stderr: str
    steps: list[ToolStep]


class BuildTestCommands(Protocol):
    def build(self, application: Path, *, report: Path | None = None,
              binlog: Path | None = None) -> ToolReport: ...
    def test(self, application: Path, *, profile: TestProfile = "all",
             report: Path | None = None) -> ToolReport: ...


# Tasks: C-04
@dataclass(frozen=True)
class DemoOptions:
    profile: str
    seed_reference: str
    retention: Literal["Keep", "ResetDisposable"]


class DemoHandle(TypedDict):
    demo_id: str
    api_url: str
    studio_url: str
    resource_ids: list[str]


class DemoReceipt(TypedDict):
    demo_id: str
    status: Literal["Passed", "Failed", "Blocked"]
    seed_sha256: str | None
    checks: dict[str, Literal["Passed", "Failed", "NotRun"]]
    artifact_refs: list[str]


class DemoCommands(Protocol):
    def compose(self, snapshot: VerifiedSnapshot, options: DemoOptions,
                cancelled: OperationCancelled) -> DemoHandle: ...
    def verify(self, handle: DemoHandle, cancelled: OperationCancelled) -> DemoReceipt: ...
    def stop(self, handle: DemoHandle, cancelled: OperationCancelled) -> None: ...


# Tasks: C-05
class FactorySession(TypedDict):
    workspace_id: str
    actor_id: str


class GenerationProfileSelection(TypedDict, total=False):
    profile_id: str
    profile_version: str


class ReviewedGeneration(GenerationProfileSelection):
    project_id: str
    revision_id: str | None
    manifest_sha256: str
    idempotency_key: str


class ProjectDescriptor(TypedDict):
    project: ScopedProject
    revision_id: str | None
    manifest_sha256: str
    entity_count: int
    task_ids: list[str]


class FactoryJob(TypedDict):
    job_id: str
    status: Literal["Queued", "Running", "Completed", "Failed", "Cancelled"]


class FactoryDiff(TypedDict):
    job_id: str
    review_sha256: str
    expected_base_sha: str
    changes: InventoryDiff


class FactoryToolCommands(Protocol):
    def describe_project(self, project_id: str, session: FactorySession) -> ProjectDescriptor: ...
    def run_generation(self, request: ReviewedGeneration, session: FactorySession) -> FactoryJob: ...
    def review_diff(self, job_id: str, session: FactorySession) -> FactoryDiff: ...
    def apply_reviewed(self, job_id: str, review_sha256: str, expected_base_sha: str,
                       idempotency_key: str, session: FactorySession) -> ApplyReceipt: ...


# Tasks: C-06
ReleaseProject = Literal["crm", "inventory", "hrm"]
GateState = Literal["Passed", "Failed", "NotRun", "Blocked", "Skipped"]


class AcceptanceRow(TypedDict):
    project: ReleaseProject
    profile: str
    manifest_sha256: str
    plan_sha256: str
    toolchain_sha256: str
    required_gates: list[str]
    verdicts: dict[str, GateState]
    artifact_refs: list[str]


class AcceptanceMatrix(TypedDict):
    candidate_sha: str
    rows: list[AcceptanceRow]


class ReleaseArtifact(TypedDict):
    kind: str
    relative_path: str
    size_bytes: int
    sha256: str


class ReleaseManifest(TypedDict):
    version: str
    candidate_sha: str
    schema_version: str
    profile_versions: dict[str, str]
    tool_versions: dict[str, str]
    artifacts: list[ReleaseArtifact]
    clean_start: Literal["Passed"]


class ReleaseAcceptanceCommands(Protocol):
    def run_matrix(self, candidate_sha: str, projects: Sequence[ReleaseProject], profiles: Sequence[str],
                   cancelled: OperationCancelled) -> AcceptanceMatrix: ...
    def package(self, matrix: AcceptanceMatrix, version: str, output: Path,
                cancelled: OperationCancelled) -> ReleaseManifest: ...
