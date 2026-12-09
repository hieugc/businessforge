using BusinessForge.ControlApi.Persistence.Scheduling;
using BusinessForge.ControlApi.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BusinessForge.ControlApi.Composition;

public static class DomainJobComposition
{
    public const string MigrationArgument = "--migrate-domain-jobs";
    public const string MigrationHistory = "__DomainJobMigrations";

    public static void AddDomainJobRuntime(this WebApplicationBuilder builder, bool migrate)
    {
        var enabled = builder.Configuration.GetValue<bool>("DomainJobs:Enabled");
        if (!enabled && !migrate) return;
        var connection = builder.Configuration.GetConnectionString("DomainJobs");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("ConnectionStrings:DomainJobs is required.");
        builder.Services.AddDbContextFactory<DomainJobDbContext>(options =>
            options.UseNpgsql(connection, postgres => postgres.MigrationsHistoryTable(MigrationHistory)));
        if (migrate) return;

        var entries = builder.Configuration.GetSection("DomainJobs:Schedules").Get<DomainScheduleSettings[]>() ?? [];
        var schedules = entries.Select(entry => entry.ToSchedule()).ToArray();
        if (schedules.Length is < 1 or > 128 || schedules.Select(entry => entry.Reference).Distinct().Count() != schedules.Length)
            throw new InvalidOperationException("Configure 1–128 unique recurring domain schedule identities.");
        foreach (var schedule in schedules) _ = schedule.CreateCron();

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IReadOnlyList<RecurringDomainSchedule>>(schedules);
        builder.Services.AddHostedService<DomainScheduleWorker>();
    }

    public static async Task MigrateDomainJobRuntimeAsync(this WebApplication app)
    {
        var factory = app.Services.GetRequiredService<IDbContextFactory<DomainJobDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }
}
