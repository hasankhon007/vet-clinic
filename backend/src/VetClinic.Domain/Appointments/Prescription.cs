using VetClinic.Domain.Catalog;

namespace VetClinic.Domain.Appointments;

/// <summary>
/// A medication prescribed during an appointment. It does not affect the total (A11). It is added and changed through
/// <see cref="Appointment"/>, which applies BR-6.
/// </summary>
public sealed class Prescription
{
    public const int MaxDosageLength = 200;
    public const int MaxFrequencyLength = 200;

    private Prescription(Guid appointmentId, Medication medication, string dosage, string frequency, int durationDays)
    {
        // Ascends with the time of creation, so that prescriptions keep the order in which they were added.
        Id = Guid.CreateVersion7();
        AppointmentId = appointmentId;
        MedicationId = medication.Id;
        MedicationName = medication.Name;
        DosageForm = medication.DosageForm;
        SetInstructions(dosage, frequency, durationDays);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Prescription()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppointmentId { get; private set; }

    /// <summary>Does not change. To switch, remove the prescription and add another (A20).</summary>
    public Guid MedicationId { get; private set; }

    /// <summary>Copied from the price list when the prescription is added, and never changed after (BR-22).</summary>
    public string MedicationName { get; private set; } = null!;

    /// <summary>Copied like <see cref="MedicationName"/> (BR-22).</summary>
    public string DosageForm { get; private set; } = null!;

    public string Dosage { get; private set; } = null!;

    public string Frequency { get; private set; } = null!;

    /// <summary>Length of the course in days.</summary>
    public int DurationDays { get; private set; }

    internal static Prescription For(
        Guid appointmentId, Medication medication, string dosage, string frequency, int durationDays)
    {
        // BR-17
        if (!medication.IsActive)
        {
            throw new InvalidOperationException("An inactive medication cannot be prescribed.");
        }

        return new Prescription(appointmentId, medication, dosage, frequency, durationDays);
    }

    internal void SetInstructions(string dosage, string frequency, int durationDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dosage);
        ArgumentException.ThrowIfNullOrWhiteSpace(frequency);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationDays);

        Dosage = dosage.Trim();
        Frequency = frequency.Trim();
        DurationDays = durationDays;
    }
}
