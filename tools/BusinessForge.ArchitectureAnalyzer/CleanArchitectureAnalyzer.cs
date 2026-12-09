using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace BusinessForge.ArchitectureAnalyzer;

// Tasks: AR-04
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CleanArchitectureAnalyzer : DiagnosticAnalyzer
{
    private const string Category = "BusinessForgeArchitecture";
    private const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";

    private static readonly DiagnosticDescriptor Evaluated = new(
        "BFARC0000", "Architecture compilation analyzed", "Analyzed architecture of '{0}'",
        Category, DiagnosticSeverity.Info, true);

    private static readonly DiagnosticDescriptor ForbiddenDependency = new(
        "BFARC0001", "Layer dependency is not allowed", "'{0}' may not depend on '{1}'",
        Category, DiagnosticSeverity.Error, true, customTags: [WellKnownDiagnosticTags.NotConfigurable]);

    private static readonly DiagnosticDescriptor EndpointConstruction = new(
        "BFARC0002", "Web endpoints cannot construct a DbContext", "Construct '{0}' in Infrastructure or through composition-root DI",
        Category, DiagnosticSeverity.Error, true, customTags: [WellKnownDiagnosticTags.NotConfigurable]);

    private static readonly string[] PlatformNamespaces =
    [
        "BusinessForge.ControlApi", "BusinessForge.Domain", "BusinessForge.Application",
        "BusinessForge.Infrastructure", "BusinessForge.ModelGen"
    ];

    private static readonly IReadOnlyDictionary<string, string[]> ForbiddenLayers =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["App.Domain"] = ["App.Application", "App.Infrastructure", "App.Web",
                "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore"],
            ["App.Application"] = ["App.Infrastructure", "App.Web",
                "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore"],
            ["App.Infrastructure"] = ["App.Web"],
            ["App.Web"] = []
        };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Evaluated, ForbiddenDependency, EndpointConstruction, PlatformEndpointRule.DirectDbContext];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var assembly = start.Compilation.AssemblyName;
            if (assembly == "BusinessForge.ControlApi")
            {
                PlatformEndpointRule.Register(start);
                return;
            }
            if (assembly is null || !ForbiddenLayers.TryGetValue(assembly, out var layers))
                return;

            var forbidden = PlatformNamespaces.Concat(layers).ToArray();
            start.RegisterSyntaxNodeAction(node => AnalyzeReference(node, assembly, forbidden),
                SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            if (assembly == "App.Web")
            {
                start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(
                    "build_property.MSBuildProjectDirectory", out var projectDirectory);
                var composition = string.IsNullOrWhiteSpace(projectDirectory) ? null : Path.Combine(projectDirectory, "Program.cs");
                start.RegisterOperationAction(operation => AnalyzeObjectCreation(operation, composition), OperationKind.ObjectCreation);
            }
            start.RegisterCompilationEndAction(end => end.ReportDiagnostic(Diagnostic.Create(Evaluated, Location.None, assembly)));
        });
    }

    private static void AnalyzeReference(SyntaxNodeAnalysisContext context, string assembly, string[] forbidden)
    {
        // Analyze the innermost bound token, not just using directives. This covers aliases,
        // fully-qualified calls, extension/member access and generic type arguments.
        var node = (SimpleNameSyntax)context.Node;
        if (node.Parent is BaseNamespaceDeclarationSyntax || node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                .Any(declaration => declaration.Name.Span.Contains(node.Span)))
            return;
        var symbol = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol;
        if (symbol is IAliasSymbol alias)
            symbol = alias.Target;

        var ns = symbol is INamespaceSymbol symbolNamespace ? symbolNamespace : symbol?.ContainingNamespace;
        var name = ns?.ToDisplayString();
        if (name is null || !forbidden.Any(prefix => name == prefix || name.StartsWith(prefix + ".", StringComparison.Ordinal)))
            return;

        context.ReportDiagnostic(Diagnostic.Create(ForbiddenDependency, node.GetLocation(), assembly, name));
    }

    private static void AnalyzeObjectCreation(OperationAnalysisContext context, string? compositionRoot)
    {
        if (context.Operation is not IObjectCreationOperation { Type: INamedTypeSymbol constructed })
            return;
        var file = context.Operation.Syntax.SyntaxTree.FilePath;
        if (compositionRoot is not null && file == compositionRoot)
            return; // The generated composition root is allowed to wire Infrastructure.
        for (var type = constructed; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() != DbContext)
                continue;
            context.ReportDiagnostic(Diagnostic.Create(
                EndpointConstruction, context.Operation.Syntax.GetLocation(), constructed.ToDisplayString()));
            break;
        }
    }
}
