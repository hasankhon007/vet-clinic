namespace VetClinic.WebApi.Endpoints;

public sealed record MedicationResponse(
    Guid Id,
    string Sku,
    string Name,
    string DosageForm,
    decimal PurchasePrice,
    decimal SalePrice,
    bool IsActive);
