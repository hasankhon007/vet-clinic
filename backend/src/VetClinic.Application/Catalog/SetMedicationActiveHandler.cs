using VetClinic.Application.Errors;

namespace VetClinic.Application.Catalog;

/// <summary>Activates or deactivates a medication (BR-17). Asking for the state it already has changes nothing.</summary>
public sealed class SetMedicationActiveHandler(IMedicationStore medications)
{
    public async Task<MedicationDetails> HandleAsync(Guid medicationId, bool isActive, CancellationToken cancellationToken)
    {
        var medication = await medications.FindAsync(medicationId, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");

        if (isActive)
        {
            medication.Activate();
        }
        else
        {
            medication.Deactivate();
        }

        await medications.SaveChangesAsync(cancellationToken);

        return await medications.FindDetailsAsync(medicationId, cancellationToken)
            ?? throw new NotFoundException("The medication does not exist.");
    }
}
