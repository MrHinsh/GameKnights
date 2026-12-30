using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// The three architecture styles the code is built to, each proved here so a breach fails the build:
/// Screaming Architecture (the layout names the club's capabilities, not technical layers), Hexagonal
/// (the cores use no infrastructure: databases, web, HTTP, mail or cloud packages stay in adapters) and
/// Modular Monolith (a module reaches another only through its .Contracts project).
/// </summary>
public class ArchitectureStyleTests
{
    private static readonly string[] Capabilities = BoundaryTests.Capabilities;

    /// <summary>Infrastructure: what an adapter may use and a core may not.</summary>
    private static readonly string[] Infrastructure =
    [
        "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite", "Microsoft.AspNetCore",
        "System.Net.Http", "System.Net.Mail", "MailKit", "MimeKit", "Azure", "ModelContextProtocol", "Microsoft.Extensions.Hosting",
    ];

    /// <summary>Folder and namespace names that describe a technical layer instead of what the club does.</summary>
    private static readonly string[] TechnicalNames =
        ["Controllers", "Services", "Repositories", "Models", "Infrastructure", "Helpers", "Utils", "Managers", "Entities", "Dtos"];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GameKnights.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("GameKnights.slnx not found above the test output.");
    }

    private static string Src => Path.Combine(RepoRoot(), "src");

    public static TheoryData<string> CapabilityNames() => [.. Capabilities];

    // ---- Hexagonal: what a request has read ----

    /// <summary>
    /// #45: only adapters (the Data folders) read through RequestReads, so no screen or use case knows of it, and only the
    /// API's requests turn it on, so background work and the club import read what is stored.
    /// </summary>
    [Fact]
    public void Hexagonal_only_repositories_use_the_requests_reads_and_only_API_requests_turn_them_on()
    {
        var uses = Directory.GetFiles(Src, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(Src, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/obj/", StringComparison.Ordinal) && !f.Contains("/bin/", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(Path.Combine(Src, f)).Contains("RequestReads", StringComparison.Ordinal))
            .Where(f => !f.Contains("/Data/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["Hosts/GameKnights.Host/Persistence/Database.cs", "Hosts/GameKnights.Host/RequestOrigin.cs"], uses);
        Assert.DoesNotContain(".Begin()", File.ReadAllText(Path.Combine(Src, uses[0])), StringComparison.Ordinal);
    }

    // ---- Screaming Architecture ----

    [Fact]
    public void Screaming_the_source_tree_is_the_clubs_capabilities()
    {
        var expected = Capabilities.Append("Hosts").Append("SharedKernel").ToHashSet();
        var top = Directory.GetDirectories(Src).Select(Path.GetFileName).OfType<string>().ToHashSet();
        Assert.True(top.SetEquals(expected),
            $"src holds {string.Join(", ", top.Order())}; it should hold one folder per capability plus Hosts and SharedKernel.");
        foreach (var capability in Capabilities)
        {
            Assert.True(File.Exists(Path.Combine(Src, capability, $"GameKnights.{capability}", $"GameKnights.{capability}.csproj")),
                $"src/{capability} has no core project GameKnights.{capability}.");
        }
    }

    [Fact]
    public void Screaming_no_folder_is_named_after_a_technical_layer()
    {
        var bad = Directory.GetDirectories(Src, "*", SearchOption.AllDirectories)
            .Where(d => !d.Contains($"{Path.DirectorySeparatorChar}bin", StringComparison.Ordinal) && !d.Contains($"{Path.DirectorySeparatorChar}obj", StringComparison.Ordinal))
            .Where(d => TechnicalNames.Contains(Path.GetFileName(d)))
            .Select(d => Path.GetRelativePath(Src, d))
            .ToList();
        Assert.True(bad.Count == 0, $"Folders named after a technical layer: {string.Join(", ", bad)}. Name them for what the club does.");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Screaming_every_type_in_a_core_lives_under_its_capabilitys_name(string capability)
    {
        var stray = Assembly.Load($"GameKnights.{capability}").GetTypes()
            .Where(t => t.Namespace is not null && !t.Namespace.StartsWith($"GameKnights.{capability}", StringComparison.Ordinal)
                && !t.Namespace.StartsWith("Microsoft.", StringComparison.Ordinal) && !t.Namespace.StartsWith("System.", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();
        Assert.True(stray.Count == 0, $"GameKnights.{capability} holds types outside its capability's name: {string.Join(", ", stray)}");
    }

    // ---- Hexagonal ----

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Hexagonal_a_cores_domain_and_use_cases_use_no_infrastructure(string capability)
    {
        foreach (var layer in new[] { "Domain", "Application" })
        {
            var result = Types.InAssembly(Assembly.Load($"GameKnights.{capability}"))
                .That().ResideInNamespace($"GameKnights.{capability}.{layer}")
                .ShouldNot().HaveDependencyOnAny(Infrastructure)
                .GetResult();
            Assert.True(result.IsSuccessful, $"{capability}.{layer} uses infrastructure: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Hexagonal_contracts_the_shared_kernel_core_and_policy_options_reference_no_infrastructure_package()
    {
        // Policy options (how games are chosen, how tables are built and placed) are rules, so they are cores.
        // Adapter options (BGG over HTTP, email, sign-in, SignalR, Data Protection) are the infrastructure itself.
        var policies = BoundaryTests.Options.Keys.Where(o => o.StartsWith("GameKnights.Selection.", StringComparison.Ordinal) || o.StartsWith("GameKnights.Seating.", StringComparison.Ordinal));
        var cores = Capabilities.Select(c => $"GameKnights.{c}.Contracts")
            .Concat(policies);
        foreach (var core in cores)
        {
            var bad = Assembly.Load(core).GetReferencedAssemblies().Select(a => a.Name!)
                .Where(n => Infrastructure.Any(i => n == i || n.StartsWith(i + ".", StringComparison.Ordinal)))
                .ToList();
            Assert.True(bad.Count == 0, $"{core} references infrastructure: {string.Join(", ", bad)}. Put it behind a port in an adapter.");
        }

        // The shared kernel's own adapters (Data: the outbox base; Api: HTTP results) may; the rest may not.
        var kernel = Types.InAssembly(Assembly.Load("GameKnights.SharedKernel"))
            .That().DoNotResideInNamespace("GameKnights.SharedKernel.Data")
            .And().DoNotResideInNamespace("GameKnights.SharedKernel.Api")
            .ShouldNot().HaveDependencyOnAny(Infrastructure)
            .GetResult();
        Assert.True(kernel.IsSuccessful, $"The shared kernel's core uses infrastructure: {string.Join(", ", kernel.FailingTypeNames ?? [])}");
    }

    // ---- Modular Monolith ----

    /// <summary>
    /// The host starts every module, so it references their cores; its screens still meet a module only through its Contracts.
    /// A selection mode is an option with a project of its own, not a core, so a screen may use its phase names.
    /// </summary>
    [Fact]
    public void Modular_an_API_screen_uses_no_modules_core()
    {
        var cores = Capabilities.SelectMany(c => Assembly.Load($"GameKnights.{c}").GetTypes().Select(t => t.Namespace).OfType<string>()
                .Where(n => n.StartsWith($"GameKnights.{c}.", StringComparison.Ordinal))).Distinct().ToArray();
        Assert.Contains("GameKnights.Membership.Api", cores);
        Assert.DoesNotContain(cores, n => n.Contains(".Contracts", StringComparison.Ordinal));

        var screens = Types.InAssembly(Assembly.Load("GameKnights.Api")).That().ResideInNamespace("GameKnights.Api.Screens");
        Assert.NotEmpty(screens.GetTypes());
        var result = screens.ShouldNot().HaveDependencyOnAny(cores).GetResult();
        Assert.True(result.IsSuccessful, $"These screens use a module's core, not its Contracts: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Modular_a_module_references_another_module_only_through_its_Contracts_project()
    {
        var breaches = new List<string>();
        foreach (var capability in Capabilities)
        {
            // Front ends (.Razor, .Mcp) reach the app through the API client; BoundaryTests checks them by the front-end rule.
            foreach (var project in Directory.GetFiles(Path.Combine(Src, capability), "*.csproj", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith(".Razor.csproj", StringComparison.Ordinal) && !p.EndsWith(".Mcp.csproj", StringComparison.Ordinal)))
            {
                var references = XDocument.Load(project).Descendants("ProjectReference")
                    .Select(r => (string?)r.Attribute("Include"))
                    .OfType<string>()
                    .Select(i => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, i.Replace('\\', Path.DirectorySeparatorChar))));
                foreach (var reference in references)
                {
                    var relative = Path.GetRelativePath(Src, reference).Split(Path.DirectorySeparatorChar);
                    var owner = relative[0];
                    if (owner == capability || owner == "SharedKernel")
                    {
                        continue;
                    }

                    if (!Capabilities.Contains(owner) || !Path.GetFileNameWithoutExtension(reference).EndsWith(".Contracts", StringComparison.Ordinal))
                    {
                        breaches.Add($"{Path.GetFileName(project)} -> {Path.GetFileName(reference)}");
                    }
                }
            }
        }

        Assert.True(breaches.Count == 0, $"Modules reach past another module's Contracts: {string.Join("; ", breaches)}");
    }
}