using System.Diagnostics.CodeAnalysis;

namespace VetClinic.Domain.Catalog;

/// <summary>A medication in the price list. It is deactivated, never deleted (BR-17).</summary>
public sealed class Medication
{
    public const int MaxNameLength = 200;
    public const int MaxDosageFormLength = 200;

    public Medication(string sku, string name, string dosageForm, decimal purchasePrice, decimal salePrice)
    {
        Id = Guid.NewGuid();
        IsActive = true;
        Update(sku, name, dosageForm, purchasePrice, salePrice);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Medication()
    {
        Sku = string.Empty;
        Name = string.Empty;
        DosageForm = string.Empty;
    }

    public Guid Id { get; private set; }

    /// <summary>Always in the form that <see cref="CatalogCode"/> produces.</summary>
    public string Sku { get; private set; }

    public string Name { get; private set; }

    public string DosageForm { get; private set; }

    public decimal PurchasePrice { get; private set; }

    public decimal SalePrice { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Changes everything but the active flag.</summary>
    [MemberNotNull(nameof(Sku), nameof(Name), nameof(DosageForm))]
    public void Update(string sku, string name, string dosageForm, decimal purchasePrice, decimal salePrice)
    {
        var normalizedSku = CatalogCode.Normalize(sku)
            ?? throw new ArgumentException("A medication has an SKU.", nameof(sku));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(dosageForm);
        if (!Price.IsValid(purchasePrice))
        {
            throw new ArgumentOutOfRangeException(nameof(purchasePrice));
        }

        if (!Price.IsValid(salePrice))
        {
            throw new ArgumentOutOfRangeException(nameof(salePrice));
        }

        Sku = normalizedSku;
        Name = name.Trim();
        DosageForm = dosageForm.Trim();
        PurchasePrice = purchasePrice;
        SalePrice = salePrice;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
