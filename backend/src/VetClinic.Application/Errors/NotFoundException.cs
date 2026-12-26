namespace VetClinic.Application.Errors;

/// <summary>The record does not exist, or the user may not know that it does. Answered with 404.</summary>
public sealed class NotFoundException(string message) : Exception(message);
