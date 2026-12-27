using VetClinic.Domain.Users;

namespace VetClinic.Domain.Tests;

public class EmployeeTests
{
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public void New_employee_is_active_and_has_the_role_of_the_account(Role role)
    {
        var account = Account(role);

        var employee = new Employee("Ann Lee", account);

        Assert.True(employee.IsActive);
        Assert.Equal(role, employee.Role);
        Assert.Equal(account.Id, employee.UserId);
    }

    [Fact]
    public void Veterinarian_keeps_the_specialization()
    {
        var employee = new Employee("Ann Lee", Account(Role.Veterinarian), "Surgery");

        Assert.Equal("Surgery", employee.Specialization);
    }

    [Fact]
    public void Administrator_with_a_specialization_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Employee("Ann Lee", Account(Role.Administrator), "Surgery"));
    }

    [Fact]
    public void Employee_for_a_pet_owner_account_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Employee("Ann Lee", Account(Role.PetOwner)));
    }

    [Fact]
    public void Update_changes_name_and_specialization_only()
    {
        var account = Account(Role.Veterinarian);
        var employee = new Employee("Ann Lee", account, "Surgery");

        employee.Update(" Ann Park ", "  ");

        Assert.Equal("Ann Park", employee.FullName);
        Assert.Null(employee.Specialization);
        Assert.Equal(Role.Veterinarian, employee.Role);
        Assert.Equal(account.Id, employee.UserId);
        Assert.True(employee.IsActive);
    }

    [Theory]
    [InlineData("Ann Park", "Surgery")]
    [InlineData("  ", null)]
    public void Invalid_update_is_rejected_and_changes_nothing(string fullName, string? specialization)
    {
        var employee = new Employee("Ann Lee", Account(Role.Administrator));

        Assert.ThrowsAny<ArgumentException>(() => employee.Update(fullName, specialization));
        Assert.Equal("Ann Lee", employee.FullName);
        Assert.Null(employee.Specialization);
    }

    // BR-20
    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.Veterinarian)]
    public void Deactivated_employee_is_no_longer_active(Role role)
    {
        var employee = new Employee("Ann Lee", Account(role));

        employee.Deactivate();

        Assert.False(employee.IsActive);
    }

    private static User Account(Role role) => new("ann@example.com", "hash", role);
}
