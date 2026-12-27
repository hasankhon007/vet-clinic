using VetClinic.Application.Auth;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Appointments;

/// <summary>A single appointment with its medical texts, line items, prescriptions and payments.</summary>
public sealed record AppointmentDetails(
    AppointmentSummary Summary, string? Anamnesis, string? ExaminationNotes, string? Diagnosis)
{
    /// <summary>In the order in which they were added.</summary>
    public IReadOnlyList<LineItemDetails> LineItems { get; init; } = [];

    /// <summary>In the order in which they were added.</summary>
    public IReadOnlyList<PrescriptionDetails> Prescriptions { get; init; } = [];

    /// <summary>In the order in which they were recorded.</summary>
    public IReadOnlyList<PaymentDetails> Payments { get; init; } = [];

    /// <summary>BR-8</summary>
    public decimal Total => LineItem.TotalOf(LineItems.Select(item => item.Amount));

    /// <summary>BR-8</summary>
    public decimal Balance => Payment.BalanceOf(Total, Payments.Select(payment => payment.Amount));

    /// <summary>Whether this user may record a payment now: there is something left to pay (BR-11).</summary>
    public bool PaymentCanBeRecordedBy(ICurrentUser user) =>
        user.Role == Role.Administrator && Appointment.AcceptsPayments(Summary.Status) && Balance > 0;
}
