using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using VetClinic.Infrastructure.Persistence;

namespace VetClinic.IntegrationTests;

/// <summary>The migration that copies medication data to prescriptions, on a database that already has some.</summary>
public class PrescriptionMedicationMigrationTests(ApiFixture api)
{
    // BR-22
    [Fact]
    public async Task Existing_prescriptions_get_the_name_and_dosage_form_of_their_medication()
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
            await dbContext.GetService<IMigrator>().MigrateAsync("AddPrescriptions", cancellationToken);
            // Replica mode skips the foreign keys, so that the prescriptions need no appointment.
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                SET session_replication_role = replica;

                INSERT INTO "Medications" ("Id", "Sku", "Name", "DosageForm", "PurchasePrice", "SalePrice", "IsActive")
                VALUES
                    ('00000000-0000-0000-0000-000000000001', 'AMX', 'Amoxicillin', 'Tablet', 1, 2, true),
                    ('00000000-0000-0000-0000-000000000002', 'MLX', 'Meloxicam', 'Syrup', 1, 2, false);

                INSERT INTO "Prescriptions"
                    ("Id", "AppointmentId", "MedicationId", "Dosage", "Frequency", "DurationDays")
                VALUES
                    (gen_random_uuid(), gen_random_uuid(), '00000000-0000-0000-0000-000000000001', '1', 'daily', 1),
                    (gen_random_uuid(), gen_random_uuid(), '00000000-0000-0000-0000-000000000002', '2', 'daily', 2);

                SET session_replication_role = DEFAULT;
                """,
                cancellationToken);

            await dbContext.Database.MigrateAsync(cancellationToken);

            var copies = await dbContext.Prescriptions.OrderBy(prescription => prescription.DurationDays)
                .Select(prescription => new { prescription.MedicationName, prescription.DosageForm })
                .ToListAsync(cancellationToken);
            Assert.Equal(
                [("Amoxicillin", "Tablet"), ("Meloxicam", "Syrup")],
                copies.Select(copy => (copy.MedicationName, copy.DosageForm)));
        }
        finally
        {
            await dbContext.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
