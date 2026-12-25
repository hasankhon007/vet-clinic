using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Tests;

public class ServiceTests
{
    [Fact]
    public void New_service_is_active_and_stores_trimmed_texts_and_the_code_in_upper_case()
    {
        var service = new Service(" vac-1 ", " Rabies vaccination ", ServiceCategory.Vaccination, 15, 25.50m);

        Assert.True(service.IsActive);
        Assert.Equal("VAC-1", service.Code);
        Assert.Equal("Rabies vaccination", service.Name);
    }

    // BR-17
    [Fact]
    public void Service_is_deactivated_and_activated_and_an_update_keeps_the_flag()
    {
        var service = new Service("VAC-1", "Rabies", ServiceCategory.Vaccination, 15, 25.50m);

        service.Deactivate();
        Assert.False(service.IsActive);
        service.Update("VAC-1", "Rabies", ServiceCategory.Vaccination, 15, 30m);
        Assert.False(service.IsActive);
        service.Activate();
        Assert.True(service.IsActive);
    }

    [Theory]
    [InlineData(" ", "Surgery", ServiceCategory.Surgery, 60, 200)]
    [InlineData("SUR-1", " ", ServiceCategory.Surgery, 60, 200)]
    [InlineData("SUR-1", "Surgery", (ServiceCategory)9, 60, 200)]
    [InlineData("SUR-1", "Surgery", ServiceCategory.Surgery, 0, 200)]
    [InlineData("SUR-1", "Surgery", ServiceCategory.Surgery, -1, 200)]
    [InlineData("SUR-1", "Surgery", ServiceCategory.Surgery, 60, -0.01)]
    [InlineData("SUR-1", "Surgery", ServiceCategory.Surgery, 60, 10.005)]
    public void Invalid_update_is_rejected_and_changes_nothing(
        string code, string name, ServiceCategory category, int durationMinutes, double price)
    {
        var service = new Service("VAC-1", "Rabies", ServiceCategory.Vaccination, 15, 25.50m);

        Assert.ThrowsAny<ArgumentException>(
            () => service.Update(code, name, category, durationMinutes, (decimal)price));
        Assert.Equal(("VAC-1", "Rabies", ServiceCategory.Vaccination, 15, 25.50m),
            (service.Code, service.Name, service.Category, service.DurationMinutes, service.Price));
    }
}
