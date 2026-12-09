using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>
/// Probes the pinned Clean Architecture solution template's NuGet dependencies against dependency-policy.json.
/// Replaces scripts/probe_template_dependencies.py.
/// </summary>
public static class TemplateDependencyProber
{
    public static int Run(string[] args)
    {
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var policyPath = Path.Combine(root, "config", "dependencies", "dependency-policy.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(policyPath));
        var evidence = doc.RootElement.GetProperty("templateDependencyEvidence");

        var tempDir = Directory.CreateTempSubdirectory("businessforge-template-probe-");
        try
        {
            var output = Path.Combine(tempDir.FullName, "TemplateProbe");
            var psi = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var arg in new[]
            {
                "new", "ca-sln", "--name", "TemplateProbe",
                "--client-framework", "React", "--database", "postgresql",
                "--no-update-check", "--output", output
            })
            {
                psi.ArgumentList.Add(arg);
            }

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("dotnet new failed to start");
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0)
            {
                Console.Error.Write(stdout);
                Console.Error.Write(stderr);
                return proc.ExitCode;
            }

            if (!evidence.TryGetProperty("dependencies", out var deps))
                return 0;

            var centralVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var props in Directory.EnumerateFiles(output, "Directory.Packages.props", SearchOption.AllDirectories))
            {
                var xdoc = XDocument.Load(props);
                foreach (var pkg in xdoc.Descendants("PackageVersion"))
                {
                    var name = pkg.Attribute("Include")?.Value;
                    var ver = pkg.Attribute("Version")?.Value;
                    if (!string.IsNullOrEmpty(name) && ver is not null)
                        centralVersions[name] = ver;
                }
            }

            foreach (var dep in deps.EnumerateArray())
            {
                if (dep.GetProperty("ecosystem").GetString() != "nuget")
                    continue;
                var expectedName = dep.GetProperty("name").GetString()!;
                var expectedVersion = dep.GetProperty("version").GetString()!;
                var refs = new List<string>();
                foreach (var csproj in Directory.EnumerateFiles(output, "*.csproj", SearchOption.AllDirectories))
                {
                    var xdoc = XDocument.Load(csproj);
                    if (xdoc.Descendants("PackageReference").Any(p =>
                        string.Equals(p.Attribute("Include")?.Value, expectedName, StringComparison.OrdinalIgnoreCase)))
                    {
                        refs.Add(Path.GetRelativePath(output, csproj).Replace('\\', '/'));
                    }
                }
                if (refs.Count == 0)
                {
                    Console.Error.WriteLine($"Template evidence failed: {expectedName} missing from generated projects");
                    return 1;
                }
                if (!centralVersions.TryGetValue(expectedName, out var foundVersion) || foundVersion != expectedVersion)
                {
                    Console.Error.WriteLine($"Template evidence failed: {expectedName} expected {expectedVersion}, found {foundVersion}");
                    return 1;
                }
                Console.WriteLine(
                    $"Template dependency evidence: {expectedName}@{expectedVersion}, scope={dep.GetProperty("scope").GetString()}, projects={string.Join(',', refs.OrderBy(r => r, StringComparer.Ordinal))}, decision={dep.GetProperty("decision").GetString()}");
            }
            return 0;
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }
}
