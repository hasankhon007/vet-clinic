using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Employees;

/// <summary>
/// Deactivates an employee, unless they are a veterinarian with an open appointment or the last active
/// administrator (BR-20).
/// </summary>
public sealed class DeactivateEmployeeHandler(
    IEmployeeStore employees,
    IAppointmentStore appointments,
    ITransactionRunner transactions)
{
    public async Task<EmployeeDetails> HandleAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(() => DeactivateAsync(employeeId, cancellationToken), cancellationToken);

        return await employees.FindDetailsAsync(employeeId, cancellationToken)
            ?? throw new NotFoundException("The employee does not exist.");
    }

    private async Task DeactivateAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        // Read without a lock, only for the role, which never changes (A2).
        var details = await employees.FindDetailsAsync(employeeId, cancellationToken)
            ?? throw new NotFoundException("The employee does not exist.");

        // An administrator is locked together with all other active ones, in one statement, so that two deactivations
        // cannot each count the other one as remaining. The lock on a veterinarian keeps new appointments out.
        var locked = details.Role == Role.Administrator
            ? await employees.LockActiveAdministratorsAsync(cancellationToken)
            : await employees.LockAsync([employeeId], cancellationToken);
        var employee = locked.SingleOrDefault(candidate => candidate.Id == employeeId);
        if (employee is not { IsActive: true })
        {
            throw new ConflictException("The employee is already deactivated.");
        }

        if (employee.Role == Role.Administrator && locked.Count == 1)
        {
            throw new ConflictException("The last active administrator cannot be deactivated.");
        }

        if (employee.Role == Role.Veterinarian
            && await appointments.AnyOpenOfVeterinarianAsync(employeeId, cancellationToken))
        {
            throw new ConflictException(
                "The veterinarian has an appointment that is not closed or cancelled, and cannot be deactivated.");
        }

        employee.Deactivate();
        await employees.SaveChangesAsync(cancellationToken);
    }
}
