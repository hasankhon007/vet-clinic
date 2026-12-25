using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Tests;

public class MedicationTests
{
    [Fact]
    public void New_medication_is_active_and_stores_trimmed_texts_and_the_sku_in_upper_case()
    {
        var medication = new Medication(" amx-250 ", " Amoxicillin ", " Tablet ", 4.10m, 7.25m);

        Assert.True(medication.IsActive);
        Assert.Equal("AMX-250", medication.Sku);
        Assert.Equal("Amoxicillin", medication.Name);
        Assert.Equal("Tablet", medication.DosageForm);
    }

    // BR-17
    [Fact]
    public void Medication_is_deactivated_and_activated_and_an_update_keeps_the_flag()
    {
        var medication = new Medication("AMX-250", "Amoxicillin", "Tablet", 4.10m, 7.25m);

        medication.Deactivate();
        Assert.False(medication.IsActive);
        medication.Update("AMX-250", "Amoxicillin", "Tablet", 4.10m, 8m);
        Assert.False(medication.IsActive);
        medication.Activate();
        Assert.True(medication.IsActive);
    }

    [Theory]
    [InlineData(" ", "Drops", "Liquid", 1, 2)]
    [InlineData("DRP-1", " ", "Liquid", 1, 2)]
    [InlineData("DRP-1", "Drops", " ", 1, 2)]
    [InlineData("DRP-1", "Drops", "Liquid", -0.01, 2)]
    [InlineData("DRP-1", "Drops", "Liquid", 1.005, 2)]
    [InlineData("DRP-1", "Drops", "Liquid", 1, -0.01)]
    [InlineData("DRP-1", "Drops", "Liquid", 1, 2.005)]
    public void Invalid_update_is_rejected_and_changes_nothing(
        string sku, string name, string dosageForm, double purchasePrice, double salePrice)
    {
        var medication = new Medication("AMX-250", "Amoxicillin", "Tablet", 4.10m, 7.25m);

        Assert.ThrowsAny<ArgumentException>(
            () => medication.Update(sku, name, dosageForm, (decimal)purchasePrice, (decimal)salePrice));
        Assert.Equal(("AMX-250", "Amoxicillin", "Tablet", 4.10m, 7.25m),
            (medication.Sku, medication.Name, medication.DosageForm, medication.PurchasePrice, medication.SalePrice));
    }
}
