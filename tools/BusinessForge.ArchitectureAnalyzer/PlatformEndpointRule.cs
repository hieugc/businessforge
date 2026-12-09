using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BusinessForge.ArchitectureAnalyzer;

internal static class PlatformEndpointRule
{
    internal static readonly DiagnosticDescriptor DirectDbContext = new(
        "BFARC0003", "Control API endpoint cannot use an EF DbContext",
        "Endpoint may not use '{0}'; call an application port or service instead",
        "BusinessForgeArchitecture", DiagnosticSeverity.Error, true,
        customTags: [WellKnownDiagnosticTags.NotConfigurable]);

    internal static void Register(CompilationStartAnalysisContext context)
    {
        var dbContext = context.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbContext");
        if (dbContext is null) return;
        context.RegisterSyntaxNodeAction(node => Check(node, dbContext), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
    }

    private static void Check(SyntaxNodeAnalysisContext context, INamedTypeSymbol dbContext)
    {
        // Restrict the rule to endpoint source; composition and persistence can wire EF.
        var path = "/" + context.Node.SyntaxTree.FilePath.Replace('\\', '/').TrimStart('/');
        if (!path.Contains("/BusinessForge.ControlApi/Endpoints/", StringComparison.OrdinalIgnoreCase))
            return;

        var symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
        var type = symbol switch
        {
            IAliasSymbol { Target: ITypeSymbol target } => target,
            ITypeSymbol value => value,
            IParameterSymbol parameter => parameter.Type,
            ILocalSymbol local => local.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            IMethodSymbol method => method.ContainingType,
            _ => null
        };
        for (var candidate = type as INamedTypeSymbol; candidate is not null; candidate = candidate.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, dbContext))
                continue;
            context.ReportDiagnostic(Diagnostic.Create(DirectDbContext, context.Node.GetLocation(), type!.ToDisplayString()));
            return;
        }
    }
}
