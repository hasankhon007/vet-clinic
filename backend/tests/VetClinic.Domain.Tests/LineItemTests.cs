using System.Globalization;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class LineItemTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid VeterinarianId = Guid.NewGuid();
    private static readonly TransitionActor Assigned = new(Role.Veterinarian, VeterinarianId);

    // BR-9, A10
    [Fact]
    public void Service_is_added_at_its_price_and_performed_by_the_assigned_veterinarian()
    {
        var appointment = InProgress();
        var service = Service(150m);

        var item = appointment.AddLineItem(Assigned, service, 2m);
        service.Update(service.Code, service.Name, service.Category, service.DurationMinutes, 999m);

        Assert.Equal(
            (appointment.Id, service.Id, null, 2m, 150m, VeterinarianId),
            (item.AppointmentId, item.ServiceId, item.MedicationId, item.Quantity, item.UnitPrice, item.PerformerId));
    }

    // A10
    [Fact]
    public void Medication_is_added_at_its_sale_price()
    {
        var medication = Medication(purchasePrice: 10m, salePrice: 25.50m);

        var item = InProgress().AddLineItem(Assigned, medication, 1.5m);

        Assert.Equal(
            (null, medication.Id, 25.50m, VeterinarianId),
            (item.ServiceId, item.MedicationId, item.UnitPrice, item.PerformerId));
    }

    // BR-9
    [Fact]
    public void Item_keeps_the_name_it_was_added_with_when_the_price_list_renames_it()
    {
        var appointment = InProgress();
        var service = Service(10m);
        var medication = Medication(1m, 2m);
        var serviceItem = appointment.AddLineItem(Assigned, service, 1m);
        var medicationItem = appointment.AddLineItem(Assigned, medication, 1m);

        service.Update(service.Code, "Renamed service", service.Category, service.DurationMinutes, service.Price);
        medication.Update(
            medication.Sku, "Renamed medication", medication.DosageForm, medication.PurchasePrice, medication.SalePrice);

        Assert.Equal(("Examination", "Amoxicillin"), (serviceItem.Name, medicationItem.Name));
    }

    // BR-10
    [Theory]
    [InlineData("1.50", "10.00", "15.00")]
    [InlineData("0.50", "0.25", "0.13")]
    [InlineData("0.50", "0.23", "0.12")]
    [InlineData("0.50", "25.55", "12.78")]
    [InlineData("0.01", "0.49", "0.00")]
    [InlineData("3", "0", "0")]
    public void Amount_is_quantity_times_price_rounded_half_up(string quantity, string price, string expected) =>
        Assert.Equal(Number(expected), LineItem.AmountOf(Number(quantity), Number(price)));

    // BR-8, BR-10, AC-7
    [Fact]
    public void Total_is_the_sum_of_the_rounded_amounts()
    {
        Assert.Equal(201.00m, LineItem.TotalOf([LineItem.AmountOf(1m, 150.00m), LineItem.AmountOf(2m, 25.50m)]));
        Assert.Equal(0.26m, LineItem.TotalOf([LineItem.AmountOf(0.50m, 0.25m), LineItem.AmountOf(0.50m, 0.25m)]));
        Assert.Equal(0m, LineItem.TotalOf([]));
    }

    [Theory]
    [InlineData("0.01", true)]
    [InlineData("1.500", true)]
    [InlineData("9999999999.99", true)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("1.005", false)]
    [InlineData("10000000000", false)]
    public void Quantity_is_above_zero_with_two_decimal_places_at_most(string quantity, bool expected) =>
        Assert.Equal(expected, Quantity.IsValid(Number(quantity)));

    [Fact]
    public void Quantity_of_an_item_can_be_changed_but_not_to_an_invalid_one()
    {
        var appointment = InProgress();
        var item = appointment.AddLineItem(Assigned, Service(10m), 1m);

        appointment.ChangeQuantity(Assigned, item, 2.25m);

        Assert.Throws<ArgumentOutOfRangeException>(() => appointment.ChangeQuantity(Assigned, item, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => appointment.AddLineItem(Assigned, Service(10m), 1.005m));
        Assert.Equal((2.25m, 10m), (item.Quantity, item.UnitPrice));
    }

    // BR-17
    [Fact]
    public void Inactive_item_cannot_be_added()
    {
        var service = Service(10m);
        service.Deactivate();
        var medication = Medication(1m, 2m);
        medication.Deactivate();

        Assert.Throws<InvalidOperationException>(() => InProgress().AddLineItem(Assigned, service, 1m));
        Assert.Throws<InvalidOperationException>(() => InProgress().AddLineItem(Assigned, medication, 1m));
    }

    // BR-6
    [Fact]
    public void Items_cannot_be_added_or_changed_by_others_or_through_another_appointment()
    {
        var appointment = InProgress();
        var item = appointment.AddLineItem(Assigned, Service(10m), 1m);
        var other = new TransitionActor(Role.Veterinarian, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => appointment.AddLineItem(other, Service(10m), 1m));
        Assert.Throws<InvalidOperationException>(() => appointment.ChangeQuantity(other, item, 2m));
        Assert.Throws<ArgumentException>(() => InProgress().ChangeQuantity(Assigned, item, 2m));
        Assert.Equal(1m, item.Quantity);
    }

    private static decimal Number(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    private static Service Service(decimal price) =>
        new("EXAM-1", "Examination", ServiceCategory.Examination, 30, price);

    private static Medication Medication(decimal purchasePrice, decimal salePrice) =>
        new("AMX-1", "Amoxicillin", "Tablet", purchasePrice, salePrice);

    private static Appointment InProgress()
    {
        var appointment = new Appointment(Guid.NewGuid(), VeterinarianId, Guid.NewGuid(), Now, 30, "Limping", Now);
        appointment.ChangeStatus(
            AppointmentStatus.CheckedIn, new(Role.Administrator, Guid.NewGuid()), null, new(null, 0, 0, 0m));
        appointment.ChangeStatus(AppointmentStatus.InProgress, Assigned, null, new(null, 0, 0, 0m));
        return appointment;
    }
}
