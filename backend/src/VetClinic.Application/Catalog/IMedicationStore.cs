using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

/// <summary>Reads and stores medications. Implemented in Infrastructure.</summary>
public interface IMedicationStore
{
    /// <summary>All medications by name, or only those with the given active flag.</summary>
    Task<IReadOnlyList<MedicationDetails>> ListAsync(bool? isActive, CancellationToken cancellationToken);

    Task<MedicationDetails?> FindDetailsAsync(Guid medicationId, CancellationToken cancellationToken);

    /// <summary>The medication to change. <see cref="SaveChangesAsync"/> stores the changes.</summary>
    Task<Medication?> FindAsync(Guid medicationId, CancellationToken cancellationToken);

    /// <summary>Whether a medication other than the excepted one, active or not, has this SKU (A12).</summary>
    Task<bool> IsSkuInUseAsync(string sku, Guid? exceptMedicationId, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another medication has the SKU.</exception>
    Task AddAsync(Medication medication, CancellationToken cancellationToken);

    /// <exception cref="Errors.ConflictException">Another medication has the SKU.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
