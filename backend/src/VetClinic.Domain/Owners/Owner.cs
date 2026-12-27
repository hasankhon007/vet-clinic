using System.Diagnostics.CodeAnalysis;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Owners;

/// <summary>A client of the clinic, who may also have a login account (A1).</summary>
public sealed class Owner
{
    public const int MaxFullNameLength = 200;

    public Owner(string fullName, string phone, string? email = null)
    {
        Id = Guid.NewGuid();
        Update(fullName, phone, email);
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private Owner()
    {
        FullName = string.Empty;
        Phone = string.Empty;
    }

    public Guid Id { get; private set; }

    public string FullName { get; private set; }

    /// <summary>Always in the form that <see cref="PhoneNumber"/> produces.</summary>
    public string Phone { get; private set; }

    /// <summary>The contact address. It is not the address the owner signs in with.</summary>
    public string? Email { get; private set; }

    public Guid? UserId { get; private set; }

    /// <summary>Set when the owner is soft-deleted (BR-15).</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    [MemberNotNull(nameof(FullName), nameof(Phone))]
    public void Update(string fullName, string phone, string? email)
    {
        ThrowIfDeleted();
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        if (!PhoneNumber.TryNormalize(phone, out var normalized))
        {
            throw new ArgumentException("The phone number is not in international format.", nameof(phone));
        }

        FullName = fullName.Trim();
        Phone = normalized;
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }

    public void LinkLogin(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        ThrowIfDeleted();

        if (user.Role != Role.PetOwner)
        {
            throw new ArgumentException("An owner signs in with a pet owner account.", nameof(user));
        }

        if (UserId is not null)
        {
            throw new InvalidOperationException("The owner already has a login.");
        }

        UserId = user.Id;
    }

    /// <summary>Deletes the owner for good. The record stays, so that past appointments can still be read (BR-15).</summary>
    public void Delete(DateTimeOffset now)
    {
        ThrowIfDeleted();
        DeletedAt = now.ToUniversalTime();
    }

    private void ThrowIfDeleted()
    {
        if (DeletedAt is not null)
        {
            throw new InvalidOperationException("A deleted owner cannot be changed.");
        }
    }
}
