namespace VetClinic.Application.Errors;

/// <summary>The user may not perform this action. Answered with 403.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
