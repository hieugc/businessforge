
using Npgsql;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Testcontainers.PostgreSql;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Database;

[CollectionDefinition("Generated EF PostgreSQL", DisableParallelization = true)]
public sealed class GeneratedEfPostgresCollection
    : ICollectionFixture<GeneratedEfPostgresFixture>
{
}

public sealed class GeneratedEfPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    private string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await CreateTablesAsync(CreateCrm());
        await CreateTablesAsync(CreateHrm());
        await CreateTablesAsync(CreateInventory());
        await CreateTablesAsync(CreateEfConstraints());
    }

    private static async Task CreateTablesAsync(DbContext context)
    {
        await using (context)
        {
            await context
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync();
        }
    }

    public CrmDbContext CreateCrm() =>
        new(new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql(ConnectionString).Options);

    public HrmDbContext CreateHrm() =>
        new(new DbContextOptionsBuilder<HrmDbContext>()
            .UseNpgsql(ConnectionString).Options);

    public InventoryDbContext CreateInventory() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseNpgsql(ConnectionString).Options);

    public EfconstraintsDbContext CreateEfConstraints() =>
        new(new DbContextOptionsBuilder<EfconstraintsDbContext>()
            .UseNpgsql(ConnectionString).Options);

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}

[Collection("Generated EF PostgreSQL")]
public sealed class GeneratedEfConstraintsTests(
    GeneratedEfPostgresFixture fixture)
{
    [Fact]
    public async Task Crm_rejects_orphan_fk_and_sets_nullable_fk_to_null()
    {
        await using (var invalid = fixture.CreateCrm())
        {
            invalid.Set<CrmContact>().Add(new CrmContact
            {
                Id = Guid.NewGuid(),
                Email = "orphan@example.test",
                LeadId = Guid.NewGuid()
            });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => invalid.SaveChangesAsync());
        }

        var leadId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        await using (var db = fixture.CreateCrm())
        {
            db.Set<CrmLead>().Add(new CrmLead
            {
                Id = leadId,
                Name = "Test lead",
                Status = CrmLeadStatus.New,
                Source = CrmLeadSource.Website,
                Amount = 100m
            });

            db.Set<CrmContact>().Add(new CrmContact
            {
                Id = contactId,
                Email = "valid@example.test",
                LeadId = leadId
            });

            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateCrm())
        {
            var lead = await db.Set<CrmLead>()
                .SingleAsync(x => x.Id == leadId);

            db.Remove(lead);
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateCrm())
        {
            var contact = await db.Set<CrmContact>()
                .SingleAsync(x => x.Id == contactId);

            Assert.Null(contact.LeadId);
        }
    }

    [Fact]
    public async Task Crm_rolls_back_prior_writes_when_a_later_save_breaks_the_foreign_key()
    {
        var leadId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        await using (var db = fixture.CreateCrm())
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Add(new CrmLead
            {
                Id = leadId,
                Name = "Must be rolled back",
                Status = CrmLeadStatus.New,
                Source = CrmLeadSource.Website,
                Amount = 100m
            });
            await db.SaveChangesAsync();
            Assert.True(await db.Set<CrmLead>().AnyAsync(lead => lead.Id == leadId));

            db.Add(new CrmContact
            {
                Id = contactId,
                Email = "rollback@example.test",
                LeadId = Guid.NewGuid()
            });
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            var postgres = Assert.IsType<PostgresException>(failure.InnerException);
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
            await transaction.RollbackAsync();
        }

        await using var verify = fixture.CreateCrm();
        Assert.False(await verify.Set<CrmLead>().AnyAsync(lead => lead.Id == leadId));
        Assert.False(await verify.Set<CrmContact>().AnyAsync(contact => contact.Id == contactId));
    }

    [Fact]
    public async Task Unique_email_and_sku_indexes_reject_duplicates()
    {
        await using (var crm = fixture.CreateCrm())
        {
            crm.AddRange(
                new CrmContact
                {
                    Id = Guid.NewGuid(),
                    Email = "duplicate@example.test"
                },
                new CrmContact
                {
                    Id = Guid.NewGuid(),
                    Email = "duplicate@example.test"
                });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => crm.SaveChangesAsync());
        }

        await using (var inventory = fixture.CreateInventory())
        {
            inventory.AddRange(
                new InventoryProduct
                {
                    Id = Guid.NewGuid(),
                    Sku = "SKU-DUPLICATE",
                    Price = 10m
                },
                new InventoryProduct
                {
                    Id = Guid.NewGuid(),
                    Sku = "SKU-DUPLICATE",
                    Price = 20m
                });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => inventory.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Required_foreign_keys_and_restrict_delete_are_enforced()
    {
        await using (var invalid = fixture.CreateHrm())
        {
            invalid.Add(new HrmLeaveRequest
            {
                Id = Guid.NewGuid(),
                EmployeeId = Guid.NewGuid(),
                StartDate = new DateOnly(2026, 1, 1),
                EndDate = new DateOnly(2026, 1, 2),
                Status = HrmLeaveStatus.Draft
            });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => invalid.SaveChangesAsync());
        }

        var employeeId = Guid.NewGuid();

        await using (var db = fixture.CreateHrm())
        {
            db.Add(new HrmEmployee
            {
                Id = employeeId,
                DisplayName = "Test employee",
                IsActive = true
            });

            db.Add(new HrmLeaveRequest
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                StartDate = new DateOnly(2026, 1, 1),
                EndDate = new DateOnly(2026, 1, 2),
                Status = HrmLeaveStatus.Draft
            });

            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateHrm())
        {
            var employee = await db.Set<HrmEmployee>()
                .SingleAsync(x => x.Id == employeeId);

            db.Remove(employee);

            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());
        }

        await using (var invalid = fixture.CreateInventory())
        {
            invalid.Add(new InventoryStockItem
            {
                Id = Guid.NewGuid(),
                ProductId = Guid.NewGuid(),
                Quantity = 1,
                Status = InventoryStockStatus.Available
            });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => invalid.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task One_to_one_foreign_key_rejects_duplicate_dependent()
    {
        var personId = Guid.NewGuid();

        await using (var db = fixture.CreateEfConstraints())
        {
            db.Add(new EfconstraintsPerson
            {
                Id = personId,
                Name = "Test person"
            });

            db.Add(new EfconstraintsPassport
            {
                Id = Guid.NewGuid(),
                PersonId = personId,
                Number = "PASS-001"
            });

            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateEfConstraints())
        {
            db.Add(new EfconstraintsPassport
            {
                Id = Guid.NewGuid(),
                PersonId = personId,
                Number = "PASS-002"
            });

            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Many_to_many_uses_one_composite_join_table()
    {
        var groupId = Guid.NewGuid();
        var memberId = Guid.NewGuid();

        await using var db = fixture.CreateEfConstraints();

        var group = new EfconstraintsGroup
        {
            Id = groupId,
            Name = "Engineering"
        };

        var member = new EfconstraintsMember
        {
            Id = memberId,
            Name = "Member 1"
        };

        group.Members.Add(member);
        db.Add(group);

        await db.SaveChangesAsync();

        var join = Assert.Single(
            db.Model.GetEntityTypes()
                .Where(x => x.GetTableName() == "group_members"));

        Assert.Equal(2, join.FindPrimaryKey()!.Properties.Count);
        Assert.Equal("PK_group_members",
            join.FindPrimaryKey()!.GetName());

        var store = StoreObjectIdentifier.Table(
            join.GetTableName()!,
            join.GetSchema());

        var groupFk = join.GetForeignKeys().Single(
            x => x.PrincipalEntityType.ClrType ==
                 typeof(EfconstraintsGroup)).Properties.Single();

        var memberFk = join.GetForeignKeys().Single(
            x => x.PrincipalEntityType.ClrType ==
                 typeof(EfconstraintsMember)).Properties.Single();

        var groupColumn = groupFk.GetColumnName(store)!;
        var memberColumn = memberFk.GetColumnName(store)!;

        await db.Database.OpenConnectionAsync();

        await using var command =
            db.Database.GetDbConnection().CreateCommand();

        command.CommandText =
            $"INSERT INTO \"group_members\" " +
            $"(\"{groupColumn}\", \"{memberColumn}\") " +
            "VALUES (@groupId, @memberId)";

        var groupParameter = command.CreateParameter();
        groupParameter.ParameterName = "groupId";
        groupParameter.Value = groupId;
        command.Parameters.Add(groupParameter);

        var memberParameter = command.CreateParameter();
        memberParameter.ParameterName = "memberId";
        memberParameter.Value = memberId;
        command.Parameters.Add(memberParameter);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            async () => await command.ExecuteNonQueryAsync()
        );

        Assert.Equal("23505", exception.SqlState);
    }

    [Fact]
    public void Generated_models_have_stable_database_metadata()
    {
        using var db = fixture.CreateCrm();

        var lead = db.Model.FindEntityType(typeof(CrmLead))!;
        var contact = db.Model.FindEntityType(typeof(CrmContact))!;

        Assert.Equal("PK_Lead", lead.FindPrimaryKey()!.GetName());

        var amount = lead.FindProperty(nameof(CrmLead.Amount))!;

        Assert.Equal(18, amount.GetPrecision());
        Assert.Equal(2, amount.GetScale());

        Assert.True(
            contact.FindProperty(nameof(CrmContact.LeadId))!.IsNullable);

        var fk = contact.GetForeignKeys().Single();

        Assert.Equal("FK_Contact_Lead_LeadId", fk.GetConstraintName());
        Assert.Equal(DeleteBehavior.SetNull, fk.DeleteBehavior);

        var emailIndex = contact.GetIndexes().Single(
            x => x.Properties.Single().Name == nameof(CrmContact.Email));

        Assert.True(emailIndex.IsUnique);
        Assert.Equal("UX_Contact_Email", emailIndex.GetDatabaseName());
    }
}
