using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Supporting helpers for reference seeds, project graph validation, and generated domain test execution.
/// Replaces reference_seeds, validate_graph, and run_generated_domain_tests from Python scripts.
/// </summary>
public static class ScaffoldSupport
{
    public static JsonObject ReferenceSeeds(JsonObject ir)
    {
        var entities = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal);
        var rows = new List<(string EntityId, string KeyJson, JsonObject Row)>();
        var unsupported = new JsonArray();
        var used = new HashSet<(string EntityId, string KeyJson)>();

        var types = (ir["types"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(t => t["id"]?.GetValue<string>() ?? t["name"]?.GetValue<string>() ?? "", StringComparer.Ordinal);

        foreach (var t in types)
        {
            if (t["kind"]?.GetValue<string>() != "lookup") continue;
            var lookupEntityId = t["lookupEntityId"]?.GetValue<string>() ?? "";
            var key = t["keyField"]?.GetValue<string>() ?? "";
            var label = t["labelField"]?.GetValue<string>() ?? "";
            var rels = (ir["relationships"] as JsonArray ?? []).OfType<JsonObject>();

            if (!entities.TryGetValue(lookupEntityId, out var entity)
                || entity["primaryKey"]?.GetValue<string>() != key
                || (entity["fields"] as JsonArray ?? []).OfType<JsonObject>().Any(f => f["required"]?.GetValue<bool>() == true && f["name"]?.GetValue<string>() != key && f["name"]?.GetValue<string>() != label)
                || rels.Any(r => (r["cardinality"]?.GetValue<string>() == "manyToOne" ? r["from"] : r["to"])?.GetValue<string>() == entity["name"]?.GetValue<string>()))
            {
                unsupported.Add(new JsonObject { ["typeId"] = t["id"]!.GetValue<string>(), ["reason"] = "Additional data or relationship fixture required" });
                continue;
            }

            var entityStableId = entity["stableId"]!.GetValue<string>();
            var baseType = t["baseType"]?.GetValue<string>() ?? "string";
            foreach (var v in (t["values"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var raw = v["wireValue"]!.GetValue<string>();
                JsonNode converted = baseType switch
                {
                    "int" => JsonValue.Create(int.Parse(raw))!,
                    "uuid" => JsonValue.Create(Guid.Parse(raw).ToString())!,
                    _ => JsonValue.Create(raw)!
                };
                var keyJson = converted.ToJsonString();
                if (!used.Add((entityStableId, keyJson)))
                    throw new InvalidOperationException("Duplicate reference seed key");

                rows.Add((entityStableId, keyJson, new JsonObject
                {
                    ["entityId"] = entityStableId,
                    ["key"] = converted.DeepClone(),
                    ["fields"] = new JsonObject { [key] = converted.DeepClone(), [label] = v["label"]!.GetValue<string>() }
                }));
            }
        }

        var sortedRows = new JsonArray(rows.OrderBy(r => (r.EntityId, r.KeyJson)).Select(r => r.Row).ToArray());
        return new JsonObject { ["profile"] = "reference", ["applied"] = false, ["rows"] = sortedRows, ["unsupported"] = unsupported };
    }

    public static void ValidateGraph(JsonArray projects, JsonArray refs)
    {
        var ids = projects.OfType<JsonObject>().Select(p => p["projectId"]!.GetValue<string>()).ToList();
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
            throw new InvalidOperationException("Duplicate project");

        var allowed = new HashSet<(string, string)>
        {
            ("Application", "Domain"), ("Infrastructure", "Domain"), ("Infrastructure", "Application"),
            ("Web", "Application"), ("Web", "Infrastructure")
        };
        var pairs = refs.OfType<JsonObject>()
            .Select(r => (r["fromProject"]!.GetValue<string>(), r["toProject"]!.GetValue<string>()))
            .ToList();
        if (pairs.Distinct().Count() != pairs.Count || pairs.Any(p => !ids.Contains(p.Item1) || !ids.Contains(p.Item2) || !allowed.Contains(p)))
            throw new InvalidOperationException("Invalid architecture project reference");
        if (!pairs.ToHashSet().SetEquals(allowed))
            throw new InvalidOperationException("Missing mandatory architecture project reference");
    }

    private static readonly SemaphoreSlim TestGenBuildLock = new(1, 1);

    public static JsonObject RunGeneratedDomainTests(
        BoundedProcessRunner runner,
        string repoRoot,
        string manifestPath,
        string stageDir,
        string tempDir,
        JsonObject ir,
        bool verify,
        string? planDigest = null)
    {
        if (!verify)
        {
            return new JsonObject
            {
                ["status"] = "NotRun",
                ["reason"] = "Verification was not requested for this generation run.",
                ["executed"] = false,
                ["passed"] = 0,
                ["failed"] = 0,
                ["skipped"] = 0,
                ["planDigest"] = planDigest ?? ""
            };
        }

        var hasExamples = (ir["rules"] as JsonArray ?? []).OfType<JsonObject>()
            .Any(r => r["examples"] is JsonArray ex && ex.Count > 0);
        var testTool = Path.Combine(repoRoot, "tools/BusinessForge.TestGen/BusinessForge.TestGen.csproj");
        TestGenBuildLock.Wait();
        try
        {
            var buildRes = runner.Run("dotnet", ["build", testTool, "--configuration", "Release", "--disable-build-servers"], repoRoot, repoRoot);
            if (buildRes.ExitCode != 0)
                throw new InvalidOperationException("Failed to build BusinessForge.TestGen: " + buildRes.Stderr + "\n" + buildRes.Stdout);
        }
        finally
        {
            TestGenBuildLock.Release();
        }

        var testDir = Path.Combine(tempDir, "domain-tests");
        Directory.CreateDirectory(testDir);

        var structFile = Path.Combine(testDir, "StructuralTests.g.cs");
        var structRes = runner.Run("dotnet", [
            "run", "--no-build", "--configuration", "Release", "--project", testTool, "--",
            "emit-structural", manifestPath, "--generated-app", stageDir, "--output", structFile
        ], repoRoot, repoRoot);
        if (structRes.ExitCode != 0)
            throw new InvalidOperationException("Failed to emit structural tests: " + structRes.Stderr);

        if (hasExamples)
        {
            var testFile = Path.Combine(testDir, "DomainTests.g.cs");
            var emitRes = runner.Run("dotnet", [
                "run", "--no-build", "--configuration", "Release", "--project", testTool, "--",
                "emit-domain", manifestPath, "--framework", "xunit", "--generated-app", stageDir, "--output", testFile
            ], repoRoot, repoRoot);
            if (emitRes.ExitCode != 0)
                throw new InvalidOperationException("Failed to emit domain tests: " + emitRes.Stderr);
        }

        var appCsproj = Path.GetRelativePath(Path.GetFullPath(testDir), Path.GetFullPath(Path.Combine(stageDir, "src/App.Application/App.Application.csproj")));
        var infraCsproj = Path.GetRelativePath(Path.GetFullPath(testDir), Path.GetFullPath(Path.Combine(stageDir, "src/App.Infrastructure/App.Infrastructure.csproj")));
        File.WriteAllText(Path.Combine(testDir, "DomainTests.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <PropertyGroup>\n"
            + "    <TargetFramework>net10.0</TargetFramework>\n"
            + "    <IsTestProject>true</IsTestProject>\n"
            + "  </PropertyGroup>\n"
            + "  <ItemGroup>\n"
            + $"    <ProjectReference Include=\"{appCsproj}\" />\n"
            + $"    <ProjectReference Include=\"{infraCsproj}\" />\n"
            + "    <PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.12.0\" />\n"
            + "    <PackageReference Include=\"xunit\" Version=\"2.9.2\" />\n"
            + "    <PackageReference Include=\"xunit.runner.visualstudio\" Version=\"3.0.0\" />\n"
            + "  </ItemGroup>\n"
            + "</Project>\n");

        const string cmd = "dotnet test -c Release --disable-build-servers --logger trx;LogFileName=domain.trx";
        var testRes = runner.Run("dotnet", ["test", "-c", "Release", "--disable-build-servers", "--logger", "trx;LogFileName=domain.trx"], testDir, tempDir);
        if (testRes.ExitCode != 0)
            throw new InvalidOperationException("Generated structural/domain tests failed: " + testRes.Stdout + testRes.Stderr);

        var trxDoc = XDocument.Load(Path.Combine(testDir, "TestResults", "domain.trx"));
        var results = trxDoc.Descendants().Where(e => e.Name.LocalName == "UnitTestResult").ToList();
        var passed = results.Count(e => e.Attribute("outcome")?.Value == "Passed");
        var skipped = results.Count(e => e.Attribute("outcome")?.Value == "NotExecuted");
        var failed = results.Count - passed - skipped;
        if (passed <= 0 || failed != 0 || skipped != 0)
            throw new InvalidOperationException($"Generated tests failed: passed={passed}, failed={failed}, skipped={skipped}");

        var testIds = new JsonArray();
        foreach (var r in results)
        {
            if (r.Attribute("testName")?.Value is { } tn) testIds.Add(tn);
        }

        return new JsonObject
        {
            ["status"] = "Passed",
            ["executed"] = true,
            ["passed"] = passed,
            ["failed"] = failed,
            ["skipped"] = skipped,
            ["planDigest"] = planDigest ?? "",
            ["command"] = cmd,
            ["exitCode"] = testRes.ExitCode,
            ["testIds"] = testIds
        };
    }
}
