using VetClinic.Application.Errors;
using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

public sealed class CreateMedicationHandler(IMedicationStore medications)
{
    public async Task<MedicationDetails> HandleAsync(MedicationFields input, CancellationToken cancellationToken)
    {
        var fields = CatalogInput.Check(input);
        if (await medications.IsSkuInUseAsync(fields.Sku, exceptMedicationId: null, cancellationToken))
        {
            throw new ConflictException("This SKU belongs to another medication.");
        }

        var medication = new Medication(
            fields.Sku, fields.Name, fields.DosageForm, fields.PurchasePrice, fields.SalePrice);
        await medications.AddAsync(medication, cancellationToken);

        return await medications.FindDetailsAsync(medication.Id, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");
    }
}
