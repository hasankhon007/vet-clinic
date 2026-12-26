using VetClinic.Domain.Appointments;
using VetClinic.Domain.Catalog;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class PrescriptionTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Veterinarian = Guid.NewGuid();
    private static readonly TransitionActor Assigned = new(Role.Veterinarian, Veterinarian);

    [Fact]
    public void Prescription_of_the_appointment_has_the_medication_and_trimmed_instructions()
    {
        var appointment = InProgress();
        var medication = Medication();

        var prescription = appointment.AddPrescription(Assigned, medication, " 1 tablet ", " twice a day ", 1);

        Assert.Equal(
            (appointment.Id, medication.Id, "1 tablet", "twice a day", 1),
            (prescription.AppointmentId, prescription.MedicationId, prescription.Dosage, prescription.Frequency,
                prescription.DurationDays));
    }

    // BR-22
    [Fact]
    public void Prescription_keeps_the_name_and_dosage_form_it_was_written_with()
    {
        var appointment = InProgress();
        var medication = Medication();
        var prescription = appointment.AddPrescription(Assigned, medication, "1 tablet", "daily", 5);

        medication.Update("AMX", "Amoxiclav", "Syrup", 1m, 2m);
        appointment.ChangePrescription(Assigned, prescription, "2 ml", "weekly", 7);

        Assert.Equal(("Amoxicillin", "Tablet"), (prescription.MedicationName, prescription.DosageForm));
    }

    // BR-17
    [Fact]
    public void Inactive_medication_cannot_be_prescribed()
    {
        var medication = Medication();
        medication.Deactivate();

        Assert.Throws<InvalidOperationException>(
            () => InProgress().AddPrescription(Assigned, medication, "1 tablet", "daily", 5));
    }

    [Theory]
    [InlineData(" ", "daily", 5)]
    [InlineData("1 tablet", "", 5)]
    [InlineData("1 tablet", "daily", 0)]
    [InlineData("1 tablet", "daily", -1)]
    public void Blank_instructions_or_a_course_of_no_days_are_refused_and_change_nothing(
        string dosage, string frequency, int durationDays)
    {
        var appointment = InProgress();
        var prescription = appointment.AddPrescription(Assigned, Medication(), "2 ml", "weekly", 7);

        Assert.ThrowsAny<ArgumentException>(
            () => appointment.AddPrescription(Assigned, Medication(), dosage, frequency, durationDays));
        Assert.ThrowsAny<ArgumentException>(
            () => appointment.ChangePrescription(Assigned, prescription, dosage, frequency, durationDays));
        Assert.Equal(("2 ml", "weekly", 7), (prescription.Dosage, prescription.Frequency, prescription.DurationDays));
    }

    // BR-6
    [Fact]
    public void Only_the_assigned_veterinarian_may_add_and_change()
    {
        var appointment = InProgress();
        var prescription = appointment.AddPrescription(Assigned, Medication(), "2 ml", "weekly", 7);
        var other = new TransitionActor(Role.Veterinarian, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(
            () => appointment.AddPrescription(other, Medication(), "2 ml", "weekly", 7));
        Assert.Throws<InvalidOperationException>(
            () => appointment.ChangePrescription(other, prescription, "3 ml", "weekly", 7));
    }

    [Fact]
    public void Prescription_of_another_appointment_cannot_be_changed()
    {
        var prescription = InProgress().AddPrescription(Assigned, Medication(), "2 ml", "weekly", 7);

        Assert.Throws<ArgumentException>(
            () => InProgress().ChangePrescription(Assigned, prescription, "3 ml", "weekly", 7));
    }

    private static Medication Medication() => new("AMX", "Amoxicillin", "Tablet", 1m, 2m);

    private static Appointment InProgress()
    {
        var appointment = new Appointment(
            Guid.NewGuid(), Veterinarian, Guid.NewGuid(), Now.AddHours(1), 30, "Limping", Now);
        var facts = new TransitionFacts(null, 0, 0, 0m);
        appointment.ChangeStatus(
            AppointmentStatus.CheckedIn, new TransitionActor(Role.Administrator, Guid.NewGuid()), null, facts);
        appointment.ChangeStatus(AppointmentStatus.InProgress, Assigned, null, facts);
        return appointment;
    }
}
