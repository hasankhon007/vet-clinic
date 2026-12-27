using VetClinic.Application.Auth;
using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

public sealed class SearchPetsHandler(IPetStore pets, ICurrentUser currentUser)
{
    public Task<IReadOnlyList<PetDetails>> HandleAsync(
        string? search, Guid? ownerId, CancellationToken cancellationToken)
    {
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        // A pet owner who names another owner gets nothing, whatever else is sent.
        var onlyOwnerId = currentUser.OnlyOwnerId();
        if (onlyOwnerId is not null && ownerId is not null && ownerId != onlyOwnerId)
        {
            return Task.FromResult<IReadOnlyList<PetDetails>>([]);
        }

        return pets.SearchAsync(text, ChipNumber.Normalize(text), onlyOwnerId ?? ownerId, cancellationToken);
    }
}
