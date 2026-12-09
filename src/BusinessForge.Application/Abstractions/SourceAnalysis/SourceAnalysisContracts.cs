using System.Text.Json;

namespace BusinessForge.Application.Abstractions.SourceAnalysis;

/// <summary>Full immutable commit plus manifest identity, bound to an authorized repository.</summary>
public sealed record SourceRevision(string RepositoryId, string CommitSha, RevisionIdentity ManifestRevision);

/// <summary>Repository-relative source range, 1-based UTF-16 columns, exclusive end.</summary>
public sealed record SourceRange(string Path, int StartLine, int StartColumn, int EndLine, int EndColumn);

public enum SourceOwnership { Unknown, Generated, CustomOwned, Scaffold, Report }

public sealed record SourceLocation(
    SourceRevision Revision, string SourceSha256, SourceRange Range, SourceOwnership Ownership);

public enum SymbolKind { Type, Method, Property, Field, Component, Hook, Operation, Function }

public sealed record CodeSymbol(
    string Id, string ProjectKey, SymbolKind Kind, string CanonicalSignature,
    string? ModulePath, string? ExportName, IReadOnlyList<SourceLocation> Declarations);

public enum CodeRelation { Imports, Calls, Renders }
public enum SymbolResolution { Resolved, Ambiguous, Unresolved }

public sealed record SymbolEdge(
    string FromId, string? ToId, CodeRelation Kind, SourceLocation At, SymbolResolution Resolution);

public sealed record FeatureSymbolBinding(
    string SymbolId, string StableFeatureId, string? OperationId, string MetadataPath);

public enum ResourceAction { List, Detail, Create, Update, Delete }

public sealed record ResourceSymbolBinding(
    string ResourceId, string ComponentId, string? OperationId, ResourceAction Action);

public sealed record SourceIndexRequest(
    WorkspaceProject Project, SourceRevision Revision, string RelativeBuildDefinition);

// Tasks: V-01 — deterministic Roslyn/MSBuild artifacts bound to the exact source revision.
public sealed record CSharpSymbolIndex(
    string SchemaVersion, SourceRevision Revision, string Toolchain, bool Partial,
    IReadOnlyList<CodeSymbol> Symbols, IReadOnlyList<SymbolEdge> Calls,
    IReadOnlyList<FeatureSymbolBinding> Bindings, IReadOnlyList<ContractDiagnostic> Diagnostics);

public interface ICSharpSourceIndexer
{
    /// <summary>Index the immutable Release solution; partial results must include diagnostics.</summary>
    Task<ContractResult<CSharpSymbolIndex>> IndexAsync(SourceIndexRequest request, CancellationToken cancellationToken);
}

// Tasks: V-02 — TypeScript Compiler API, resolved aliases and stable route/resource bindings.
public sealed record TypeScriptSymbolIndex(
    string SchemaVersion, SourceRevision Revision, string Toolchain, bool Partial,
    IReadOnlyList<CodeSymbol> Symbols, IReadOnlyList<SymbolEdge> Edges,
    IReadOnlyList<ResourceSymbolBinding> Bindings, IReadOnlyList<ContractDiagnostic> Diagnostics);

public interface ITypeScriptSourceIndexer
{
    /// <summary>Use the requested immutable tsconfig and compiler metadata, not source regex.</summary>
    Task<ContractResult<TypeScriptSymbolIndex>> IndexAsync(SourceIndexRequest request, CancellationToken cancellationToken);
}

// Tasks: V-03 — unified business-to-code graph without conflating declared, static, and observed evidence.
public enum AnalysisNodeKind { Entity, Feature, Method, Rule, Workflow, Component, Operation, Symbol, Integration }
public enum GraphEvidence { Declared, Static, Runtime }
public enum GraphDirection { Inbound, Outbound, Both }

public sealed record AnalysisGraphNode(
    string Id, AnalysisNodeKind Kind, string Label, string? StableBusinessId,
    IReadOnlyList<SourceLocation> SourceLocations);

public sealed record AnalysisGraphEdge(
    string Id, string FromId, string ToId, string Kind, GraphEvidence Evidence, string EvidenceReference);

/// <summary>References an already-verified immutable producer artifact; payload retains the producer's schema.</summary>
public sealed record PinnedAnalysisInput(
    SourceRevision Revision, string ArtifactId, string ArtifactSha256, JsonElement Payload);

