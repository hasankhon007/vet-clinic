using VetClinic.Domain.Owners;
using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class OwnerTests
{
    [Fact]
    public void New_owner_stores_the_normalised_phone_and_has_no_login()
    {
        var owner = new Owner(" Ann Lee ", "+998 (90) 123-45-67", "  ");

        Assert.Equal("Ann Lee", owner.FullName);
        Assert.Equal("+998901234567", owner.Phone);
        Assert.Null(owner.Email);
        Assert.Null(owner.UserId);
        Assert.Null(owner.DeletedAt);
    }

    [Theory]
    [InlineData("  ", "+998901234567")]
    [InlineData("Ann Park", "901234567")]
    public void Invalid_update_is_rejected_and_changes_nothing(string fullName, string phone)
    {
        var owner = new Owner("Ann Lee", "+998900000000", "ann@example.com");

        Assert.ThrowsAny<ArgumentException>(() => owner.Update(fullName, phone, null));
        Assert.Equal("Ann Lee", owner.FullName);
        Assert.Equal("+998900000000", owner.Phone);
        Assert.Equal("ann@example.com", owner.Email);
    }

    [Fact]
    public void A_pet_owner_account_is_linked_once()
    {
        var owner = new Owner("Ann Lee", "+998901234567");
        var account = Account(Role.PetOwner);

        owner.LinkLogin(account);

        Assert.Throws<InvalidOperationException>(() => owner.LinkLogin(Account(Role.PetOwner)));
        Assert.Equal(account.Id, owner.UserId);
    }

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public void A_staff_account_is_not_linked(Role role)
    {
        var owner = new Owner("Ann Lee", "+998901234567");

        Assert.Throws<ArgumentException>(() => owner.LinkLogin(Account(role)));
        Assert.Null(owner.UserId);
    }

    // BR-15
    [Fact]
    public void Deleted_owner_keeps_its_data_and_cannot_be_changed_again()
    {
        var owner = new Owner("Ann Lee", "+998901234567");
        var deletedAt = new DateTimeOffset(2026, 1, 15, 14, 0, 0, TimeSpan.FromHours(5));

        owner.Delete(deletedAt);

        Assert.Throws<InvalidOperationException>(() => owner.Update("Ann Park", "+998900000000", null));
        Assert.Throws<InvalidOperationException>(() => owner.LinkLogin(Account(Role.PetOwner)));
        Assert.Throws<InvalidOperationException>(() => owner.Delete(deletedAt.AddDays(1)));
        Assert.Equal(("Ann Lee", "+998901234567", null), (owner.FullName, owner.Phone, owner.UserId));
        Assert.Equal((deletedAt, TimeSpan.Zero), (owner.DeletedAt!.Value, owner.DeletedAt.Value.Offset));
    }

    private static User Account(Role role) => new("ann@example.com", "hash", role);
}
