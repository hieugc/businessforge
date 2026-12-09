using BusinessForge.ModelGen.Execution;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FlowExpressionEvaluatorTests
{
    [Fact]
    public void EvaluatesTypedOperatorsAndRejectsTypeMismatches()
    {
        var scope = new Dictionary<string, object?>
        {
            ["amount"] = 150m,
            ["email"] = "lead@example.com",
            ["flag"] = true,
            ["opt"] = null
        };

        var expr = new FlowBinaryNode(
            "AND",
            new FlowBinaryNode(">=", new FlowVariableNode("amount"), new FlowLiteralNode(100m)),
            new FlowBinaryNode("endsWith", new FlowVariableNode("email"), new FlowLiteralNode("@example.com")));

        FlowExpressionEvaluator.Evaluate(expr, scope).Should().Be(true);
        FlowExpressionEvaluator.Evaluate(
            new FlowBinaryNode("??", new FlowVariableNode("opt"), new FlowLiteralNode("fallback")),
            scope).Should().Be("fallback");

        var mismatch = new FlowBinaryNode(">", new FlowVariableNode("email"), new FlowLiteralNode(10));
        FluentActions.Invoking(() => FlowExpressionEvaluator.Evaluate(mismatch, scope))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void BoundedLoopRunnerPreventsInfiniteWhileLoop()
    {
        var scope = new Dictionary<string, object?> { ["i"] = 0 };
        var cond = new FlowBinaryNode("<", new FlowVariableNode("i"), new FlowLiteralNode(3));

        var executed = BoundedLoopRunner.ExecuteWhile(
            cond,
            scope,
            idx => scope["i"] = idx + 1,
            maxIterations: 10);

        executed.Should().Be(3);

        var alwaysTrue = new FlowLiteralNode(true);
        FluentActions.Invoking(() => BoundedLoopRunner.ExecuteWhile(alwaysTrue, scope, _ => { }, maxIterations: 5))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*maxIterations (5)*");
    }
}
