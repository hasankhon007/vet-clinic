using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Clinic;
using VetClinic.Domain.Owners;
using VetClinic.Domain.Pets;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Seeding;

/// <summary>
/// Creates the missing <see cref="DevelopmentRecords"/>, after the accounts. Existing data is not changed. The
/// appointment goes through the same Domain methods and leaves the same audit entries as one made through the API.
/// </summary>
internal sealed class DevelopmentRecordSeeder(AppDbContext dbContext, ClinicTimeZone clinic)
{
    private const string OtherOwnerPhone = "+998900000002";
    private const string ServiceCode = "SEED-EXAM";
    private const string MedicationSku = "SEED-AMOX";

    // A fixed date before the application existed, so that no booked appointment can overlap it (BR-4).
    private static readonly DateOnly VisitDate = new(2026, 1, 15);

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await SeedPetWithVisitAsync(cancellationToken);
        await SeedOtherOwnerAsync(cancellationToken);
    }

    private async Task SeedPetWithVisitAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Pets.AnyAsync(pet => pet.Id == DevelopmentRecords.PetId, cancellationToken))
        {
            return;
        }

        var owner = await (
            from record in dbContext.Owners
            join user in dbContext.Users on record.UserId equals (Guid?)user.Id
            where user.Email == DevelopmentAccounts.PetOwnerEmail && record.DeletedAt == null
            select record).SingleOrDefaultAsync(cancellationToken);
        if (owner is null)
        {
            return;
        }

        var (administratorId, administratorUserId) =
            await EmployeeAsync(DevelopmentAccounts.AdministratorEmail, cancellationToken);
        var (veterinarianId, veterinarianUserId) =
            await EmployeeAsync(DevelopmentAccounts.VeterinarianEmail, cancellationToken);

        var service = await dbContext.Services.SingleOrDefaultAsync(
            item => item.Code == ServiceCode, cancellationToken);
        if (service is null)
        {
            service = new Service(ServiceCode, "Seeded examination", ServiceCategory.Examination, 30, 150m);
            dbContext.Services.Add(service);
        }

        var medication = await dbContext.Medications.SingleOrDefaultAsync(
            item => item.Sku == MedicationSku, cancellationToken);
        if (medication is null)
        {
            medication = new Medication(MedicationSku, "Seeded amoxicillin", "Tablet", 1m, 2m);
            dbContext.Medications.Add(medication);
        }

        // Someone entered these codes and deactivated the items, which then cannot be added (BR-17).
        if (!service.IsActive || !medication.IsActive)
        {
            return;
        }

        var pet = new Pet(
            owner.Id, "Seeded Dog", Species.Dog, "Labrador", Sex.Female, new DateOnly(2022, 3, 1), "Black",
            today: VisitDate);
        SetId(pet, record => record.Id, DevelopmentRecords.PetId);
        dbContext.Pets.Add(pet);

        var start = clinic.StartOfDay(VisitDate).AddHours(10);
        var appointment = new Appointment(
            pet.Id, veterinarianId, administratorId, start, Appointment.DefaultDurationMinutes, "Seeded check-up",
            now: start);
        SetId(appointment, record => record.Id, DevelopmentRecords.AppointmentId);
        dbContext.Appointments.Add(appointment);
        Record(appointment, administratorUserId, start, AuditAction.Booked, null, appointment.Status.ToString());

        var administrator = new TransitionActor(Role.Administrator, administratorId);
        var veterinarian = new TransitionActor(Role.Veterinarian, veterinarianId);
        var noFacts = new TransitionFacts(Diagnosis: null, LineItemCount: 0, PrescriptionCount: 0, Balance: 0m);
        Move(appointment, AppointmentStatus.CheckedIn, administrator, administratorUserId, start, noFacts);
        Move(appointment, AppointmentStatus.InProgress, veterinarian, veterinarianUserId, start, noFacts);

        appointment.UpdateMedicalRecord(veterinarian, 24.5m, "Eats and drinks well.", "No findings.", "Healthy");
        var item = appointment.AddLineItem(veterinarian, service, 1m);
        dbContext.LineItems.Add(item);
        Record(
            appointment, veterinarianUserId, start, AuditAction.LineItemAdded, null,
            FormattableString.Invariant($"{item.Name}: {item.Quantity:0.##} x {item.UnitPrice:0.00}"));
        dbContext.Prescriptions.Add(
            appointment.AddPrescription(veterinarian, medication, "1 tablet", "Twice a day", 5));

        var total = LineItem.AmountOf(item.Quantity, item.UnitPrice);
        var facts = new TransitionFacts(appointment.Diagnosis, LineItemCount: 1, PrescriptionCount: 1, Balance: total);
        var end = appointment.EndTime;
        Move(appointment, AppointmentStatus.Ready, veterinarian, veterinarianUserId, end, facts);

        dbContext.Payments.Add(appointment.RecordPayment(total, total, end, administratorId));
        Record(
            appointment, administratorUserId, end, AuditAction.PaymentRecorded,
            FormattableString.Invariant($"Balance {total:0.00}"),
            FormattableString.Invariant($"Paid {total:0.00}, balance {0m:0.00}"));

        facts = facts with { Balance = 0m };
        Move(appointment, AppointmentStatus.Paid, administrator, administratorUserId, end, facts);
        Move(appointment, AppointmentStatus.Closed, administrator, administratorUserId, end, facts);

        // One save, so that the pet, its appointment and everything on it exist together or not at all.
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedOtherOwnerAsync(CancellationToken cancellationToken)
    {
        // An owner entered by hand with the seeded number is left alone.
        if (await dbContext.Owners.AnyAsync(
            owner => owner.Id == DevelopmentRecords.OtherOwnerId
                || (owner.Phone == OtherOwnerPhone && owner.DeletedAt == null),
            cancellationToken))
        {
            return;
        }

        var owner = new Owner("Seeded Second Owner", OtherOwnerPhone);
        SetId(owner, record => record.Id, DevelopmentRecords.OtherOwnerId);
        var pet = new Pet(
            owner.Id, "Seeded Cat", Species.Cat, "Siamese", Sex.Male, new DateOnly(2021, 7, 1), "Cream",
            today: VisitDate);
        SetId(pet, record => record.Id, DevelopmentRecords.OtherPetId);
        dbContext.Owners.Add(owner);
        dbContext.Pets.Add(pet);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Guid EmployeeId, Guid UserId)> EmployeeAsync(string email, CancellationToken cancellationToken)
    {
        var ids = await (
            from employee in dbContext.Employees
            join user in dbContext.Users on employee.UserId equals user.Id
            where user.Email == email
            select new { EmployeeId = employee.Id, UserId = user.Id }).SingleAsync(cancellationToken);
        return (ids.EmployeeId, ids.UserId);
    }

    // Set before the entity is tracked and before anything refers to it.
    private void SetId<TEntity>(TEntity entity, Expression<Func<TEntity, Guid>> property, Guid id)
        where TEntity : class => dbContext.Entry(entity).Property(property).CurrentValue = id;

    private void Move(
        Appointment appointment,
        AppointmentStatus to,
        TransitionActor actor,
        Guid userId,
        DateTimeOffset time,
        TransitionFacts facts)
    {
        var from = appointment.Status;
        var result = appointment.ChangeStatus(to, actor, reason: null, facts);
        if (result.Outcome != TransitionOutcome.Allowed)
        {
            throw new InvalidOperationException($"The seeded appointment cannot move from {from} to {to}.");
        }

        Record(appointment, userId, time, AuditAction.StatusChanged, from.ToString(), to.ToString());
    }

    private void Record(
        Appointment appointment,
        Guid userId,
        DateTimeOffset time,
        AuditAction action,
        string? oldValue,
        string? newValue) =>
        dbContext.Set<AuditEntry>().Add(new AuditEntry(appointment.Id, userId, time, action, oldValue, newValue));
}
