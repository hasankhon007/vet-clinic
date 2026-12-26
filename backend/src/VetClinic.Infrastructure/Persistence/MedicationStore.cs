using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Catalog;
using VetClinic.Application.Errors;
using VetClinic.Domain.Catalog;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class MedicationStore(AppDbContext dbContext) : IMedicationStore
{
    public async Task<IReadOnlyList<MedicationDetails>> ListAsync(bool? isActive, CancellationToken cancellationToken) =>
        await Details(dbContext.Medications
                .Where(medication => isActive == null || medication.IsActive == isActive)
                .OrderBy(medication => medication.Name)
                .ThenBy(medication => medication.Id))
            .ToListAsync(cancellationToken);

    public Task<MedicationDetails?> FindDetailsAsync(Guid medicationId, CancellationToken cancellationToken) =>
        Details(dbContext.Medications.Where(medication => medication.Id == medicationId)).SingleOrDefaultAsync(cancellationToken);

    public Task<Medication?> FindAsync(Guid medicationId, CancellationToken cancellationToken) =>
        dbContext.Medications.SingleOrDefaultAsync(medication => medication.Id == medicationId, cancellationToken);

    public Task<bool> IsSkuInUseAsync(string sku, Guid? exceptMedicationId, CancellationToken cancellationToken) =>
        dbContext.Medications.AnyAsync(
            medication => medication.Sku == sku && medication.Id != exceptMedicationId, cancellationToken);

    public Task AddAsync(Medication medication, CancellationToken cancellationToken)
    {
        dbContext.Medications.Add(medication);
        return SaveChangesAsync(cancellationToken);
    }

    // The check before saving can be passed by two requests at once, so the database has the last word.
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: MedicationConfiguration.UniqueSkuIndex,
        })
        {
            throw new ConflictException("This SKU belongs to another medication.");
        }
    }

    private static IQueryable<MedicationDetails> Details(IQueryable<Medication> medications) =>
        medications.AsNoTracking().Select(medication => new MedicationDetails(
            medication.Id,
            medication.Sku,
            medication.Name,
            medication.DosageForm,
            medication.PurchasePrice,
            medication.SalePrice,
            medication.IsActive));
}
