/// <summary>Typed parameter information stored in the callable symbol table.</summary>
public sealed record CallableParameterDescriptor(
    string Id,
    string Name,
    string TypeRef,
    bool Required,
    bool Collection);

/// <summary>Immutable metadata shared by business features and reusable methods.</summary>
public sealed record CallableDescriptor(
    string Id,
    string Kind,
    string Version,
    IReadOnlyList<CallableParameterDescriptor> Input,
    IReadOnlyList<CallableParameterDescriptor> Output,
    bool IsAsync,
    string SideEffect,
    string Scope,
    string Implementation,
    string HandlerKey,
    string SourcePath);
