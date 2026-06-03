using System.Reflection;
using System.Runtime.CompilerServices;
using Refunds.Core;

namespace Refunds.Tests.Architecture;

/// <summary>
/// Enforces CLAUDE.md principle 4: money is integer minor units + explicit currency; floats
/// are banned. This reflection-based test fails the build if any Refunds.Core type stores an
/// amount as <c>float</c>/<c>double</c>/<c>decimal</c> (or a nullable thereof). Quantities are
/// integers and amounts are <see cref="Money"/>, so no floating/decimal member is ever legal.
/// </summary>
public class MoneyRuleTests
{
    private static readonly Type[] BannedNumericTypes =
    [
        typeof(float), typeof(double), typeof(decimal),
        typeof(float?), typeof(double?), typeof(decimal?),
    ];

    [Fact]
    public void No_core_type_stores_an_amount_as_float_double_or_decimal()
    {
        var core = typeof(Money).Assembly;
        var violations = new List<string>();

        const BindingFlags flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        foreach (var type in core.GetTypes())
        {
            // Skip compiler-generated scaffolding (closures, anonymous types, etc.).
            if (type.GetCustomAttribute<CompilerGeneratedAttribute>() is not null)
            {
                continue;
            }

            foreach (var field in type.GetFields(flags))
            {
                if (Array.Exists(BannedNumericTypes, b => b == field.FieldType))
                {
                    violations.Add($"{type.FullName}.{field.Name} : {field.FieldType.Name} (field)");
                }
            }

            foreach (var prop in type.GetProperties(flags))
            {
                if (Array.Exists(BannedNumericTypes, b => b == prop.PropertyType))
                {
                    violations.Add($"{type.FullName}.{prop.Name} : {prop.PropertyType.Name} (property)");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Money must be integer minor units; float/double/decimal members are banned in Core.\n"
                + string.Join("\n", violations));
    }
}
