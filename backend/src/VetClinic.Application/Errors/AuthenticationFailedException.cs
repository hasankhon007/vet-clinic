namespace VetClinic.Application.Errors;

/// <summary>The user could not be signed in. Answered with 401.</summary>
public sealed class AuthenticationFailedException(string message) : Exception(message);
