using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class UserTests
{
    [Fact]
    public void New_user_stores_the_email_trimmed_and_in_lower_case()
    {
        var user = new User("  Ann.Lee@Example.COM ", "hash", Role.PetOwner);

        Assert.Equal("ann.lee@example.com", user.Email);
    }
}
