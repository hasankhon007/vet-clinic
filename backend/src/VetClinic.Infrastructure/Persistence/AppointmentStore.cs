using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class AppointmentStore(AppDbContext dbContext) : IAppointmentStore
{
    public Task<AppointmentDetails?> FindDetailsAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        (from appointment in dbContext.Appointments.AsNoTracking()
         join pet in dbContext.Pets on appointment.PetId equals pet.Id
         join veterinarian in dbContext.Employees on appointment.VeterinarianId equals veterinarian.Id
         join administrator in dbContext.Employees on appointment.AdministratorId equals administrator.Id
         where appointment.Id == appointmentId
         select new AppointmentDetails(
             appointment.Id,
             pet.Id,
             pet.Name,
             veterinarian.Id,
             veterinarian.FullName,
             administrator.Id,
             administrator.FullName,
             appointment.StartTime,
             appointment.DurationMinutes,
             appointment.EndTime,
             appointment.Complaint,
             appointment.Status))
        .SingleOrDefaultAsync(cancellationToken);

    // The query is not composed further, so that PostgreSQL gets the lock clause at its end.
    public async Task<Appointment?> LockAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        (await dbContext.Appointments
            .FromSql($"""SELECT * FROM "Appointments" WHERE "Id" = {appointmentId} FOR UPDATE""")
            .ToListAsync(cancellationToken))
        .SingleOrDefault();

    public Task AddAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        dbContext.Appointments.Add(appointment);
        return SaveChangesAsync(cancellationToken);
    }

    // BR-4: the database alone decides about overlaps, so simultaneous requests get the same answer as single ones.
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: AppointmentConfiguration.NoOverlapConstraint,
        })
        {
            throw new ConflictException("The veterinarian has another appointment at this time.");
        }
    }
}
