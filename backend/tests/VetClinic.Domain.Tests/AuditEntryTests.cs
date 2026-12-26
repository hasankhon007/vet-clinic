using VetClinic.Domain.Audit;

namespace VetClinic.Domain.Tests;

// BR-2
public class AuditEntryTests
{
    private static readonly DateTimeOffset Time = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Entry_keeps_what_it_is_given_with_its_time_in_UTC()
    {
        var (appointmentId, userId) = (Guid.NewGuid(), Guid.NewGuid());

        var entry = new AuditEntry(
            appointmentId, userId, Time.ToOffset(TimeSpan.FromHours(5)), AuditAction.StatusChanged, "Ready", "InProgress", " Wrong item ");

        Assert.Equal((appointmentId, userId, AuditAction.StatusChanged), (entry.AppointmentId, entry.UserId, entry.Action));
        Assert.Equal((Time, TimeSpan.Zero), (entry.Time, entry.Time.Offset));
        Assert.Equal(("Ready", "InProgress", "Wrong item"), (entry.OldValue, entry.NewValue, entry.Reason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Blank_reason_is_stored_as_none(string? reason) => Assert.Null(Create(reason).Reason);

    [Fact]
    public void Reason_has_at_most_1000_characters()
    {
        Assert.Equal(1000, Create(new string('r', 1000)).Reason!.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(new string('r', 1001)));
    }

    [Fact]
    public void Entry_without_an_appointment_or_a_user_is_rejected()
    {
        Assert.Throws<ArgumentException>(
            () => new AuditEntry(Guid.Empty, Guid.NewGuid(), Time, AuditAction.Booked, null, "Scheduled"));
        Assert.Throws<ArgumentException>(
            () => new AuditEntry(Guid.NewGuid(), Guid.Empty, Time, AuditAction.Booked, null, "Scheduled"));
    }

    private static AuditEntry Create(string? reason) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Time, AuditAction.StatusChanged, "Ready", "InProgress", reason);
}
