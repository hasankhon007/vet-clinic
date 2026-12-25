using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

public sealed class UpdateMedicationHandler(IMedicationStore medications)
{
    public async Task<MedicationDetails> HandleAsync(
        Guid medicationId, MedicationFields input, CancellationToken cancellationToken)
    {
        var medication = await medications.FindAsync(medicationId, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");

        var fields = CatalogInput.Check(input);
        if (await medications.IsSkuInUseAsync(fields.Sku, medicationId, cancellationToken))
        {
            throw new ConflictException("This SKU belongs to another medication.");
        }

        medication.Update(
            fields.Sku, fields.Name, fields.DosageForm, fields.PurchasePrice, fields.SalePrice);
        await medications.SaveChangesAsync(cancellationToken);

        return await medications.FindDetailsAsync(medicationId, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");
    }
}
