using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>A single appointment with its medical texts and line items.</summary>
public sealed record AppointmentDetails(
    AppointmentSummary Summary, string? Anamnesis, string? ExaminationNotes, string? Diagnosis)
{
    /// <summary>In the order in which they were added.</summary>
    public IReadOnlyList<LineItemDetails> LineItems { get; init; } = [];

    /// <summary>BR-8</summary>
    public decimal Total => LineItem.TotalOf(LineItems.Select(item => item.Amount));
}
