namespace VetClinic.WebApi.Endpoints;

/// <param name="Weight">Of the pet, in kilograms.</param>
/// <param name="CanBeRescheduled">Whether the current user may reschedule it now (BR-5).</param>
/// <param name="CanEditMedicalRecord">Whether the current user may change the medical fields, line items and prescriptions now (BR-6).</param>
/// <param name="AvailableTransitions">What the current user may ask for next. Asking can still fail on a data guard, such as a missing diagnosis.</param>
/// <param name="Total">The sum of the amounts of the line items (BR-8).</param>
/// <param name="Balance">The total less the sum of the payments (BR-8).</param>
/// <param name="CanRecordPayment">Whether the current user may record a payment now (BR-11).</param>
public sealed record AppointmentResponse(
    Guid Id,
    Guid PetId,
    string PetName,
    Guid VeterinarianId,
    string VeterinarianName,
    Guid AdministratorId,
    string AdministratorName,
    DateTimeOffset StartTime,
    int DurationMinutes,
    DateTimeOffset EndTime,
    string Complaint,
    decimal? Weight,
    string? Anamnesis,
    string? ExaminationNotes,
    string? Diagnosis,
    string Status,
    bool CanBeRescheduled,
    bool CanEditMedicalRecord,
    IReadOnlyList<AvailableTransitionResponse> AvailableTransitions,
    IReadOnlyList<LineItemResponse> LineItems,
    decimal Total,
    IReadOnlyList<PrescriptionResponse> Prescriptions,
    IReadOnlyList<PaymentResponse> Payments,
    decimal Balance,
    bool CanRecordPayment);
