namespace VetClinic.WebApi.Endpoints;

public sealed record PetHistoryResponse(
    IReadOnlyList<PetHistoryAppointmentResponse> Appointments,
    IReadOnlyList<PetHistoryWeightResponse> Weights,
    IReadOnlyList<PetHistoryVaccinationResponse> Vaccinations);
