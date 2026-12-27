namespace VetClinic.WebApi.Endpoints;

/// <param name="Code">Service code or medication SKU.</param>
/// <param name="Amount">Quantity times unit price, rounded to two decimal places.</param>
public sealed record LineItemResponse(
    Guid Id,
    Guid? ServiceId,
    Guid? MedicationId,
    string Code,
    string Name,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount,
    Guid PerformerId,
    string PerformerName);
