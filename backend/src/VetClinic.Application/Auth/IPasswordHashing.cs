namespace VetClinic.Application.Auth;

public interface IPasswordHashing
{
    /// <summary>A hash of no account's password, checked when there is no account so that both cases cost the same.</summary>
    string DummyHash { get; }

    string Hash(string password);

    bool Matches(string passwordHash, string password);
}
