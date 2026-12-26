using System.Diagnostics.CodeAnalysis;

namespace VetClinic.Domain.Catalog;

/// <summary>A service in the price list. It is deactivated, never deleted (BR-17).</summary>
public sealed class Service
{
    public const int MaxNameLength = 200;

    public Service(string code, string name, ServiceCategory category, int durationMinutes, decimal price)
    {
        Id = Guid.NewGuid();
        IsActive = true;
        Update(code, name, category, durationMinutes, price);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Service()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    public Guid Id { get; private set; }

    /// <summary>Always in the form that <see cref="CatalogCode"/> produces.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public ServiceCategory Category { get; private set; }

    public int DurationMinutes { get; private set; }

    public decimal Price { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Changes everything but the active flag.</summary>
    [MemberNotNull(nameof(Code), nameof(Name))]
    public void Update(string code, string name, ServiceCategory category, int durationMinutes, decimal price)
    {
        var normalizedCode = CatalogCode.Normalize(code)
            ?? throw new ArgumentException("A service has a code.", nameof(code));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMinutes);
        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }

        if (!Catalog.Price.IsValid(price))
        {
            throw new ArgumentOutOfRangeException(nameof(price));
        }

        Code = normalizedCode;
        Name = name.Trim();
        Category = category;
        DurationMinutes = durationMinutes;
        Price = price;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
