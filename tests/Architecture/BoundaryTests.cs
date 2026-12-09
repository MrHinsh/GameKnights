using System.Reflection;
using NetArchTest.Rules;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// The layout rules from docs/design.md (Project layout) and the constitution's Architecture Rules,
/// checked on the compiled assemblies: one project per capability with its layers kept apart by
/// namespace, options in their own projects, and only the Host wiring options in.
/// </summary>
public class BoundaryTests
{
    /// <summary>Query order: a capability may read only the capabilities before it.</summary>
    private static readonly string[] Capabilities = ["People", "Membership", "Library", "GameNights", "Selection", "Seating", "Notifications"];

    /// <summary>
    /// Every option project and the capabilities it may reference. Options build against their
    /// capability's Slots project once it exists (step B); until then they use the capability itself.
    /// The Games capability is not yet split from Library, so Games.* options plug into Library.
    /// The one Data Protection links option serves GameNights, Seating, Membership and Notifications
    /// (docs/design.md, extension points).
    /// </summary>
    private static readonly Dictionary<string, string[]> Options = new()
    {
        ["GameKnights.Games.Reference.Bgg"] = ["Library"],
        ["GameKnights.Games.Reference.Recorded"] = ["Library"],
        ["GameKnights.GameNights.Links.DataProtection"] = ["GameNights", "Seating", "Membership"],
        ["GameKnights.Notifications.Channels.Email"] = ["Notifications"],
        ["GameKnights.SharedKernel.LiveUpdates.SignalR"] = [],
    };

    private static readonly string[] InnerLayers = ["Domain", "Application", "Data", "Endpoints"];

    private const string SharedKernel = "GameKnights.SharedKernel";
    private const string Web = "GameKnights.Web";
    private const string Host = "GameKnights.Host";

    private static string AssemblyOf(string capability) => $"GameKnights.{capability}";

    private static string ContractsOf(string capability) => $"GameKnights.{capability}.Contracts";

    private static Assembly Load(string name) => Assembly.Load(name);

