namespace VetClinic.Application.Pets;

/// <summary>What the pet card shows about the visits of a pet (BR-7).</summary>
/// <param name="Appointments">Every appointment of the pet, the latest start first.</param>
/// <param name="Weights">The recorded weights, the earliest first. None from a cancelled appointment.</param>
/// <param name="Vaccinations">The latest first. None from a cancelled appointment.</param>
public sealed record PetHistory(
    IReadOnlyList<PetHistoryAppointment> Appointments,
    IReadOnlyList<PetHistoryWeight> Weights,
    IReadOnlyList<PetHistoryVaccination> Vaccinations);
