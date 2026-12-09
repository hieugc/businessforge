using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class TaskQueueTests
{
    [Fact]
    public void Queue_prefers_in_progress_keeps_order_and_bounds_output()
    {
        var tasks = Parse("""
            [
              {"id":"A","status":"DONE","title":"Past","notes":"not needed"},
              {"id":"B","status":"TODO","title":"Next","depends_on":["A"]},
              {"id":"C","status":"IN_PROGRESS","title":"Ongoing","implementation":{"contract":"docs/example.md"}},
              {"id":"D","status":"TODO","title":"Another"}
            ]
            """);

        var queue = TaskQueue.Read(tasks, 2);
        Assert.Equal(4, queue.Total);
        Assert.Equal(3, queue.Open);
        Assert.Equal(3, queue.DependencyReady);
        Assert.Equal(1, queue.More);
        Assert.Equal(new[] { "C", "B" }, queue.Candidates.Select(item => item.Id));
        Assert.Equal("docs/example.md", queue.Candidates[0].Contract);
    }

    [Fact]
    public void Queue_keeps_explicit_blocks_and_unknown_dependencies_out_of_candidates()
    {
        var tasks = Parse("""
            [
              {"id":"A","status":"BLOCKED","title":"Review blocker"},
              {"id":"B","status":"TODO","title":"Waiting","depends_on":["A"]},
              {"id":"C","status":"IN_PROGRESS","title":"Missing parent","depends_on":["MISSING"]},
              {"id":"D","status":"DONE","title":"Old"}
            ]
            """);

        var queue = TaskQueue.Read(tasks, 5);
        Assert.Equal(1, queue.Blocked);
        Assert.Equal(2, queue.WaitingForDependencies);
        Assert.Equal(0, queue.DependencyReady);
        Assert.Empty(queue.Candidates);
    }

    [Fact]
    public void Queue_does_not_reopen_completed_tasks()
    {
        var tasks = Parse("""[{"id":"A","status":"DONE","title":"Completed"}]""");
        var queue = TaskQueue.Read(tasks, 5);
        Assert.Equal(0, queue.Open);
        Assert.Empty(queue.Candidates);
    }

    private static JsonArray Parse(string json) => JsonNode.Parse(json)!.AsArray();
}
