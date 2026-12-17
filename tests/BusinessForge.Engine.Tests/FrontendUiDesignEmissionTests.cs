using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation.Emitters;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FrontendUiDesignEmissionTests
{
    [Fact]
    public void EmitFrontend_Consumes_UiDesign_Metadata_Into_Generated_Artifacts()
    {
        var stageDir = Path.Combine(Path.GetTempPath(), $"bf-uidesign-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stageDir);
        try
        {
            var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
            var ir = new JsonObject
            {
                ["projectId"] = "crm",
                ["entities"] = new JsonArray(),
                ["uiDesign"] = new JsonObject
                {
                    ["pages"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "leads-board", ["title"] = "Leads Board", ["route"] = "/leads/board" }
                    },
                    ["theme"] = new JsonObject
                    {
                        ["preset"] = "Compact",
                        ["primaryColor"] = "#0f766e",
                        ["radiusPx"] = 6,
                        ["density"] = "compact",
                    },
                    ["preservedSlots"] = new JsonArray("crm.leads.summary"),
                },
            };

            FrontendGeneration.EmitFrontend(stageDir, ir, "frontend", repoRoot, queries: []);

            var uiDesignTs = File.ReadAllText(Path.Combine(stageDir, "frontend/src/generated/uiDesign.ts"));
            var uiThemeCss = File.ReadAllText(Path.Combine(stageDir, "frontend/src/generated/uiTheme.css"));
            Assert.Contains("leads-board", uiDesignTs);
            Assert.Contains("crm.leads.summary", uiDesignTs);
            Assert.Contains("#0f766e", uiThemeCss);
            Assert.Contains("6px", uiThemeCss);
        }
        finally
        {
            if (Directory.Exists(stageDir))
                Directory.Delete(stageDir, recursive: true);
        }
    }
}
