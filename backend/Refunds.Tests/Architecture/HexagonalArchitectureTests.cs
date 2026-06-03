using System.Reflection;
using NetArchTest.Rules;
using Refunds.Core;

namespace Refunds.Tests.Architecture;

/// <summary>
/// Enforces the sacred hexagonal boundary (CLAUDE.md principle 5): Refunds.Core references
/// no SDK, no Azure, no Adyen, no commercetools — only the BCL and the interfaces it defines.
/// These tests fail the build (CI runs them) if the boundary is ever violated.
/// </summary>
public class HexagonalArchitectureTests
{
    private static readonly Assembly Core = typeof(Money).Assembly;

    [Fact]
    public void Core_has_no_dependency_on_any_sdk_or_outer_layer()
    {
        var result = Types.InAssembly(Core)
            .Should()
            .NotHaveDependencyOnAny(
                "Azure",
                "Microsoft.Azure",
                "Microsoft.Extensions",
                "Adyen",
                "commercetools",
                "Newtonsoft",
                "System.Net.Http",
                "Refunds.Infrastructure",
                "Refunds.Api")
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            "Refunds.Core must not depend on any SDK or outer layer. Offending types: "
                + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Core_references_only_bcl_assemblies()
    {
        string[] allowedPrefixes = ["System", "Microsoft.CSharp", "netstandard", "mscorlib", "Refunds.Core"];

        var disallowed = Core.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => !allowedPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.True(
            disallowed.Count == 0,
            "Refunds.Core must be BCL-only. Non-BCL assembly references: " + string.Join(", ", disallowed));
    }

    [Fact]
    public void Core_abstractions_are_interfaces_in_the_abstractions_namespace()
    {
        // The ports Core owns must be interfaces (so adapters live in Infrastructure).
        var result = Types.InAssembly(Core)
            .That()
            .ResideInNamespace("Refunds.Core.Abstractions")
            .And()
            .HaveNameStartingWith("I")
            .Should()
            .BeInterfaces()
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            "Types named I* in Refunds.Core.Abstractions must be interfaces. Offending: "
                + string.Join(", ", result.FailingTypeNames ?? []));
    }
}
