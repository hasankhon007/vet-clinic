using VetClinic.Domain.Owners;

namespace VetClinic.Application.Owners;

public sealed class SearchOwnersHandler(IOwnerStore owners)
{
    public Task<IReadOnlyList<OwnerDetails>> HandleAsync(string? search, CancellationToken cancellationToken)
    {
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        PhoneNumber.TryNormalize(text, out var phone);

        return owners.SearchAsync(text, phone, cancellationToken);
    }
}