    private static IEnumerable<string> References(string assembly) =>
        Load(assembly).GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith("GameKnights.", StringComparison.Ordinal));

    private static string Failing(NetArchTest.Rules.TestResult result) =>
        string.Join(", ", result.FailingTypeNames ?? []);

    public static TheoryData<string> CapabilityNames() => [.. Capabilities];

    public static TheoryData<string> OptionNames() => [.. Options.Keys];

    [Fact]
    public void Every_option_project_is_listed()
    {
        var host = References(Host).Where(r => r.Count(c => c == '.') >= 3).ToList();
        var unknown = host.Where(r => !Options.ContainsKey(r)).ToList();
        Assert.True(unknown.Count == 0, $"Host references option projects this test does not know: {string.Join(", ", unknown)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Domain_Application_and_Contracts_stay_free_of_frameworks(string capability)
    {
        foreach (var layer in new[] { "Domain", "Application", "Contracts" })
        {
            var assembly = layer == "Contracts" ? ContractsOf(capability) : AssemblyOf(capability);
            var result = Types.InAssembly(Load(assembly))
                .That().ResideInNamespace($"GameKnights.{capability}.{layer}")
                .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
                .GetResult();
            Assert.True(result.IsSuccessful, $"{capability}.{layer} uses a framework: {Failing(result)}");
        }
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Domain_depends_on_no_other_layer(string capability)
    {
        var result = Types.InAssembly(Load(AssemblyOf(capability)))
            .That().ResideInNamespace($"GameKnights.{capability}.Domain")
            .ShouldNot().HaveDependencyOnAny(
                $"GameKnights.{capability}.Application",
                $"GameKnights.{capability}.Data",
                $"GameKnights.{capability}.Endpoints")
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability}.Domain depends on an outer layer: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Application_does_not_depend_on_Data_or_Endpoints(string capability)
    {
        var result = Types.InAssembly(Load(AssemblyOf(capability)))
            .That().ResideInNamespace($"GameKnights.{capability}.Application")
            .ShouldNot().HaveDependencyOnAny($"GameKnights.{capability}.Data", $"GameKnights.{capability}.Endpoints")
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability}.Application depends on Data or Endpoints: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Contracts_depend_only_on_the_shared_kernel(string capability)
    {
        var forbidden = Capabilities.SelectMany(c => InnerLayers.Select(l => $"GameKnights.{c}.{l}")).ToArray();
        Assert.All(References(ContractsOf(capability)), r =>
            Assert.True(r == SharedKernel || Capabilities.Any(c => ContractsOf(c) == r), $"{capability}.Contracts references {r}"));
        var result = Types.InAssembly(Load(ContractsOf(capability)))
            .That().ResideInNamespace($"GameKnights.{capability}.Contracts")
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability}.Contracts reaches beyond the shared kernel: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Capabilities_reach_earlier_capabilities_only_through_their_Contracts(string capability)
    {
        var position = Array.IndexOf(Capabilities, capability);
        foreach (var reference in References(AssemblyOf(capability)))
        {
            Assert.True(reference == SharedKernel || Capabilities.Any(c => ContractsOf(c) == reference),
                $"{capability} references {reference}; a capability references only Contracts projects and the shared kernel.");
            if (reference == SharedKernel || reference == ContractsOf(capability))
            {
                continue;
            }

            var other = reference["GameKnights.".Length..^".Contracts".Length];
            Assert.True(Array.IndexOf(Capabilities, other) < position, $"{capability} reads {other}, which comes later in the query order.");
        }

        var otherInternals = Capabilities.Where(c => c != capability)
            .SelectMany(c => InnerLayers.Select(l => $"GameKnights.{c}.{l}"))
            .ToArray();
        var result = Types.InAssembly(Load(AssemblyOf(capability)))
            .ShouldNot().HaveDependencyOnAny(otherInternals)
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability} uses another capability beyond its Contracts: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(OptionNames))]
    public void Options_reference_only_their_capability_and_the_shared_kernel(string option)
    {
        var allowed = Options[option].Select(c => AssemblyOf(c) + ".Contracts").Append(SharedKernel).ToHashSet();
        var bad = References(option).Where(r => !allowed.Contains(r)).ToList();
        Assert.True(bad.Count == 0, $"{option} references {string.Join(", ", bad)}");

        var data = Capabilities.Select(c => $"GameKnights.{c}.Data").Append($"{SharedKernel}.Data").ToArray();
        var result = Types.InAssembly(Load(option)).ShouldNot().HaveDependencyOnAny(data).GetResult();
        Assert.True(result.IsSuccessful, $"{option} uses a capability's Data: {Failing(result)}");
    }

    [Fact]
    public void Only_the_Host_references_options()
    {
        var everythingElse = Capabilities.Select(AssemblyOf).Concat(Options.Keys).Append(Web).Append(SharedKernel);
        foreach (var assembly in everythingElse)
        {
            var bad = References(assembly).Where(Options.ContainsKey).ToList();
            Assert.True(bad.Count == 0, $"{assembly} references {string.Join(", ", bad)}");
        }
    }

    [Fact]
    public void Nothing_but_the_tests_references_the_Host()
    {
        var everythingElse = Capabilities.Select(AssemblyOf).Concat(Options.Keys).Append(Web).Append(SharedKernel);
        foreach (var assembly in everythingElse)
        {
            Assert.DoesNotContain(Host, References(assembly));
        }
    }

    [Fact]
    public void Web_references_no_capability()
    {
        var bad = References(Web).Where(r => Capabilities.Any(c => AssemblyOf(c) == r)).ToList();
        Assert.True(bad.Count == 0, $"Web references {string.Join(", ", bad)}");
    }

    [Fact]
    public void Shared_kernel_references_nothing_of_ours()
    {
        Assert.Empty(References(SharedKernel));
    }
}
