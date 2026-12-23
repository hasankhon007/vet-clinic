namespace VetClinic.Application.Employees;

public sealed class ListEmployeesHandler(IEmployeeStore employees)
{
    public Task<IReadOnlyList<EmployeeDetails>> HandleAsync(CancellationToken cancellationToken) =>
        employees.ListAsync(cancellationToken);
}
