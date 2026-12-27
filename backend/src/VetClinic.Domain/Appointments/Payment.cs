using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Appointments;

/// <summary>
/// Money received for an appointment. It is recorded through <see cref="Appointment"/>, which applies BR-11, and it has
/// no method that changes it.
/// </summary>
public sealed class Payment
{
    private Payment(Guid appointmentId, decimal amount, DateTimeOffset date, Guid recordedById)
    {
        // Ascends with the time of creation, so that the payments of an appointment keep their order.
        Id = Guid.CreateVersion7();
        AppointmentId = appointmentId;
        Amount = amount;
        Date = date.ToUniversalTime();
        RecordedById = recordedById;
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Payment()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppointmentId { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>When the payment was recorded, by the server (A13).</summary>
    public DateTimeOffset Date { get; private set; }

    /// <summary>Employee ID of the administrator who recorded it.</summary>
    public Guid RecordedById { get; private set; }

    /// <summary>BR-11: above zero, with two decimal places at most (BR-10).</summary>
    public static bool IsValidAmount(decimal amount) => amount > 0 && Price.IsValid(amount);

    /// <summary>BR-8: the total less the sum of the payments.</summary>
    public static decimal BalanceOf(decimal total, IEnumerable<decimal> amounts) => total - amounts.Sum();

    /// <summary>BR-12: a total may not become lower than what has been paid for it.</summary>
    public static bool Covers(decimal total, decimal paid) => total >= paid;

    internal static Payment For(
        Guid appointmentId, decimal amount, decimal balance, DateTimeOffset date, Guid recordedById)
    {
        if (!IsValidAmount(amount) || amount > balance)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        return new Payment(appointmentId, amount, date, recordedById);
    }
}
