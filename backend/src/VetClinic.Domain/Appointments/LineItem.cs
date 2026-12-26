using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Appointments;

/// <summary>
/// A service or medication of an appointment. It is added and changed through <see cref="Appointment"/>, which applies
/// BR-6.
/// </summary>
public sealed class LineItem
{
    private LineItem(
        Guid appointmentId,
        Guid? serviceId,
        Guid? medicationId,
        string name,
        decimal quantity,
        decimal unitPrice,
        Guid performerId)
    {
        // Ascends with the time of creation, so that the items of an appointment keep the order in which they were added.
        Id = Guid.CreateVersion7();
        AppointmentId = appointmentId;
        ServiceId = serviceId;
        MedicationId = medicationId;
        Name = name;
        UnitPrice = unitPrice;
        PerformerId = performerId;
        SetQuantity(quantity);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private LineItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppointmentId { get; private set; }

    /// <summary>Exactly one of this and <see cref="MedicationId"/> is set.</summary>
    public Guid? ServiceId { get; private set; }

    public Guid? MedicationId { get; private set; }

    /// <summary>Copied from the price list when the item was added (BR-9).</summary>
    public string Name { get; private set; } = null!;

    public decimal Quantity { get; private set; }

    /// <summary>Copied from the price list when the item was added (BR-9).</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>Employee ID of the veterinarian who was assigned when the item was added (A10).</summary>
    public Guid PerformerId { get; private set; }

    /// <summary>BR-10: quantity times unit price, rounded half up to two decimal places.</summary>
    public static decimal AmountOf(decimal quantity, decimal unitPrice) =>
        Math.Round(quantity * unitPrice, Price.DecimalPlaces, MidpointRounding.AwayFromZero);

    /// <summary>BR-8: the sum of the amounts, each of which is already rounded.</summary>
    public static decimal TotalOf(IEnumerable<decimal> amounts) => amounts.Sum();

    internal static LineItem For(Guid appointmentId, Service service, decimal quantity, Guid performerId)
    {
        ThrowIfInactive(service.IsActive);
        return new LineItem(appointmentId, service.Id, null, service.Name, quantity, service.Price, performerId);
    }

    /// <summary>A medication is charged at its sale price (A10).</summary>
    internal static LineItem For(Guid appointmentId, Medication medication, decimal quantity, Guid performerId)
    {
        ThrowIfInactive(medication.IsActive);
        return new LineItem(appointmentId, null, medication.Id, medication.Name, quantity, medication.SalePrice, performerId);
    }

    internal void SetQuantity(decimal quantity)
    {
        if (!Appointments.Quantity.IsValid(quantity))
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        Quantity = quantity;
    }

    // BR-17
    private static void ThrowIfInactive(bool isActive)
    {
        if (!isActive)
        {
            throw new InvalidOperationException("An inactive item cannot be added to an appointment.");
        }
    }
}
