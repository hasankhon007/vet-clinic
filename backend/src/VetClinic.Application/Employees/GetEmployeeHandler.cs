using VetClinic.Application.Errors;

namespace VetClinic.Application.Employees;

public sealed class GetEmployeeHandler(IEmployeeStore employees)
{
    public async Task<EmployeeDetails> HandleAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await employees.FindDetailsAsync(employeeId, cancellationToken)
            ?? throw new NotFoundException("The employee does not exist.");
}
