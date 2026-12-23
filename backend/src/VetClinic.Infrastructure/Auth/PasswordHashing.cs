using Microsoft.AspNetCore.Identity;
using VetClinic.Application.Auth;

namespace VetClinic.Infrastructure.Auth;

internal sealed class PasswordHashing : IPasswordHashing
{
    // The hasher does not read the user object that its API asks for.
    private static readonly object NoUser = new();

    private readonly PasswordHasher<object> _hasher = new();

    public PasswordHashing() => DummyHash = Hash(Guid.NewGuid().ToString());

    public string DummyHash { get; }

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Matches(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(NoUser, passwordHash, password) != PasswordVerificationResult.Failed;
}
