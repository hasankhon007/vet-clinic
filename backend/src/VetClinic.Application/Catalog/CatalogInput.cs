using VetClinic.Application.Errors;
using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Catalog;

/// <summary>Checks of the fields that both creating and updating a price list item accept.</summary>
internal static class CatalogInput
{
    /// <exception cref="ValidationException">Names every invalid field.</exception>
    public static CheckedService Check(ServiceFields input)
    {
        var errors = new Dictionary<string, string[]>();
        var code = CheckCode(input.Code, "code", "Code", errors);
        var name = CheckText(input.Name, "name", "Name", Service.MaxNameLength, errors);
        var category = CheckCategory(input.Category, errors);
        var durationMinutes = input.DurationMinutes ?? 0;
        if (durationMinutes <= 0)
        {
            errors["durationMinutes"] = ["Duration must be a whole number of minutes greater than zero."];
        }

        var price = CheckPrice(input.Price, "price", "Price", errors);

        return errors.Count > 0
            ? throw new ValidationException(errors)
            : new CheckedService(code, name, category, durationMinutes, price);
    }

    /// <exception cref="ValidationException">Names every invalid field.</exception>
    public static CheckedMedication Check(MedicationFields input)
    {
        var errors = new Dictionary<string, string[]>();
        var sku = CheckCode(input.Sku, "sku", "SKU", errors);
        var name = CheckText(input.Name, "name", "Name", Medication.MaxNameLength, errors);
        var dosageForm = CheckText(
            input.DosageForm, "dosageForm", "Dosage form", Medication.MaxDosageFormLength, errors);
        var purchasePrice = CheckPrice(input.PurchasePrice, "purchasePrice", "Purchase price", errors);
        var salePrice = CheckPrice(input.SalePrice, "salePrice", "Sale price", errors);

        return errors.Count > 0
            ? throw new ValidationException(errors)
            : new CheckedMedication(sku, name, dosageForm, purchasePrice, salePrice);
    }

    private static string CheckCode(string? value, string field, string label, Dictionary<string, string[]> errors) =>
        CheckText(CatalogCode.Normalize(value), field, label, CatalogCode.MaxLength, errors);

    private static string CheckText(
        string? value, string field, string label, int maximum, Dictionary<string, string[]> errors)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            errors[field] = [$"{label} is required."];
        }
        else if (text.Length > maximum)
        {
            errors[field] = [$"{label} can have at most {maximum} characters."];
        }

        return text;
    }

    // Only the names are accepted: Enum.TryParse would also take numbers and lists of names.
    private static ServiceCategory CheckCategory(string? value, Dictionary<string, string[]> errors)
    {
        foreach (var category in Enum.GetValues<ServiceCategory>())
        {
            if (category.ToString() == value)
            {
                return category;
            }
        }

        errors["category"] = ["Category must be Examination, Vaccination, Diagnostics, Surgery or Other."];
        return default;
    }

    private static decimal CheckPrice(
        decimal? value, string field, string label, Dictionary<string, string[]> errors)
    {
        if (value is not { } price)
        {
            errors[field] = [$"{label} must be a number, such as 25.50."];
            return default;
        }

        if (price < 0)
        {
            errors[field] = [$"{label} cannot be negative."];
        }
        else if (price > Price.MaxValue)
        {
            errors[field] = [$"{label} is too large."];
        }
        else if (!Price.IsValid(price))
        {
            errors[field] = [$"{label} can have at most two decimal places."];
        }

        return price;
    }
}
