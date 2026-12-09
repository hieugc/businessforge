namespace BusinessForge.Cli;

internal static class GenerationPublicationRegression
{
    internal static async Task VerifyAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "bf-atomic-publication-" + Guid.NewGuid().ToString("N"));
        var plans = Path.Combine(root, "plans");
        var output = Path.Combine(root, "apps");
        var project = Path.Combine(output, "crm");
        var custom = Path.Combine(project, "Custom", "Keep.cs");

        async Task<ChangeSetRef> Plan(string value)
        {
            var result = await GenerationCommands.DiffAsync(new("crm", "unused", [], output),
                (_, _, _) => Task.FromResult<IReadOnlyDictionary<string, (string Content, bool IsCustom)>>(
                    new Dictionary<string, (string, bool)>
                    {
                        ["Generated/A.cs"] = (value + "-A", false),
                        ["Generated/B.cs"] = (value + "-B", false),
                    }), plans, default);
            return result.Value ?? throw new InvalidOperationException("Publication regression could not create a plan.");
        }

        Task<ApplyResult> Apply(ChangeSetRef plan, string key) =>
            GenerationCommands.ApplyAsync(plans, plan.ChangeSetId, plan.BaseDigest, key, default);

        async Task Check(string value)
        {
            if (await File.ReadAllTextAsync(Path.Combine(project, "Generated/A.cs")) != value + "-A" ||
                await File.ReadAllTextAsync(Path.Combine(project, "Generated/B.cs")) != value + "-B" ||
                await File.ReadAllTextAsync(custom) != "custom survives")
                throw new InvalidOperationException("Only a complete revision with intact custom source may be visible.");
        }

        try
        {
            var first = await Plan("previous");
            if ((await Apply(first, "initial")).Status != ApplyStatus.Applied)
                throw new InvalidOperationException("Could not publish the initial complete revision.");
            Directory.CreateDirectory(Path.GetDirectoryName(custom)!);
            await File.WriteAllTextAsync(custom, "custom survives");

            var loss = await Plan("missing");
            File.Delete(Path.Combine(loss.StagingDirectory, "Generated/B.cs"));
            var refused = await Apply(loss, "missing");
            if (refused.Status != ApplyStatus.Conflict || refused.Conflicts.Single().Code != "STAGED_FILE_DRIFT")
                throw new InvalidOperationException("Missing staged B.cs must stop publication before A.cs changes.");
            await Check("previous");

            var changed = await Plan("tampered");
            await File.AppendAllTextAsync(Path.Combine(changed.StagingDirectory, "Generated/B.cs"), "modified");
            if ((await Apply(changed, "tampered")).Conflicts.Single().Code != "STAGED_FILE_DRIFT")
                throw new InvalidOperationException("Changed staged bytes must not be published.");
            await Check("previous");

            var next = await Plan("next");
            var nextResult = await Apply(next, "next");
            if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux())
            {
                if (nextResult.Conflicts.Single().Code != "ATOMIC_PUBLISH_UNAVAILABLE")
                    throw new InvalidOperationException("A platform without exchange must fail closed.");
                await Check("previous");
                return;
            }
            if (nextResult.Status != ApplyStatus.Applied || (await Apply(next, "next")).Status != ApplyStatus.AlreadyApplied)
                throw new InvalidOperationException("Complete replacement and idempotent retry must succeed.");
            await Check("next");

            var repeat = await Plan("next");
            if (repeat.BaseDigest != repeat.TargetDigest ||
                repeat.Entries.Any(entry => entry.Action is ChangeAction.Added or ChangeAction.Updated))
                throw new InvalidOperationException("An identical generation must report no writes.");
            var conflict = await Apply(repeat, "next");
            if (conflict.Conflicts.Single().Code != "IDEMPOTENCY_CONFLICT")
                throw new InvalidOperationException("A prior key must not acknowledge a different change set.");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
