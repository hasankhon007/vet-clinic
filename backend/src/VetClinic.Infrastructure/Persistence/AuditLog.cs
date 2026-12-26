using Microsoft.EntityFrameworkCore;
using VetClinic.Application.Audit;
using VetClinic.Domain.Audit;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class AuditLog(AppDbContext dbContext) : IAuditLog
{
    public void Add(AuditEntry entry) => dbContext.AuditEntries.Add(entry);

    public async Task<IReadOnlyList<AuditEntryDetails>> ListAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await (from entry in dbContext.AuditEntries.AsNoTracking()
               where entry.AppointmentId == appointmentId
               join user in dbContext.Users on entry.UserId equals user.Id
               join employee in dbContext.Employees on user.Id equals employee.UserId into employees
               from employee in employees.DefaultIfEmpty()
               orderby entry.Id
               select new AuditEntryDetails(
                   entry.Id,
                   entry.UserId,
                   employee == null ? user.Email : employee.FullName,
                   entry.Time,
                   entry.Action,
                   entry.OldValue,
                   entry.NewValue,
                   entry.Reason))
            .ToListAsync(cancellationToken);
}
