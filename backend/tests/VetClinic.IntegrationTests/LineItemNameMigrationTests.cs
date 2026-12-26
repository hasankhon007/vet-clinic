using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using VetClinic.Infrastructure.Persistence;

namespace VetClinic.IntegrationTests;

/// <summary>The migration that copies names to line items, on a database of its own that already has items.</summary>
public class LineItemNameMigrationTests(ApiFixture api)
{
    // BR-9
    [Fact]
    public async Task Existing_items_get_the_name_of_their_service_or_medication()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = new NpgsqlConnectionStringBuilder(api.ConnectionString)
        {
            Database = $"migration_{Guid.NewGuid():N}",
        }.ConnectionString;
        await using var dbContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
        try
        {
            await dbContext.GetService<IMigrator>().MigrateAsync("AddLineItems", cancellationToken);
            // Replica mode skips the foreign keys, so that the items need no appointment or performer.
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                SET session_replication_role = replica;

                INSERT INTO "Services" ("Id", "Code", "Name", "Category", "DurationMinutes", "Price", "IsActive")
                VALUES ('00000000-0000-0000-0000-000000000001', 'EXAM', 'Examination', 'Examination', 30, 10, false);

                INSERT INTO "Medications" ("Id", "Sku", "Name", "DosageForm", "PurchasePrice", "SalePrice", "IsActive")
                VALUES ('00000000-0000-0000-0000-000000000002', 'AMX', 'Amoxicillin', 'Tablet', 1, 2, true);

                INSERT INTO "LineItems"
                    ("Id", "AppointmentId", "ServiceId", "MedicationId", "Quantity", "UnitPrice", "PerformerId")
                VALUES
                    (gen_random_uuid(), gen_random_uuid(), '00000000-0000-0000-0000-000000000001', NULL, 1, 10, gen_random_uuid()),
                    (gen_random_uuid(), gen_random_uuid(), NULL, '00000000-0000-0000-0000-000000000002', 1, 2, gen_random_uuid());

                SET session_replication_role = DEFAULT;
                """,
                cancellationToken);

            await dbContext.Database.MigrateAsync(cancellationToken);

            var names = await dbContext.LineItems.OrderBy(item => item.UnitPrice)
                .Select(item => item.Name)
                .ToListAsync(cancellationToken);
            Assert.Equal(["Amoxicillin", "Examination"], names);
        }
        finally
        {
            await dbContext.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
