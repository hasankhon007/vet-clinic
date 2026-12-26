namespace VetClinic.Application.Errors;

/// <summary>The request conflicts with the current state of the data. Answered with 409.</summary>
public sealed class ConflictException(string message) : Exception(message);
