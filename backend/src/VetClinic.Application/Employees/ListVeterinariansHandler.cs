namespace VetClinic.Application.Employees;

public sealed class ListVeterinariansHandler(IEmployeeStore employees)
{
    public Task<IReadOnlyList<VeterinarianSummary>> HandleAsync(CancellationToken cancellationToken) =>
        employees.ListVeterinariansAsync(cancellationToken);
}
