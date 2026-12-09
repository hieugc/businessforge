#nullable enable
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace App.Infrastructure.Seeding;

public sealed record SeedApplyResult(
    string Profile,
    int Inserted,
    int Updated,
    int Skipped,
    int TotalRows);

/// <summary>
/// Explicit, opt-in fixture runner. It never migrates the database and never runs at web startup.
/// Every selected profile is applied in one transaction; a failed row rolls back the whole profile.
/// </summary>
public static class SeedFixtureApplier
{
    private const string ResourceName = "App.Infrastructure.SeedFixtures.seed-fixtures.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    public static async Task<SeedApplyResult> ApplyAsync(
        DbContext db,
        string profile,
        CancellationToken cancellationToken)
    {
        if (profile is not ("reference" or "demo" or "test"))
            throw new ArgumentException("Seed profile must be reference, demo or test", nameof(profile));

        using var document = LoadFixtures();
        var root = document.RootElement;
        if (!root.TryGetProperty("profiles", out var profiles) ||
            !profiles.TryGetProperty(profile, out var selected))
            throw new InvalidOperationException($"Seed profile '{profile}' is not present in the fixture artifact");

        var totalRows = selected.GetProperty("rowCount").GetInt32();
        if (totalRows == 0)
            return new SeedApplyResult(profile, 0, 0, 0, 0);

        var inserted = 0;
        var updated = 0;
        var skipped = 0;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var batch in selected.GetProperty("batches").EnumerateArray())
            {
                foreach (var row in batch.GetProperty("rows").EnumerateArray())
                {
                    var entityName = row.GetProperty("entityName").GetString()
                        ?? throw new InvalidOperationException("Fixture entityName is missing");
                    var stableKey = row.GetProperty("stableKey").GetString() ?? "unknown";
                    var entityType = db.Model.GetEntityTypes().SingleOrDefault(type =>
                        string.Equals(type.GetTableName(), entityName, StringComparison.Ordinal));
                    if (entityType is null)
                        throw new InvalidOperationException($"No EF entity maps to fixture entity '{entityName}'");

                    var primaryKey = entityType.FindPrimaryKey();
                    if (primaryKey is null || primaryKey.Properties.Count != 1)
                        throw new InvalidOperationException($"Fixture entity '{entityName}' must have one primary-key property");

                    var fields = row.GetProperty("fields");
                    var keyProperty = primaryKey.Properties[0];
                    if (!fields.TryGetProperty(keyProperty.Name, out var keyJson) || keyJson.ValueKind == JsonValueKind.Null)
                        throw new InvalidOperationException($"Fixture '{stableKey}' has no primary key value");
                    var keyValue = ConvertValue(keyJson, keyProperty);
                    var entity = await db.FindAsync(entityType.ClrType, new object?[] { keyValue }, cancellationToken);

                    if (entity is null)
                    {
                        entity = Activator.CreateInstance(entityType.ClrType)
                            ?? throw new InvalidOperationException($"Cannot construct EF entity '{entityName}'");
                        ApplyOwnedFields(db.Entry(entity), entityType, fields, stableKey);
                        db.Add(entity);
                        inserted++;
                    }
                    else
                    {
                        var changed = ApplyOwnedFields(db.Entry(entity), entityType, fields, stableKey);
                        if (changed) updated++;
                        else skipped++;
                    }
                }

                // Save each topologically ordered entity batch so FK failures are attributed to that batch.
                // The surrounding transaction still makes the complete profile atomic.
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new SeedApplyResult(profile, inserted, updated, skipped, inserted + updated + skipped);
        }
        catch (Exception error)
        {
            Exception? rollbackError = null;
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackFailure)
            {
                rollbackError = rollbackFailure;
            }
            finally
            {
                db.ChangeTracker.Clear();
            }

            if (rollbackError is not null)
                throw new AggregateException(
                    $"Seed profile '{profile}' failed and rollback also reported an error.",
                    error,
                    rollbackError);

            throw new InvalidOperationException(
                $"Seed profile '{profile}' failed. All changes in this profile were rolled back.", error);
        }
    }

    private static bool ApplyOwnedFields(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
        IEntityType entityType,
        JsonElement fields,
        string stableKey)
    {
        if (fields.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"Fixture '{stableKey}' fields must be an object");

        var changed = false;
        foreach (var supplied in fields.EnumerateObject())
        {
            var property = entityType.FindProperty(supplied.Name)
                ?? throw new InvalidOperationException($"Fixture '{stableKey}' contains unknown field '{supplied.Name}'");
            if (property.IsShadowProperty())
                throw new InvalidOperationException($"Fixture '{stableKey}' cannot write shadow property '{supplied.Name}'");

            var value = ConvertValue(supplied.Value, property);
            var tracked = entry.Property(supplied.Name);
            if (!Equals(tracked.CurrentValue, value))
            {
                tracked.CurrentValue = value;
                changed = true;
            }
        }

        return changed;
    }

    private static object? ConvertValue(JsonElement value, IProperty property)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return null;

        var converter = property.GetTypeMapping().Converter;
        var providerType = converter?.ProviderClrType ?? property.ClrType;
        var providerValue = JsonSerializer.Deserialize(value.GetRawText(), providerType, JsonOptions);
        return converter is null ? providerValue : converter.ConvertFromProvider(providerValue);
    }

    private static JsonDocument LoadFixtures()
    {
        var assembly = typeof(SeedFixtureApplier).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded seed fixture resource '{ResourceName}' was not found");
        return JsonDocument.Parse(stream);
    }
}
