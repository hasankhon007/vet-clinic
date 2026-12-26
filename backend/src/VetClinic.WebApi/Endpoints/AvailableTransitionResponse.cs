namespace VetClinic.WebApi.Endpoints;

/// <param name="To">The status to send to the transitions endpoint.</param>
public sealed record AvailableTransitionResponse(string To, bool RequiresReason);
