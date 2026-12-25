using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

public sealed class GetMedicationHandler(IMedicationStore medications)
{
    public async Task<MedicationDetails> HandleAsync(Guid medicationId, CancellationToken cancellationToken) =>
        await medications.FindDetailsAsync(medicationId, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");
}
