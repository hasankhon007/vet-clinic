using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetClinic.Domain.Users;

namespace VetClinic.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.Property(employee => employee.Id).ValueGeneratedNever();
        builder.Property(employee => employee.FullName).HasMaxLength(Employee.MaxFullNameLength);
        builder.Property(employee => employee.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(employee => employee.Specialization).HasMaxLength(Employee.MaxSpecializationLength);
        builder.Property(employee => employee.IsActive).HasDefaultValue(true);
        builder.HasOne<User>().WithOne().HasForeignKey<Employee>(employee => employee.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
