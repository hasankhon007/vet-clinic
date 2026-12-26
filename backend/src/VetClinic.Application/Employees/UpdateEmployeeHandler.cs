using VetClinic.Application.Errors;

namespace VetClinic.Application.Employees;

/// <summary>Changes the full name and specialization. Nothing else of an employee can be edited (A17).</summary>
public sealed class UpdateEmployeeHandler(IEmployeeStore employees)
{
    public async Task<EmployeeDetails> HandleAsync(
        Guid employeeId, string? fullName, string? specialization, CancellationToken cancellationToken)
    {
        var employee = await employees.FindAsync(employeeId, cancellationToken)
            ?? throw new NotFoundException("The employee does not exist.");

        var errors = new Dictionary<string, string[]>();
        EmployeeInput.CheckFullName(fullName, errors);
        EmployeeInput.CheckSpecialization(specialization, employee.Role, errors);
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // No error means that the full name is present.
        employee.Update(fullName!, specialization);
        await employees.SaveChangesAsync(cancellationToken);

        return await employees.FindDetailsAsync(employeeId, cancellationToken)
            ?? throw new NotFoundException("The employee does not exist.");
    }
}
