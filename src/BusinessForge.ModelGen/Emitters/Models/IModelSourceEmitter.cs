using BusinessForge.ModelGen.Compilation;

namespace BusinessForge.ModelGen.Emitters.Models;

internal interface IModelSourceEmitter
{
    // Produces text only; callers decide where and when to write it.
    EmittedModelSource Emit(ValidatedManifest manifest);
}

internal sealed record EmittedModelSource(string Project, string Prefix, int EntityCount, int TypeCount,
    string CSharp, string TypeScript);
