using System.Diagnostics.CodeAnalysis;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Appointments;

/// <summary>A visit of a pet to a veterinarian. The pet and the administrator who booked it do not change (A6).</summary>
public sealed class Appointment
{
    /// <summary>BR-5: used when no duration is given.</summary>
    public const int DefaultDurationMinutes = 30;

    public const int MaxComplaintLength = 2000;

    /// <summary>For each of anamnesis, examination notes and diagnosis.</summary>
    public const int MaxMedicalTextLength = 10_000;

    /// <param name="administratorId">Employee ID of the administrator who books.</param>
    /// <param name="now">The current time. The appointment cannot start before it.</param>
    public Appointment(
        Guid petId,
        Guid veterinarianId,
        Guid administratorId,
        DateTimeOffset startTime,
        int durationMinutes,
        string complaint,
        DateTimeOffset now)
    {
        if (petId == Guid.Empty)
        {
            throw new ArgumentException("An appointment has a pet.", nameof(petId));
        }

        if (administratorId == Guid.Empty)
        {
            throw new ArgumentException("An appointment has a responsible administrator.", nameof(administratorId));
        }

        if (!MayStartAt(startTime, now))
        {
            throw new ArgumentOutOfRangeException(nameof(startTime));
        }

        Id = Guid.NewGuid();
        PetId = petId;
        AdministratorId = administratorId;
        Status = AppointmentStatus.Scheduled;
        SetSchedule(veterinarianId, startTime, durationMinutes, complaint);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Appointment()
    {
        Complaint = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid PetId { get; private set; }

    /// <summary>Employee ID of the assigned veterinarian.</summary>
    public Guid VeterinarianId { get; private set; }

    /// <summary>Employee ID of the responsible administrator.</summary>
    public Guid AdministratorId { get; private set; }

    /// <summary>In UTC, as all times.</summary>
    public DateTimeOffset StartTime { get; private set; }

    public int DurationMinutes { get; private set; }

    /// <summary>Always the start plus the duration. Stored, because the database compares it to find overlaps (BR-4).</summary>
    public DateTimeOffset EndTime { get; private set; }

    public string Complaint { get; private set; }

    public string? Anamnesis { get; private set; }

    public string? ExaminationNotes { get; private set; }

    /// <summary>Weight of the pet in kilograms.</summary>
    public decimal? Weight { get; private set; }

    public string? Diagnosis { get; private set; }

    public AppointmentStatus Status { get; private set; }

    /// <summary>BR-5: the schedule can be changed only while the appointment is scheduled.</summary>
    public bool MayBeRescheduled => AllowsRescheduling(Status);

    /// <summary>BR-5, for readers that have only the status.</summary>
    public static bool AllowsRescheduling(AppointmentStatus status) => status == AppointmentStatus.Scheduled;

    /// <summary>BR-5: an appointment cannot be booked in the past.</summary>
    public static bool MayStartAt(DateTimeOffset startTime, DateTimeOffset now) => startTime >= now;

    /// <summary>Whether the duration is positive and the end is still a date that can be represented.</summary>
    public static bool IsValidDuration(DateTimeOffset startTime, int durationMinutes) =>
        durationMinutes > 0 && TimeSpan.FromMinutes(durationMinutes) <= DateTimeOffset.MaxValue - startTime;

    /// <summary>The past-time rule applies only to a start that is changed (A6).</summary>
    public bool MayMoveTo(DateTimeOffset startTime, DateTimeOffset now) =>
        startTime == StartTime || MayStartAt(startTime, now);

    public void Reschedule(
        Guid veterinarianId, DateTimeOffset startTime, int durationMinutes, string complaint, DateTimeOffset now)
    {
        if (!MayBeRescheduled)
        {
            throw new InvalidOperationException("Only a scheduled appointment can be rescheduled.");
        }

        if (!MayMoveTo(startTime, now))
        {
            throw new ArgumentOutOfRangeException(nameof(startTime));
        }

        SetSchedule(veterinarianId, startTime, durationMinutes, complaint);
    }

    /// <summary>
    /// BR-6: only the assigned veterinarian may change the medical record, and only while the appointment is in
    /// progress. The medical record is the medical fields, the line items and the prescriptions.
    /// </summary>
    public MedicalRecordAccess CheckMedicalRecordAccess(TransitionActor actor) =>
        CheckMedicalRecordAccess(Status, VeterinarianId, actor);

    /// <summary>BR-6, for readers that do not have the whole appointment.</summary>
    public static MedicalRecordAccess CheckMedicalRecordAccess(
        AppointmentStatus status, Guid assignedVeterinarianId, TransitionActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.Role != Role.Veterinarian || actor.EmployeeId != assignedVeterinarianId)
        {
            return MedicalRecordAccess.NotAssigned;
        }

        return status == AppointmentStatus.InProgress ? MedicalRecordAccess.Allowed : MedicalRecordAccess.NotInProgress;
    }

    /// <summary>Replaces the four medical fields. An empty weight or a blank text means that nothing is recorded.</summary>
    /// <param name="weight">In kilograms.</param>
    public void UpdateMedicalRecord(
        TransitionActor actor, decimal? weight, string? anamnesis, string? examinationNotes, string? diagnosis)
    {
        ThrowIfMayNotChangeMedicalRecord(actor);

        if (weight is { } kilograms && !PetWeight.IsValid(kilograms))
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        Weight = weight;
        Anamnesis = TextOrNull(anamnesis);
        ExaminationNotes = TextOrNull(examinationNotes);
        Diagnosis = TextOrNull(diagnosis);
    }

    /// <summary>The new item has the current price of the service, and the assigned veterinarian performs it (A10).</summary>
    public LineItem AddLineItem(TransitionActor actor, Service service, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(service);
        ThrowIfMayNotChangeMedicalRecord(actor);
        return LineItem.For(Id, service, quantity, VeterinarianId);
    }

    /// <summary>The same for a medication, at its sale price (A10).</summary>
    public LineItem AddLineItem(TransitionActor actor, Medication medication, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(medication);
        ThrowIfMayNotChangeMedicalRecord(actor);
        return LineItem.For(Id, medication, quantity, VeterinarianId);
    }

    /// <summary>Changes nothing but the quantity of an item of this appointment.</summary>
    public void ChangeQuantity(TransitionActor actor, LineItem item, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(item);
        ThrowIfMayNotChangeMedicalRecord(actor);
        if (item.AppointmentId != Id)
        {
            throw new ArgumentException("The item belongs to another appointment.", nameof(item));
        }

        item.SetQuantity(quantity);
    }

    /// <summary>A prescription of an active medication for this appointment (BR-17).</summary>
    public Prescription AddPrescription(
        TransitionActor actor, Medication medication, string dosage, string frequency, int durationDays)
    {
        ArgumentNullException.ThrowIfNull(medication);
        ThrowIfMayNotChangeMedicalRecord(actor);
        return Prescription.For(Id, medication, dosage, frequency, durationDays);
    }

    /// <summary>
    /// Changes everything but the medication (A20) of a prescription of this appointment, also when the medication has
    /// been deactivated meanwhile.
    /// </summary>
    public void ChangePrescription(
        TransitionActor actor, Prescription prescription, string dosage, string frequency, int durationDays)
    {
        ArgumentNullException.ThrowIfNull(prescription);
        ThrowIfMayNotChangeMedicalRecord(actor);
        if (prescription.AppointmentId != Id)
        {
            throw new ArgumentException("The prescription belongs to another appointment.", nameof(prescription));
        }

        prescription.SetInstructions(dosage, frequency, durationDays);
    }

    /// <summary>
    /// Whether the weight and the vaccinations of an appointment in this status belong to the pet card (BR-7). A
    /// cancelled visit contributes neither.
    /// </summary>
    public static bool CountsForPetCard(AppointmentStatus status) => status != AppointmentStatus.Cancelled;

    /// <summary>BR-11: payments are accepted only while the appointment is ready.</summary>
    public static bool AcceptsPayments(AppointmentStatus status) => status == AppointmentStatus.Ready;

    /// <summary>A payment of this appointment, which cannot exceed what is still owed (BR-11).</summary>
    /// <param name="balance">The balance before this payment (BR-8).</param>
    /// <param name="recordedById">Employee ID of the administrator who records it.</param>
    public Payment RecordPayment(decimal amount, decimal balance, DateTimeOffset now, Guid recordedById)
    {
        if (!AcceptsPayments(Status))
        {
            throw new InvalidOperationException("Payments are accepted only while the appointment is ready.");
        }

        if (recordedById == Guid.Empty)
        {
            throw new ArgumentException("A payment is recorded by an employee.", nameof(recordedById));
        }

        return Payment.For(Id, amount, balance, now, recordedById);
    }

    /// <summary>
    /// The only way to another status. The state machine decides (BR-1), and a refused request changes nothing.
    /// </summary>
    public TransitionResult ChangeStatus(
        AppointmentStatus to, TransitionActor actor, string? reason, TransitionFacts facts)
    {
        var result = AppointmentStateMachine.Check(Status, to, actor, VeterinarianId, reason, facts);
        if (result.Outcome == TransitionOutcome.Allowed)
        {
            Status = to;
        }

        return result;
    }

    private void ThrowIfMayNotChangeMedicalRecord(TransitionActor actor)
    {
        if (CheckMedicalRecordAccess(actor) != MedicalRecordAccess.Allowed)
        {
            throw new InvalidOperationException("This user may not change the medical record now.");
        }
    }

    private static string? TextOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [MemberNotNull(nameof(Complaint))]
    private void SetSchedule(Guid veterinarianId, DateTimeOffset startTime, int durationMinutes, string complaint)
    {
        if (veterinarianId == Guid.Empty)
        {
            throw new ArgumentException("An appointment has a veterinarian.", nameof(veterinarianId));
        }

        if (!IsValidDuration(startTime, durationMinutes))
        {
            throw new ArgumentOutOfRangeException(nameof(durationMinutes));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(complaint);

        VeterinarianId = veterinarianId;
        StartTime = startTime.ToUniversalTime();
        DurationMinutes = durationMinutes;
        EndTime = StartTime.AddMinutes(durationMinutes);
        Complaint = complaint.Trim();
    }
}
