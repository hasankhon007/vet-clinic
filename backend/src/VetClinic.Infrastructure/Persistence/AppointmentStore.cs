using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;
using VetClinic.Application.Pets;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Infrastructure.Persistence.Configurations;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class AppointmentStore(AppDbContext dbContext) : IAppointmentStore
{
    public async Task<AppointmentDetails?> FindDetailsAsync(Guid appointmentId, CancellationToken cancellationToken)
    {
        var appointment = await Details(dbContext.Appointments.Where(appointment => appointment.Id == appointmentId))
            .SingleOrDefaultAsync(cancellationToken);
        return appointment is null
            ? null
            : appointment with
            {
                LineItems = await LineItemsAsync(appointmentId, cancellationToken),
                Prescriptions = await PrescriptionsAsync(appointmentId, cancellationToken),
                Payments = await PaymentsAsync(appointmentId, cancellationToken),
            };
    }

    public async Task<AppointmentPage> ListAsync(
        AppointmentFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        IQueryable<Appointment> appointments = dbContext.Appointments;
        if (filter.Status is { } status)
        {
            appointments = appointments.Where(appointment => appointment.Status == status);
        }

        if (filter.StartsFrom is { } from)
        {
            appointments = appointments.Where(appointment => appointment.StartTime >= from);
        }

        if (filter.StartsBefore is { } before)
        {
            appointments = appointments.Where(appointment => appointment.StartTime < before);
        }

        if (filter.VeterinarianId is { } veterinarianId)
        {
            appointments = appointments.Where(appointment => appointment.VeterinarianId == veterinarianId);
        }

        if (filter.PetId is { } petId)
        {
            appointments = appointments.Where(appointment => appointment.PetId == petId);
        }

        if (filter.OwnerId is { } ownerId)
        {
            appointments = OfOwner(appointments, ownerId);
        }

        var totalCount = await appointments.CountAsync(cancellationToken);
        // Long, because a high page number would overflow. A page after the last one is empty.
        var skipped = (page - 1L) * pageSize;
        IReadOnlyList<AppointmentSummary> items = skipped < totalCount
            ? await Summaries(appointments).Skip((int)skipped).Take(pageSize).ToListAsync(cancellationToken)
            : [];

        return new AppointmentPage(items, page, pageSize, totalCount);
    }

    public Task<bool> IsOfOwnerAsync(Guid appointmentId, Guid ownerId, CancellationToken cancellationToken) =>
        OfOwner(dbContext.Appointments.Where(appointment => appointment.Id == appointmentId), ownerId)
            .AnyAsync(cancellationToken);

    // A14: the appointments of a deleted pet are left out, and with them its prescriptions and payments.
    private IQueryable<Appointment> OfOwner(IQueryable<Appointment> appointments, Guid ownerId) =>
        appointments.Where(appointment => dbContext.Pets.Any(
            pet => pet.Id == appointment.PetId && pet.OwnerId == ownerId && pet.DeletedAt == null));

    public async Task<PetHistory> GetPetHistoryAsync(Guid petId, CancellationToken cancellationToken)
    {
        var visits = await (
            from appointment in dbContext.Appointments.AsNoTracking()
            where appointment.PetId == petId
            join veterinarian in dbContext.Employees on appointment.VeterinarianId equals veterinarian.Id
            orderby appointment.StartTime descending, appointment.Id descending
            select new
            {
                appointment.Id,
                appointment.StartTime,
                appointment.VeterinarianId,
                VeterinarianName = veterinarian.FullName,
                appointment.Status,
                appointment.Diagnosis,
                appointment.Weight,
            }).ToListAsync(cancellationToken);

        var counted = visits.Where(visit => Appointment.CountsForPetCard(visit.Status)).ToList();
        var countedIds = counted.Select(visit => visit.Id).ToArray();
        // The category is that of the service now. The name is that of the item (BR-9).
        var vaccinations = await (
            from item in dbContext.LineItems.AsNoTracking()
            where countedIds.Contains(item.AppointmentId)
            join service in dbContext.Services on item.ServiceId equals (Guid?)service.Id
            where service.Category == ServiceCategory.Vaccination
            join appointment in dbContext.Appointments on item.AppointmentId equals appointment.Id
            orderby appointment.StartTime descending, appointment.Id descending, item.Id
            select new PetHistoryVaccination(
                item.Id, appointment.Id, appointment.StartTime, item.Name, item.Quantity))
            .ToListAsync(cancellationToken);

        return new PetHistory(
            [.. visits.Select(visit => new PetHistoryAppointment(
                visit.Id,
                visit.StartTime,
                visit.VeterinarianId,
                visit.VeterinarianName,
                visit.Status,
                visit.Diagnosis))],
            [.. Enumerable.Reverse(counted)
                .Where(visit => visit.Weight is not null)
                .Select(visit => new PetHistoryWeight(visit.Id, visit.StartTime, visit.Weight!.Value))],
            vaccinations);
    }

    public Task<bool> AnyOpenAsync(Guid[] petIds, CancellationToken cancellationToken) =>
        dbContext.Appointments.AnyAsync(
            appointment => petIds.Contains(appointment.PetId)
                && !AppointmentStateMachine.TerminalStatuses.Contains(appointment.Status),
            cancellationToken);

    public Task<bool> AnyOpenOfVeterinarianAsync(Guid veterinarianId, CancellationToken cancellationToken) =>
        dbContext.Appointments.AnyAsync(
            appointment => appointment.VeterinarianId == veterinarianId
                && !AppointmentStateMachine.TerminalStatuses.Contains(appointment.Status),
            cancellationToken);

    // The query is not composed further, so that PostgreSQL gets the lock clause at its end.
    public async Task<Appointment?> LockAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        (await dbContext.Appointments
            .FromSql($"""SELECT * FROM "Appointments" WHERE "Id" = {appointmentId} FOR UPDATE""")
            .ToListAsync(cancellationToken))
        .SingleOrDefault();

    public async Task<TransitionFacts> GetTransitionFactsAsync(
        Appointment appointment, CancellationToken cancellationToken)
    {
        var lineItems = await ListLineItemsAsync(appointment.Id, cancellationToken);
        var prescriptionCount = await dbContext.Prescriptions.CountAsync(
            prescription => prescription.AppointmentId == appointment.Id, cancellationToken);
        var balance = Payment.BalanceOf(
            LineItem.TotalOf(lineItems.Select(item => LineItem.AmountOf(item.Quantity, item.UnitPrice))),
            [await GetAmountPaidAsync(appointment.Id, cancellationToken)]);
        return new TransitionFacts(appointment.Diagnosis, lineItems.Count, prescriptionCount, balance);
    }

    public async Task<IReadOnlyList<LineItem>> ListLineItemsAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await dbContext.LineItems.Where(item => item.AppointmentId == appointmentId).ToListAsync(cancellationToken);

    public Task<decimal> GetAmountPaidAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        dbContext.Payments
            .Where(payment => payment.AppointmentId == appointmentId)
            .SumAsync(payment => payment.Amount, cancellationToken);

    public void AddPayment(Payment payment) => dbContext.Payments.Add(payment);

    public Task<LineItem?> FindLineItemAsync(
        Guid appointmentId, Guid lineItemId, CancellationToken cancellationToken) =>
        dbContext.LineItems.SingleOrDefaultAsync(
            item => item.Id == lineItemId && item.AppointmentId == appointmentId, cancellationToken);

    public void AddLineItem(LineItem item) => dbContext.LineItems.Add(item);

    public void RemoveLineItem(LineItem item) => dbContext.LineItems.Remove(item);

    public Task<Prescription?> FindPrescriptionAsync(
        Guid appointmentId, Guid prescriptionId, CancellationToken cancellationToken) =>
        dbContext.Prescriptions.SingleOrDefaultAsync(
            prescription => prescription.Id == prescriptionId && prescription.AppointmentId == appointmentId,
            cancellationToken);

    public void AddPrescription(Prescription prescription) => dbContext.Prescriptions.Add(prescription);

    public void RemovePrescription(Prescription prescription) => dbContext.Prescriptions.Remove(prescription);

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

    // The name and price are those of the item (BR-9). The code is that of the price list now.
    private async Task<IReadOnlyList<LineItemDetails>> LineItemsAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await (from item in dbContext.LineItems.AsNoTracking()
               where item.AppointmentId == appointmentId
               join performer in dbContext.Employees on item.PerformerId equals performer.Id
               join service in dbContext.Services on item.ServiceId equals (Guid?)service.Id into services
               from service in services.DefaultIfEmpty()
               join medication in dbContext.Medications on item.MedicationId equals (Guid?)medication.Id into medications
               from medication in medications.DefaultIfEmpty()
               orderby item.Id
               select new LineItemDetails(
                   item.Id,
                   item.ServiceId,
                   item.MedicationId,
                   service != null ? service.Code : medication!.Sku,
                   item.Name,
                   item.Quantity,
                   item.UnitPrice,
                   item.PerformerId,
                   performer.FullName))
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<PrescriptionDetails>> PrescriptionsAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await (from prescription in dbContext.Prescriptions.AsNoTracking()
               where prescription.AppointmentId == appointmentId
               orderby prescription.Id
               select new PrescriptionDetails(
                   prescription.Id,
                   prescription.MedicationId,
                   prescription.MedicationName,
                   prescription.DosageForm,
                   prescription.Dosage,
                   prescription.Frequency,
                   prescription.DurationDays))
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<PaymentDetails>> PaymentsAsync(
        Guid appointmentId, CancellationToken cancellationToken) =>
        await (from payment in dbContext.Payments.AsNoTracking()
               where payment.AppointmentId == appointmentId
               join employee in dbContext.Employees on payment.RecordedById equals employee.Id
               orderby payment.Id
               select new PaymentDetails(
                   payment.Id, payment.Amount, payment.Date, payment.RecordedById, employee.FullName))
            .ToListAsync(cancellationToken);

    // Two projections, so that the list does not read the medical texts from the database.
    private IQueryable<AppointmentSummary> Summaries(IQueryable<Appointment> appointments) =>
        Rows(appointments).Select(row => new AppointmentSummary(
            row.Appointment.Id,
            row.Appointment.PetId,
            row.PetName,
            row.Appointment.VeterinarianId,
            row.VeterinarianName,
            row.Appointment.AdministratorId,
            row.AdministratorName,
            row.Appointment.StartTime,
            row.Appointment.DurationMinutes,
            row.Appointment.EndTime,
            row.Appointment.Complaint,
            row.Appointment.Weight,
            row.Appointment.Status));

    private IQueryable<AppointmentDetails> Details(IQueryable<Appointment> appointments) =>
        Rows(appointments).Select(row => new AppointmentDetails(
            new AppointmentSummary(
                row.Appointment.Id,
                row.Appointment.PetId,
                row.PetName,
                row.Appointment.VeterinarianId,
                row.VeterinarianName,
                row.Appointment.AdministratorId,
                row.AdministratorName,
                row.Appointment.StartTime,
                row.Appointment.DurationMinutes,
                row.Appointment.EndTime,
                row.Appointment.Complaint,
                row.Appointment.Weight,
                row.Appointment.Status),
            row.Appointment.Anamnesis,
            row.Appointment.ExaminationNotes,
            row.Appointment.Diagnosis));

    // Ordered here, because a join does not keep an order set before it. The ID makes pages stable.
    private IQueryable<AppointmentRow> Rows(IQueryable<Appointment> appointments) =>
        from appointment in appointments.AsNoTracking()
        join pet in dbContext.Pets on appointment.PetId equals pet.Id
        join veterinarian in dbContext.Employees on appointment.VeterinarianId equals veterinarian.Id
        join administrator in dbContext.Employees on appointment.AdministratorId equals administrator.Id
        orderby appointment.StartTime, appointment.Id
        select new AppointmentRow
        {
            Appointment = appointment,
            PetName = pet.Name,
            VeterinarianName = veterinarian.FullName,
            AdministratorName = administrator.FullName,
        };

    // Has properties instead of a constructor, so that EF Core can read single columns through it.
    private sealed class AppointmentRow
    {
        public required Appointment Appointment { get; init; }

        public required string PetName { get; init; }

        public required string VeterinarianName { get; init; }

        public required string AdministratorName { get; init; }
    }
}
