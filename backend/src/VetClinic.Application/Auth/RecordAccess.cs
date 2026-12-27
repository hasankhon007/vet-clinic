using VetClinic.Domain.Users;

namespace VetClinic.Application.Auth;

/// <summary>Which client records the current user may read. Endpoints check the role; this checks the record.</summary>
public static class RecordAccess
{
    /// <summary>
    /// Null when the user is staff and reads every record. Otherwise the only owner whose records the user may read,
    /// which matches no owner for an account without an owner record.
    /// </summary>
    public static Guid? OnlyOwnerId(this ICurrentUser user) =>
        user.Role is Role.Administrator or Role.Veterinarian ? null : user.OwnerId ?? Guid.Empty;

    /// <summary>
    /// Whether the user may read a record of this owner. Staff also read deleted records (BR-15); a pet owner reads
    /// their own ones that are not deleted (A14). A refusal is answered as a missing record (BR-19).
    /// </summary>
    public static bool MayRead(this ICurrentUser user, Guid ownerId, bool isDeleted) =>
        user.OnlyOwnerId() is not { } own || (own == ownerId && !isDeleted);
}
