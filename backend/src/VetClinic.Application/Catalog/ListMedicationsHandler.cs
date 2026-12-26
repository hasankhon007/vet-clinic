namespace VetClinic.Application.Catalog;

public sealed class ListMedicationsHandler(IMedicationStore medications)
{
    public Task<IReadOnlyList<MedicationDetails>> HandleAsync(bool? isActive, CancellationToken cancellationToken) =>
        medications.ListAsync(isActive, cancellationToken);
}