public sealed record MergeBusinessGraphRequest(
    WorkspaceProject Project, SourceRevision Revision, PinnedAnalysisInput BusinessIr,
    PinnedAnalysisInput? PersistenceMapping, CSharpSymbolIndex CSharpIndex,
    TypeScriptSymbolIndex? TypeScriptIndex, IReadOnlyList<PinnedAnalysisInput> RuntimeTraces);

public sealed record BusinessCodeGraph(
    string SchemaVersion, SourceRevision Revision, bool Partial, IReadOnlyList<string> MissingInputs,
    IReadOnlyList<AnalysisGraphNode> Nodes, IReadOnlyList<AnalysisGraphEdge> Edges,
    IReadOnlyList<ContractDiagnostic> Diagnostics);

public sealed record GraphSliceRequest(
    WorkspaceProject Project, SourceRevision Revision, string RootId, GraphDirection Direction, int MaxDepth, int MaxNodes);

public sealed record GraphSlice(
    SourceRevision Revision, IReadOnlyList<AnalysisGraphNode> Nodes, IReadOnlyList<AnalysisGraphEdge> Edges,
    bool Partial, bool Truncated);

public interface IBusinessCodeGraph
{
    /// <summary>Fail closed if producer artifacts are from different revisions.</summary>
    Task<ContractResult<BusinessCodeGraph>> MergeAsync(MergeBusinessGraphRequest request, CancellationToken cancellationToken);

    /// <summary>Return a scoped bounded traversal in stable order; every edge endpoint is present.</summary>
    Task<ContractResult<GraphSlice>> GetSliceAsync(GraphSliceRequest request, CancellationToken cancellationToken);
}

// Tasks: V-04 — projection supplies data only; Studio owns canvas layout, escaping and interaction.
public enum CodeGraphView { Business, EntityRelationship, Sequence }
public enum RelationshipCardinality { OneToOne, OneToMany, ManyToOne, ManyToMany }

public sealed record GraphProjectionRequest(
    WorkspaceProject Project, SourceRevision Revision, CodeGraphView View,
    string? SelectedNodeId, IReadOnlyList<string> Filters, int MaxNodes);

public sealed record ProjectedGraphEdge(
    AnalysisGraphEdge Edge, RelationshipCardinality? Cardinality, IReadOnlyList<string> ForeignKeyFieldIds);

public sealed record SequenceMessage(
    string Id, string FromNodeId, string ToNodeId, string Label, GraphEvidence Evidence, string? ParallelGroupId);

public sealed record GraphProjection(
    SourceRevision Revision, CodeGraphView View, string? SelectedNodeId, IReadOnlyList<AnalysisGraphNode> Nodes,
    IReadOnlyList<ProjectedGraphEdge> Edges, IReadOnlyList<SequenceMessage> Sequence,
    bool Partial, bool Truncated);

public interface ICodeGraphProjection
{
    Task<ContractResult<GraphProjection>> ProjectAsync(GraphProjectionRequest request, CancellationToken cancellationToken);
}

// Tasks: V-05 — bounded reverse impact traversal and read-only pinned source preview.
public sealed record CodeImpactRequest(
    WorkspaceProject Project, SourceRevision Revision, string RootId, int MaxDepth, int MaxNodes, int MaxPathsPerFeature);

public sealed record ImpactPath(
    IReadOnlyList<string> NodeIds, IReadOnlyList<string> EdgeIds, IReadOnlyList<GraphEvidence> Evidence);

public sealed record AffectedFeature(string StableFeatureId, IReadOnlyList<ImpactPath> Paths);

public sealed record CodeImpactSet(
    SourceRevision Revision, string RootId, IReadOnlyList<AffectedFeature> Affected, bool Partial, bool Truncated);

public sealed record SourcePreviewRequest(WorkspaceProject Project, SourceLocation Source);
public sealed record SourcePreview(SourceLocation Source, string Text, string Language);

public interface ICodeImpactReader
{
    Task<ContractResult<CodeImpactSet>> GetImpactAsync(CodeImpactRequest request, CancellationToken cancellationToken);
}

public interface ISourcePreviewReader
{
    /// <summary>Read the exact scoped indexed blob and range; never read from the working tree.</summary>
    Task<ContractResult<SourcePreview>> OpenSpanAsync(SourcePreviewRequest request, CancellationToken cancellationToken);
}
