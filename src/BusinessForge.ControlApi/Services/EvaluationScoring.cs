namespace BusinessForge.ControlApi.Services;

public sealed record EvaluationDimensionScores(
    double RequirementUnderstanding,
    double SpecificationCompleteness,
    double ArchitectureCorrectness,
    double InterfaceCompliance,
    double BusinessLogicCorrectness,
    double CodeQuality,
    double TestQuality,
    double Security,
    double RuntimeCorrectness,
    double UiUxCompliance,
    double ToolUsageEfficiency,
    double TokenConsumption,
    double TaskCompletionTime,
    double RetryCountScore,
    double RegressionRateScore);

public sealed record EvaluationScoreSummary(
    double WeightedScore,
    bool Accepted,
    bool CriticalFailure,
    IReadOnlyDictionary<string, double> DimensionBreakdown);

public static class EvaluationScoring
{
    public static EvaluationScoreSummary Compute(
        EvaluationDimensionScores s,
        bool explicitCriticalFailure = false,
        double acceptanceThreshold = 75.0)
    {
        var functional = (s.RequirementUnderstanding + s.SpecificationCompleteness + s.BusinessLogicCorrectness + s.RuntimeCorrectness) / 4.0;
        var architecture = (s.ArchitectureCorrectness + s.InterfaceCompliance) / 2.0;
        var maintainability = (s.RetryCountScore + s.RegressionRateScore) / 2.0;
        var tokenEff = (s.TokenConsumption + s.ToolUsageEfficiency) / 2.0;

        var weighted =
            functional * 0.25 +
            architecture * 0.15 +
            s.TestQuality * 0.15 +
            s.Security * 0.10 +
            s.UiUxCompliance * 0.10 +
            s.CodeQuality * 0.10 +
            tokenEff * 0.05 +
            s.TaskCompletionTime * 0.05 +
            maintainability * 0.05;

        var critical = explicitCriticalFailure
            || s.Security < 50.0
            || s.RuntimeCorrectness < 50.0
            || s.BusinessLogicCorrectness < 50.0;

        var accepted = !critical && weighted >= acceptanceThreshold;
        var breakdown = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["requirementUnderstanding"] = s.RequirementUnderstanding,
            ["specificationCompleteness"] = s.SpecificationCompleteness,
            ["architectureCorrectness"] = s.ArchitectureCorrectness,
            ["interfaceCompliance"] = s.InterfaceCompliance,
            ["businessLogicCorrectness"] = s.BusinessLogicCorrectness,
            ["codeQuality"] = s.CodeQuality,
            ["testQuality"] = s.TestQuality,
            ["security"] = s.Security,
            ["runtimeCorrectness"] = s.RuntimeCorrectness,
            ["uiUxCompliance"] = s.UiUxCompliance,
            ["toolUsageEfficiency"] = s.ToolUsageEfficiency,
            ["tokenConsumption"] = s.TokenConsumption,
            ["taskCompletionTime"] = s.TaskCompletionTime,
            ["retryCountScore"] = s.RetryCountScore,
            ["regressionRateScore"] = s.RegressionRateScore,
            ["weightedTotal"] = Math.Round(weighted, 2)
        };

        return new EvaluationScoreSummary(Math.Round(weighted, 2), accepted, critical, breakdown);
    }
}
