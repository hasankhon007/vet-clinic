namespace VetClinic.WebApi.Endpoints;

/// <param name="To">Name of the wanted status.</param>
/// <param name="Reason">Required by some transitions.</param>
public sealed record TransitionRequest(string? To, string? Reason);
