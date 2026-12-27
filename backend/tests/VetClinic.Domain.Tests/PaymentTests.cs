using System.Globalization;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class PaymentTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid VeterinarianId = Guid.NewGuid();
    private static readonly Guid AdministratorId = Guid.NewGuid();

    // BR-11, A13
    [Fact]
    public void Payment_of_a_ready_appointment_keeps_its_amount_date_and_recorder()
    {
        var appointment = Ready();

        var payment = appointment.RecordPayment(100m, 201m, Now.ToOffset(TimeSpan.FromHours(5)), AdministratorId);

        Assert.Equal(
            (appointment.Id, 100m, Now, AdministratorId),
            (payment.AppointmentId, payment.Amount, payment.Date, payment.RecordedById));
        Assert.Equal(TimeSpan.Zero, payment.Date.Offset);
    }

    // BR-11
    [Theory]
    [InlineData("0.01")]
    [InlineData("101.00")]
    public void Amount_from_one_hundredth_up_to_the_balance_is_accepted(string amount)
    {
        Assert.Equal(Number(amount), Ready().RecordPayment(Number(amount), 101m, Now, AdministratorId).Amount);
    }

    // BR-11, BR-10
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.005")]
    [InlineData("101.01")]
    public void Amount_that_is_not_above_zero_has_too_many_places_or_exceeds_the_balance_is_refused(string amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Ready().RecordPayment(Number(amount), 101m, Now, AdministratorId));
    }

    // BR-11
    [Theory]
    [MemberData(nameof(StatusesOtherThanReady))]
    public void Payment_outside_Ready_is_refused(AppointmentStatus status)
    {
        Assert.False(Appointment.AcceptsPayments(status));
    }

    [Fact]
    public void Appointment_that_is_not_ready_records_no_payment()
    {
        Assert.Throws<InvalidOperationException>(
            () => Scheduled().RecordPayment(1m, 10m, Now, AdministratorId));
    }

    // BR-8
    [Fact]
    public void Balance_is_the_total_less_all_payments()
    {
        Assert.Equal(1m, Payment.BalanceOf(201m, [100m, 100m]));
        Assert.Equal(201m, Payment.BalanceOf(201m, []));
    }

    // BR-12
    [Theory]
    [InlineData("100.00", true)]
    [InlineData("100.01", true)]
    [InlineData("99.99", false)]
    public void Total_covers_the_paid_amount_when_it_is_not_lower(string total, bool covers)
    {
        Assert.Equal(covers, Payment.Covers(Number(total), 100m));
    }

    public static TheoryData<AppointmentStatus> StatusesOtherThanReady =>
        [.. Enum.GetValues<AppointmentStatus>().Where(status => status != AppointmentStatus.Ready)];

    private static decimal Number(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    private static Appointment Scheduled() =>
        new(Guid.NewGuid(), VeterinarianId, AdministratorId, Now, 30, "Limping", Now);

    private static Appointment Ready()
    {
        var appointment = Scheduled();
        var administrator = new TransitionActor(Role.Administrator, AdministratorId);
        var veterinarian = new TransitionActor(Role.Veterinarian, VeterinarianId);
        var facts = new TransitionFacts("Otitis", 1, 0, 0m);
        appointment.ChangeStatus(AppointmentStatus.CheckedIn, administrator, null, facts);
        appointment.ChangeStatus(AppointmentStatus.InProgress, veterinarian, null, facts);
        appointment.ChangeStatus(AppointmentStatus.Ready, veterinarian, null, facts);
        return appointment;
    }
}
