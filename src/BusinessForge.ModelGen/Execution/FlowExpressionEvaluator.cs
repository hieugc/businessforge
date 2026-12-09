namespace BusinessForge.ModelGen.Execution;

public abstract record FlowExpressionNode;

public sealed record FlowLiteralNode(object? Value) : FlowExpressionNode;

public sealed record FlowVariableNode(string Name) : FlowExpressionNode;

public sealed record FlowUnaryNode(string Operator, FlowExpressionNode Operand) : FlowExpressionNode;

public sealed record FlowBinaryNode(
    string Operator,
    FlowExpressionNode Left,
    FlowExpressionNode Right) : FlowExpressionNode;

/// <summary>
/// Evaluates typed Business Flow expressions without executing arbitrary code.
/// </summary>
public static class FlowExpressionEvaluator
{
    public static object? Evaluate(
        FlowExpressionNode node,
        IReadOnlyDictionary<string, object?> scope)
    {
        return node switch
        {
            FlowLiteralNode lit => lit.Value,
            FlowVariableNode varNode => scope.TryGetValue(varNode.Name, out var val) ? val : null,
            FlowUnaryNode unary => EvaluateUnary(unary.Operator, Evaluate(unary.Operand, scope)),
            FlowBinaryNode bin => EvaluateBinary(bin.Operator, bin.Left, bin.Right, scope),
            _ => throw new InvalidOperationException($"Unsupported expression node: {node.GetType().Name}")
        };
    }

    private static object? EvaluateUnary(string op, object? operand)
    {
        return op switch
        {
            "NOT" => operand is bool b
                ? !b
                : throw new InvalidOperationException("NOT operator requires a boolean operand."),
            "is null" => operand is null,
            "is not null" => operand is not null,
            _ => throw new InvalidOperationException($"Unsupported unary operator: {op}")
        };
    }

    private static object? EvaluateBinary(
        string op,
        FlowExpressionNode leftNode,
        FlowExpressionNode rightNode,
        IReadOnlyDictionary<string, object?> scope)
    {
        if (op == "AND")
            return AsBool(Evaluate(leftNode, scope), "AND") && AsBool(Evaluate(rightNode, scope), "AND");
        if (op == "OR")
            return AsBool(Evaluate(leftNode, scope), "OR") || AsBool(Evaluate(rightNode, scope), "OR");

        var left = Evaluate(leftNode, scope);
        var right = Evaluate(rightNode, scope);

        return op switch
        {
            "??" => left ?? right,
            "==" => Equals(left, right),
            "!=" => !Equals(left, right),
            ">" => CompareDecimals(left, right, op) > 0,
            "<" => CompareDecimals(left, right, op) < 0,
            ">=" => CompareDecimals(left, right, op) >= 0,
            "<=" => CompareDecimals(left, right, op) <= 0,
            "+" => AddOrConcat(left, right),
            "-" => AsDecimal(left, op) - AsDecimal(right, op),
            "*" => AsDecimal(left, op) * AsDecimal(right, op),
            "/" => AsDecimal(right, op) == 0m
                ? throw new DivideByZeroException("Division by zero in flow expression.")
                : AsDecimal(left, op) / AsDecimal(right, op),
            "%" => AsDecimal(right, op) == 0m
                ? throw new DivideByZeroException("Modulo by zero in flow expression.")
                : AsDecimal(left, op) % AsDecimal(right, op),
            "contains" => AsString(left, op).Contains(AsString(right, op), StringComparison.Ordinal),
            "startsWith" => AsString(left, op).StartsWith(AsString(right, op), StringComparison.Ordinal),
            "endsWith" => AsString(left, op).EndsWith(AsString(right, op), StringComparison.Ordinal),
            _ => throw new InvalidOperationException($"Unsupported binary operator: {op}")
        };
    }

    private static bool AsBool(object? value, string op) =>
        value is bool b ? b : throw new InvalidOperationException($"Operator {op} requires boolean operands.");

    private static string AsString(object? value, string op) =>
        value is string s ? s : throw new InvalidOperationException($"Operator {op} requires string operands.");

    private static decimal AsDecimal(object? value, string op) =>
        value switch
        {
            int i => i,
            long l => l,
            short s => s,
            byte b => b,
            float f => (decimal)f,
            double d => (decimal)d,
            decimal dec => dec,
            _ => throw new InvalidOperationException($"Operator {op} requires numeric operands.")
        };

    private static int CompareDecimals(object? left, object? right, string op) =>
        AsDecimal(left, op).CompareTo(AsDecimal(right, op));

    private static object AddOrConcat(object? left, object? right) =>
        (left, right) switch
        {
            (string a, string b) => a + b,
            _ => AsDecimal(left, "+") + AsDecimal(right, "+")
        };
}

/// <summary>
/// Executes bounded While / DoWhile loops and rejects infinite loops cleanly.
/// </summary>
public static class BoundedLoopRunner
{
    public static int ExecuteWhile(
        FlowExpressionNode condition,
        IDictionary<string, object?> scope,
        Action<int> body,
        int maxIterations = 1000,
        bool doWhile = false)
    {
        if (maxIterations <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxIterations));

        var count = 0;
        if (doWhile)
        {
            body(count++);
        }

        while (FlowExpressionEvaluator.Evaluate(condition, scope.AsReadOnly()) is true)
        {
            if (count >= maxIterations)
                throw new InvalidOperationException($"Loop exceeded maxIterations ({maxIterations}).");
            body(count++);
        }

        return count;
    }
}
