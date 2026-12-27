using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>A line item as it is shown.</summary>
/// <param name="Code">Service code or medication SKU.</param>
public sealed record LineItemDetails(
    Guid Id,
    Guid? ServiceId,
    Guid? MedicationId,
    string Code,
    string Name,
    decimal Quantity,
    decimal UnitPrice,
    Guid PerformerId,
    string PerformerName)
{
    /// <summary>BR-10</summary>
    public decimal Amount => LineItem.AmountOf(Quantity, UnitPrice);
}
