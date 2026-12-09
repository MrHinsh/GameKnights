using System.Reflection;

namespace GameKnights.Tests.Architecture;

/// <summary>The module rules from plan.md, checked on the compiled assemblies.</summary>
public class BoundaryTests
{
    /// <summary>Query order: a module may read only the modules before it.</summary>
    private static readonly string[] Modules = ["People", "Membership", "Games", "GameNights", "Selection", "Seating", "Notifications"];

    private static readonly string[] Layers = ["Domain", "Application", "Contracts", "Adapters"];

    private static IEnumerable<string> References(string assembly) =>
        Assembly.Load(assembly).GetReferencedAssemblies().Select(a => a.Name!);

    public static TheoryData<string> ModuleNames() => [.. Modules];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Domain_and_Application_stay_free_of_frameworks(string module)
    {
        foreach (var layer in new[] { "Domain", "Application", "Contracts" })
        {
            var bad = References($"{module}.{layer}")
                .Where(r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                         || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
                .ToList();
            Assert.True(bad.Count == 0, $"{module}.{layer} references {string.Join(", ", bad)}");
        }
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Contracts_reference_only_the_shared_kernel(string module)
    {
        var bad = Ours(References($"{module}.Contracts")).Where(r => r != "SharedKernel").ToList();
        Assert.True(bad.Count == 0, $"{module}.Contracts references {string.Join(", ", bad)}");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Modules_reach_other_modules_only_through_earlier_contracts(string module)
    {
        var position = Array.IndexOf(Modules, module);
        foreach (var layer in Layers)
        {
            foreach (var reference in Ours(References($"{module}.{layer}")))
            {
                var other = Modules.FirstOrDefault(m => reference.StartsWith(m + ".", StringComparison.Ordinal));
                if (other is null || other == module)
                {
                    continue;
                }

                Assert.True(reference == $"{other}.Contracts", $"{module}.{layer} references {reference}; only another module's Contracts are allowed.");
                Assert.True(Array.IndexOf(Modules, other) < position, $"{module}.{layer} reads {other}, which comes later in the query order.");
            }
        }
    }

    [Fact]
    public void Only_App_references_Adapters_and_Infrastructure()
    {
        var all = Modules.SelectMany(m => Layers.Select(l => $"{m}.{l}")).Append("GameKnights.Web").Append("SharedKernel");
        foreach (var assembly in all)
        {
            var bad = Ours(References(assembly))
                .Where(r => r.StartsWith("Infrastructure.", StringComparison.Ordinal)
                         || (r.EndsWith(".Adapters", StringComparison.Ordinal) && r != "SharedKernel.Adapters"))
                .ToList();
            Assert.True(bad.Count == 0, $"{assembly} references {string.Join(", ", bad)}");
        }
    }

    [Fact]
    public void Web_references_no_module()
    {
        var bad = Ours(References("GameKnights.Web")).Where(r => Modules.Any(m => r.StartsWith(m + ".", StringComparison.Ordinal))).ToList();
        Assert.True(bad.Count == 0, $"Web references {string.Join(", ", bad)}");
    }

    private static IEnumerable<string> Ours(IEnumerable<string> references) =>
        references.Where(r => r == "SharedKernel" || r == "GameKnights.Web" || r.StartsWith("SharedKernel.", StringComparison.Ordinal)
            || r.StartsWith("Infrastructure.", StringComparison.Ordinal)
            || Modules.Any(m => r.StartsWith(m + ".", StringComparison.Ordinal)));
}
