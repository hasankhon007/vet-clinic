using VetClinic.Domain.Pets;

namespace VetClinic.Application.Pets;

public sealed class SearchPetsHandler(IPetStore pets)
{
    public Task<IReadOnlyList<PetDetails>> HandleAsync(
        string? search, Guid? ownerId, CancellationToken cancellationToken)
    {
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        return pets.SearchAsync(text, ChipNumber.Normalize(text), ownerId, cancellationToken);
    }
}
