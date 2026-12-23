using System.Reflection;

namespace VetClinic.Domain.Tests;

public class DomainDependencyTests
{
    // TASK.md section 7: Domain has no external dependencies.
    [Fact]
    public void Domain_assembly_references_only_the_base_class_library()
    {
        var references = Assembly.Load("VetClinic.Domain").GetReferencedAssemblies();

        Assert.All(references, reference => Assert.StartsWith("System.", reference.Name));
    }
}
