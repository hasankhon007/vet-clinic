using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class AppointmentTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid PetId = Guid.NewGuid();
    private static readonly Guid VeterinarianId = Guid.NewGuid();
    private static readonly Guid AdministratorId = Guid.NewGuid();

    [Fact]
    public void New_appointment_is_scheduled_with_its_times_in_UTC_and_no_medical_record()
    {
        var start = new DateTimeOffset(2030, 1, 7, 15, 0, 0, TimeSpan.FromHours(5));

        var appointment = new Appointment(PetId, VeterinarianId, AdministratorId, start, 45, " Limping ", Now);

        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.True(appointment.MayBeRescheduled);
        Assert.Equal((PetId, VeterinarianId, AdministratorId),
            (appointment.PetId, appointment.VeterinarianId, appointment.AdministratorId));
        Assert.Equal((Now.AddHours(1), TimeSpan.Zero), (appointment.StartTime, appointment.StartTime.Offset));
        Assert.Equal((Now.AddMinutes(105), TimeSpan.Zero), (appointment.EndTime, appointment.EndTime.Offset));
        Assert.Equal("Limping", appointment.Complaint);
        Assert.Equal((null, null, null, null),
            (appointment.Weight, appointment.Anamnesis, appointment.ExaminationNotes, appointment.Diagnosis));
    }

    // BR-5
    [Fact]
    public void Appointment_may_start_now_but_not_earlier()
    {
        Assert.Equal(Now, Book(Now).StartTime);
        Assert.Throws<ArgumentOutOfRangeException>(() => Book(Now.AddTicks(-1)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    public void Duration_must_be_positive(int minutes, bool expected) =>
        Assert.Equal(expected, Appointment.IsValidDuration(Now, minutes));

    [Fact]
    public void Duration_that_ends_after_the_last_possible_date_is_not_valid() =>
        Assert.False(Appointment.IsValidDuration(DateTimeOffset.MaxValue.AddMinutes(-29), 30));

    [Fact]
    public void Rescheduling_changes_the_end_with_the_start_and_the_duration()
    {
        var appointment = Book(Now.AddHours(1));
        var other = Guid.NewGuid();

        appointment.Reschedule(other, Now.AddHours(2), 20, " Coughing ", Now);

        Assert.Equal((other, Now.AddHours(2), 20, Now.AddMinutes(140), "Coughing"),
            (appointment.VeterinarianId, appointment.StartTime, appointment.DurationMinutes, appointment.EndTime,
                appointment.Complaint));
    }

    // A6
    [Fact]
    public void Start_that_has_passed_can_be_kept_but_not_moved_within_the_past()
    {
        var appointment = Book(Now.AddHours(1));
        var later = Now.AddHours(3);

        appointment.Reschedule(VeterinarianId, Now.AddHours(1), 60, "Limping", later);

        Assert.Equal(60, appointment.DurationMinutes);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => appointment.Reschedule(VeterinarianId, Now.AddHours(2), 60, "Limping", later));
    }

    // BR-1
    [Fact]
    public void Status_changes_only_when_the_state_machine_allows_it()
    {
        var appointment = Book(Now.AddHours(1));
        var administrator = new TransitionActor(Role.Administrator, AdministratorId);
        var veterinarian = new TransitionActor(Role.Veterinarian, VeterinarianId);
        var facts = new TransitionFacts(null, 0, 0, 0m);

        var forbidden = appointment.ChangeStatus(AppointmentStatus.CheckedIn, veterinarian, null, facts);
        var unlisted = appointment.ChangeStatus(AppointmentStatus.Closed, administrator, null, facts);

        Assert.Equal(TransitionOutcome.Forbidden, forbidden.Outcome);
        Assert.Equal(TransitionOutcome.NotListed, unlisted.Outcome);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);

        var allowed = appointment.ChangeStatus(AppointmentStatus.CheckedIn, administrator, null, facts);

        Assert.Equal(TransitionOutcome.Allowed, allowed.Outcome);
        Assert.Equal(AppointmentStatus.CheckedIn, appointment.Status);
    }

    [Theory]
    [InlineData(1, 0, "Coughing")]
    [InlineData(1, 30, " ")]
    [InlineData(-1, 30, "Coughing")]
    public void Invalid_rescheduling_is_rejected_and_changes_nothing(int startsInHours, int minutes, string complaint)
    {
        var appointment = Book(Now.AddHours(2));

        Assert.ThrowsAny<ArgumentException>(() => appointment.Reschedule(
            Guid.NewGuid(), Now.AddHours(startsInHours), minutes, complaint, Now));
        Assert.Equal((VeterinarianId, Now.AddHours(2), 30, "Limping"),
            (appointment.VeterinarianId, appointment.StartTime, appointment.DurationMinutes, appointment.Complaint));
    }

    // BR-6
    [Fact]
    public void Only_the_assigned_veterinarian_may_change_the_medical_record_and_only_in_progress()
    {
        foreach (var status in Enum.GetValues<AppointmentStatus>())
        {
            Assert.Equal(
                status == AppointmentStatus.InProgress ? MedicalRecordAccess.Allowed : MedicalRecordAccess.NotInProgress,
                Check(status, new(Role.Veterinarian, VeterinarianId)));
            Assert.Equal(MedicalRecordAccess.NotAssigned, Check(status, new(Role.Veterinarian, Guid.NewGuid())));
            Assert.Equal(MedicalRecordAccess.NotAssigned, Check(status, new(Role.Administrator, AdministratorId)));
            Assert.Equal(MedicalRecordAccess.NotAssigned, Check(status, new(Role.Administrator, VeterinarianId)));
            Assert.Equal(MedicalRecordAccess.NotAssigned, Check(status, new(Role.PetOwner, null)));
        }

        static MedicalRecordAccess Check(AppointmentStatus status, TransitionActor actor) =>
            Appointment.CheckMedicalRecordAccess(status, VeterinarianId, actor);
    }

    [Fact]
    public void Medical_fields_are_trimmed_and_replaced_and_blank_ones_become_empty()
    {
        var appointment = InProgress();

        appointment.UpdateMedicalRecord(Veterinarian, 4.25m, " Limps ", " Swollen paw ", " Sprain ");

        Assert.Equal((4.25m, "Limps", "Swollen paw", "Sprain"), MedicalFields(appointment));

        appointment.UpdateMedicalRecord(Veterinarian, null, null, " ", "Fracture");

        Assert.Equal((null, null, null, "Fracture"), MedicalFields(appointment));
    }

    [Fact]
    public void Refused_or_invalid_medical_record_changes_nothing()
    {
        var scheduled = Book(Now.AddHours(1));
        var inProgress = InProgress();
        var other = new TransitionActor(Role.Veterinarian, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(
            () => scheduled.UpdateMedicalRecord(Veterinarian, 4m, "Limps", "Swollen paw", "Sprain"));
        Assert.Throws<InvalidOperationException>(
            () => inProgress.UpdateMedicalRecord(other, 4m, "Limps", "Swollen paw", "Sprain"));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => inProgress.UpdateMedicalRecord(Veterinarian, 0m, "Limps", "Swollen paw", "Sprain"));
        Assert.Equal((null, null, null, null), MedicalFields(scheduled));
        Assert.Equal((null, null, null, null), MedicalFields(inProgress));
    }

    private static TransitionActor Veterinarian => new(Role.Veterinarian, VeterinarianId);

    private static (decimal?, string?, string?, string?) MedicalFields(Appointment appointment) =>
        (appointment.Weight, appointment.Anamnesis, appointment.ExaminationNotes, appointment.Diagnosis);

    private static Appointment InProgress()
    {
        var appointment = Book(Now.AddHours(1));
        var facts = new TransitionFacts(null, 0, 0, 0m);
        appointment.ChangeStatus(
            AppointmentStatus.CheckedIn, new TransitionActor(Role.Administrator, AdministratorId), null, facts);
        appointment.ChangeStatus(AppointmentStatus.InProgress, Veterinarian, null, facts);
        return appointment;
    }

    private static Appointment Book(DateTimeOffset start) =>
        new(PetId, VeterinarianId, AdministratorId, start, 30, "Limping", Now);
}
