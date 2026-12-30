using System.Reflection;
using GameKnights.SharedKernel.Events;
using NetArchTest.Rules;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// The layout rules from docs/archive/design.md (Project layout) and the constitution's Architecture Rules,
/// checked on the compiled assemblies: each capability's core project with its layers kept apart by
/// namespace and a Contracts project shared across the API; options in their own projects; front ends
/// that reach the app only through GameKnights.Api.Client and share parts through GameKnights.Screens; and only the hosts wiring options in.
/// </summary>
public class BoundaryTests
{
    /// <summary>Query order: a capability may read only the capabilities before it.</summary>
    internal static readonly string[] Capabilities = ["People", "Membership", "Library", "GameNights", "Selection", "Seating", "Notifications", "Stats"];

    /// <summary>
    /// Every option project and the capabilities whose Contracts it may reference. The rule is one: its
    /// own capability's Contracts and the SharedKernel. Exceptions are listed here with their reason.
    /// </summary>
    internal static readonly Dictionary<string, string[]> Options = new()
    {
        // The Games capability is not yet split from Library, so Games.* options plug into Library's Contracts.
        ["GameKnights.Games.Reference.Bgg"] = ["Library"],
        ["GameKnights.Games.Reference.Recorded"] = ["Library"],
        // Exception: the Links slot's Data Protection option sits under GameNights but signs Membership's club
        // link (IClubLinks), the one link the club shares (docs/archive/design.md, extension points).
        ["GameKnights.GameNights.Links.DataProtection"] = ["GameNights", "Membership"],
        // Where backups are kept: Azure Blob Storage (T195).
        ["GameKnights.Membership.Backups.AzureBlob"] = ["Membership"],
        ["GameKnights.Notifications.Channels.Email"] = ["Notifications"],
        ["GameKnights.Notifications.Channels.WebPush"] = ["Notifications"],
        // Sign-in options build the club's cookie through People.Contracts' IClubPrincipals, so they need no Membership.
        ["GameKnights.People.SignIn.Auth0"] = ["People"],
        ["GameKnights.People.SignIn.Development"] = ["People"],
        // Selection's options: a mode and one option per stage.
        ["GameKnights.Selection.Modes.Democracy"] = ["Selection"],
        ["GameKnights.Selection.HostSelection.Volunteer"] = ["Selection"],
        ["GameKnights.Selection.GameOffering.HostPicks"] = ["Selection"],
        ["GameKnights.Selection.ParticipantChoice.RankedChoice"] = ["Selection"],
        // Seating's options: table building strategies and placement rules.
        ["GameKnights.Seating.TableBuilding.ByHand"] = ["Seating"],
        ["GameKnights.Seating.TableBuilding.Borda"] = ["Seating"],
        ["GameKnights.Seating.TableBuilding.Stv"] = ["Seating"],
        ["GameKnights.Seating.Analyses.DemandVsSeats"] = ["Seating"],
        ["GameKnights.Seating.Analyses.ForecastTables"] = ["Seating"],
        ["GameKnights.Seating.PlacementRules.KeepApart"] = ["Seating"],
        ["GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames"] = ["Seating"],
        ["GameKnights.Seating.PlacementRules.NewcomersAtTeachingTables"] = ["Seating"],
        ["GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables"] = ["Seating"],
        // The SharedKernel's own live-updates port: no capability at all.
        ["GameKnights.SharedKernel.LiveUpdates.SignalR"] = [],
    };

    /// <summary>
    /// Options' own screens (.Razor) and AI tools (.Mcp). They are front ends, so the front-end rule
    /// checks their references; like every option, only a host may reference them.
    /// </summary>
    private static readonly string[] OptionFrontEnds =
    [
        "GameKnights.Selection.HostSelection.Volunteer.Razor",
        "GameKnights.Selection.GameOffering.HostPicks.Razor",
        "GameKnights.Selection.ParticipantChoice.RankedChoice.Razor",
        "GameKnights.Selection.Modes.Democracy.Razor",
    ];

    /// <summary>
    /// Front ends that use another front end's components, beyond Contracts, the SharedKernel and the
    /// API client. Each is listed with its reason.
    /// </summary>
    private static readonly Dictionary<string, string[]> FrontEndExceptions = new()
    {
        // The game night page shows the phase banner (Selection) and game cards (Library); a past night shows its
        // tables in the shared table view (Seating's TableCard, board 4).
        ["GameKnights.GameNights.Razor"] = ["GameKnights.Selection.Razor", "GameKnights.Library.Razor", "GameKnights.Seating.Razor"],
        // Host picks lists the host's nominations as game cards (Library).
        ["GameKnights.Selection.GameOffering.HostPicks.Razor"] = ["GameKnights.Library.Razor"],
        // The sheets Sheet view opens show this week's games as the shared game card (Library), as the board draws them (#113).
        ["GameKnights.Selection.Modes.Democracy.Razor"] = ["GameKnights.Library.Razor"],
    };

    /// <summary>
    /// The hosts: the only projects that wire options in (docs/archive/design.md, Hosts). GameKnights.Web is
    /// the screen host: it serves every .Razor project's pages, options' included.
    /// </summary>
    private static readonly string[] Hosts = ["GameKnights.Host", "GameKnights.Api", "GameKnights.Workers", "GameKnights.Web", McpHost];

    private const string ApiClient = "GameKnights.Api.Client";

    /// <summary>The shared screen parts (sheet, save bar, compact list): every front end may use them (FR-101-9).</summary>
    private const string Screens = "GameKnights.Screens";

    /// <summary>The front ends: the screen host and every .Razor and .Mcp project.</summary>
    private static IEnumerable<string> FrontEnds() =>
        OurAssemblies().Where(n => n == Web || n.EndsWith(".Razor", StringComparison.Ordinal) || n.EndsWith(".Mcp", StringComparison.Ordinal));

    private static IEnumerable<string> OurAssemblies() =>
        Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.dll").Select(Path.GetFileNameWithoutExtension).OfType<string>();

    private static bool IsContracts(string assembly) => Capabilities.Any(c => ContractsOf(c) == assembly);

    /// <summary>A capability's layers: rules, use cases, data and its API endpoints (Api/).</summary>
    private static readonly string[] InnerLayers = ["Domain", "Application", "Data", "Api"];

    private const string SharedKernel = "GameKnights.SharedKernel";
    private const string Web = "GameKnights.Web";

    /// <summary>The MCP server host: serves every .Mcp project's tools, as Web serves every .Razor project.</summary>
    private const string McpHost = "GameKnights.Mcp";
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
                $"GameKnights.{capability}.Api")
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability}.Domain depends on an outer layer: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Application_does_not_depend_on_Data_or_Api(string capability)
    {
        var result = Types.InAssembly(Load(AssemblyOf(capability)))
            .That().ResideInNamespace($"GameKnights.{capability}.Application")
            .ShouldNot().HaveDependencyOnAny($"GameKnights.{capability}.Data", $"GameKnights.{capability}.Api")
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability}.Application depends on Data or Api: {Failing(result)}");
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void Contracts_depend_only_on_the_shared_kernel_and_other_capabilities_Contracts(string capability)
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
            // Events go any way; queries go one way. A capability may use a later capability's Contracts only for its domain
            // events, which it handles; it never reads that capability (constitution, Architecture Rules; design.md:244).
            if (Array.IndexOf(Capabilities, other) > position)
            {
                var used = TypesUsedFrom(AssemblyOf(capability), reference).Where(t => !typeof(IDomainEvent).IsAssignableFrom(t)).ToList();
                Assert.True(used.Count == 0, $"{capability} reads {other}, which comes later in the query order: {string.Join(", ", used)}. Only its domain events may be used.");
            }
        }

        var otherInternals = Capabilities.Where(c => c != capability)
            .SelectMany(c => InnerLayers.Select(l => $"GameKnights.{c}.{l}"))
            .ToArray();
        var result = Types.InAssembly(Load(AssemblyOf(capability)))
            .ShouldNot().HaveDependencyOnAny(otherInternals)
            .GetResult();
        Assert.True(result.IsSuccessful, $"{capability} uses another capability beyond its Contracts: {Failing(result)}");
    }

    /// <summary>Every type of <paramref name="contracts"/> that code in <paramref name="assembly"/> names, read from its IL.</summary>
    private static List<Type> TypesUsedFrom(string assembly, string contracts)
    {
        using var module = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(AppContext.BaseDirectory, assembly + ".dll"));
        var from = Load(contracts);
        return module.GetTypeReferences()
            .Where(t => t.Scope.Name == contracts || t.Scope.Name == contracts + ".dll")
            .Select(t => from.GetType(t.FullName.Replace('/', '+'), throwOnError: true)!)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// #120 SC-005: the events-only rule finds a read of a later capability. Selection reads GameNights through its
    /// query interface; were GameNights later, that would fail the rule, while GameNights' events would not.
    /// </summary>
    [Fact]
    public void A_query_or_use_case_from_a_later_capability_fails_the_events_only_rule()
    {
        var used = TypesUsedFrom(AssemblyOf("Selection"), ContractsOf("GameNights"));
        var reads = used.Where(t => !typeof(IDomainEvent).IsAssignableFrom(t)).Select(t => t.Name).ToList();
        Assert.Contains("IGameNightQueries", reads);
        Assert.DoesNotContain("GameNightOpened", reads);
        Assert.Contains(used, t => t.Name == "GameNightOpened");
    }

    /// <summary>#120 SC-003, FR-004: GameNights signs the nominating host up; Selection never calls its sign-up.</summary>
    [Fact]
    public void Selection_does_not_sign_anyone_up_for_a_night()
    {
        var used = TypesUsedFrom(AssemblyOf("Selection"), ContractsOf("GameNights")).Select(t => t.Name).ToList();
        Assert.DoesNotContain("IRegister", used);
    }

    /// <summary>GameNights uses Selection's Contracts for two events only: HostNominated (#120 FR-007) and PhaseOpenedOrReopened (#113 FR-008).</summary>
    [Fact]
    public void GameNights_uses_Selection_only_for_two_events()
    {
        Assert.Equal(["HostNominated", "PhaseOpenedOrReopened"],
            TypesUsedFrom(AssemblyOf("GameNights"), ContractsOf("Selection")).Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(OptionNames))]
    public void Options_reference_only_their_capabilitys_Contracts_and_the_shared_kernel(string option)
    {
        var allowed = Options[option].Select(c => AssemblyOf(c) + ".Contracts").Append(SharedKernel).ToHashSet();
        var bad = References(option).Where(r => !allowed.Contains(r)).ToList();
        Assert.True(bad.Count == 0, $"{option} references {string.Join(", ", bad)}; an option references only its capability's Contracts and the SharedKernel.");

        var data = Capabilities.Select(c => $"GameKnights.{c}.Data").Append($"{SharedKernel}.Data").ToArray();
        var result = Types.InAssembly(Load(option)).ShouldNot().HaveDependencyOnAny(data).GetResult();
        Assert.True(result.IsSuccessful, $"{option} uses a capability's Data: {Failing(result)}");
    }

    [Fact]
    public void Only_the_hosts_reference_options()
    {
        var everythingElse = OurAssemblies().Where(a => !Hosts.Contains(a));
        foreach (var assembly in everythingElse)
        {
            var bad = References(assembly).Where(r => Options.ContainsKey(r) || OptionFrontEnds.Contains(r)).ToList();
            Assert.True(bad.Count == 0, $"{assembly} references {string.Join(", ", bad)}; only the hosts reference options.");
        }
    }

    [Fact]
    public void Nothing_but_the_tests_references_the_Host()
    {
        foreach (var assembly in OurAssemblies().Where(a => a != Host))
        {
            Assert.DoesNotContain(Host, References(assembly));
        }
    }

    [Fact]
    public void Front_ends_reference_only_Contracts_the_SharedKernel_the_API_client_and_Screens()
    {
        Assert.Contains(Web, FrontEnds());
        foreach (var frontEnd in FrontEnds())
        {
            // The screen host serves every .Razor project, so it references them all.
            var allowed = frontEnd == Web
                ? FrontEnds().Where(f => f.EndsWith(".Razor", StringComparison.Ordinal)).ToHashSet()
                : frontEnd == McpHost
                    ? FrontEnds().Where(f => f != McpHost && f.EndsWith(".Mcp", StringComparison.Ordinal)).ToHashSet()
                    : FrontEndExceptions.GetValueOrDefault(frontEnd, []).ToHashSet();
            var bad = References(frontEnd).Where(r => r != SharedKernel && r != ApiClient && r != Screens && !IsContracts(r) && !allowed.Contains(r)).ToList();
            Assert.True(bad.Count == 0, $"{frontEnd} references {string.Join(", ", bad)}; a front end reaches the app only through GameKnights.Api.Client.");
        }
    }

    [Fact]
    public void Every_capability_with_screens_has_its_Razor_project()
    {
        foreach (var capability in new[] { "GameNights", "Selection", "Library", "Seating", "Membership", "Notifications", "Stats" })
        {
            Assert.Contains($"GameKnights.{capability}.Razor", FrontEnds());
        }

        foreach (var capability in new[] { "People", "GameNights", "Selection", "Seating", "Membership", "Stats" })
        {
            Assert.Contains($"GameKnights.{capability}.Mcp", FrontEnds());
        }

        Assert.All(OptionFrontEnds, o => Assert.Contains(o, FrontEnds()));
    }

    [Fact]
    public void The_API_client_references_only_Contracts_and_the_SharedKernel()
    {
        var bad = References(ApiClient).Where(r => r != SharedKernel && !IsContracts(r)).ToList();
        Assert.True(bad.Count == 0, $"{ApiClient} references {string.Join(", ", bad)}");
    }

    [Fact]
    public void Screens_references_only_the_API_client()
    {
        // FR-101-9: the shared screen parts reach the app only through the API client.
        var ours = References(Screens).Where(r => r.StartsWith("GameKnights.", StringComparison.Ordinal)).ToList();
        Assert.Equal([ApiClient], ours);
    }

    [Fact]
    public void The_API_client_holds_only_the_client_and_cross_capability_screen_views()
    {
        // A capability's own requests and responses live in its Contracts project.
        string[] client = ["IClubApi", "HttpClubApi", "IApiIdentity", "AnonymousApiIdentity"];
        var stray = Load(ApiClient).GetExportedTypes()
            .Where(t => t.Namespace != $"{ApiClient}.Screens" && !client.Contains(t.Name))
            .Select(t => t.Name)
            .ToList();
        Assert.True(stray.Count == 0, $"{ApiClient} holds {string.Join(", ", stray)}; move each to its capability's Contracts.");
    }

    /// <summary>
    /// #117 SC-003: each club setting is read from the module that owns it. No code in Selection, Seating, GameNights
    /// or Notifications reads Membership's copy of the Borda points, the default table building, the default selection
    /// mode, the phase schedule or the newcomer nights. Only each owner's copy-first upgrade step reads them, once, to
    /// copy them in, until a later release drops Membership's columns. Takes in #55 WP1's SC-004 (Seating never read the
    /// club's default strategy from Membership): Seating now reads its own default only when a night opens.
    /// </summary>
    [Fact]
    public void Only_the_owner_reads_a_moved_club_setting()
    {
        string[] moved = ["get_Borda", "get_TableBuilding", "get_SelectionMode", "get_PhaseSchedule", "get_NewcomerNights"];
        string[] copySteps =
        [
            "GameKnights.Seating.Application.CopyClubTableBuildingDefaults",
            "GameKnights.Selection.Application.CopyClubSelectionDefaults",
            "GameKnights.GameNights.Application.CopyClubPhaseSchedule",
        ];
        var readers = OurAssemblies()
            .Where(n => IsOf(n, "Selection") || IsOf(n, "Seating") || IsOf(n, "GameNights") || IsOf(n, "Notifications"))
            .SelectMany(n =>
            {
                using var module = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(AppContext.BaseDirectory, n + ".dll"));
                return AllTypes(module.Types)
                    .Where(t => !copySteps.Any(c => t.FullName == c || t.FullName.StartsWith(c + "/", StringComparison.Ordinal)))
                    .SelectMany(t => t.Methods.Where(m => m.HasBody)
                        .SelectMany(m => m.Body.Instructions
                            .Where(i => i.Operand is Mono.Cecil.MethodReference called
                                && moved.Contains(called.Name)
                                && called.DeclaringType.FullName == "GameKnights.Membership.Contracts.ClubSettingsDto")
                            .Select(i => $"{n}: {t.FullName}.{m.Name} reads {((Mono.Cecil.MethodReference)i.Operand).Name[4..]}")))
                    .Distinct()
                    .ToList();
            })
            .ToList();
        Assert.True(readers.Count == 0, $"Membership's copy of a moved club setting is read in {string.Join("; ", readers)}; read it from its owner.");

        static bool IsOf(string assembly, string capability) =>
            assembly == $"GameKnights.{capability}" || assembly.StartsWith($"GameKnights.{capability}.", StringComparison.Ordinal);

        static IEnumerable<Mono.Cecil.TypeDefinition> AllTypes(IEnumerable<Mono.Cecil.TypeDefinition> types) =>
            types.SelectMany(t => AllTypes(t.NestedTypes).Prepend(t));
    }

    /// <summary>
    /// #114 SC-003: a night's phases belong to its selection mode. No fixed phase list is left in Selection or
    /// Notifications (no PhaseKind type), and neither Notifications nor Selection's core names a phase id, as a string or an enum member.
    /// </summary>
    [Fact]
    public void No_fixed_phase_list_is_left_in_Selection_or_Notifications()
    {
        var found = new List<string>();
        foreach (var n in OurAssemblies().Where(n => IsOf(n, "Selection") || IsOf(n, "Notifications")))
        {
            using var module = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(AppContext.BaseDirectory, n + ".dll"));
            var types = AllTypes(module.Types).ToList();
            found.AddRange(types.Where(t => t.Name is "PhaseKind" or "PhaseKindDto").Select(t => $"{n}: type {t.FullName}"));
            // Selection's core asks the night's mode which phase is which (src/Selection/README.md, #113); its options name their own.
            if (!IsOf(n, "Notifications") && n != "GameKnights.Selection")
            {
                continue;
            }

            found.AddRange(types.SelectMany(t => t.Fields.Where(f => f.Name is "HostCall" or "Voting").Select(f => $"{n}: {t.FullName}.{f.Name}")));
            found.AddRange(types.SelectMany(t => t.Methods.Where(m => m.HasBody)
                .Where(m => m.Body.Instructions.Any(i => i.Operand is "HostCall" or "Voting"))
                .Select(m => $"{n}: {t.FullName}.{m.Name} names a phase id")));
        }

        Assert.True(found.Count == 0, $"A fixed phase list is left: {string.Join(", ", found)}");

        static bool IsOf(string assembly, string capability) =>
            assembly == $"GameKnights.{capability}" || assembly.StartsWith($"GameKnights.{capability}.", StringComparison.Ordinal);

        static IEnumerable<Mono.Cecil.TypeDefinition> AllTypes(IEnumerable<Mono.Cecil.TypeDefinition> types) =>
            types.SelectMany(t => AllTypes(t.NestedTypes).Prepend(t));
    }

    /// <summary>
    /// The methods that catch an HTTP failure. A core learns that another service failed from its own failure, such as
    /// Library's BggUnavailableException, never from how the service was reached.
    /// </summary>
    private static List<string> CatchersOfHttpFailures(string assembly, string within = "")
    {
        using var module = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(AppContext.BaseDirectory, assembly + ".dll"));
        return [.. AllTypes(module.Types).Where(t => t.FullName.StartsWith(within, StringComparison.Ordinal))
            .SelectMany(t => t.Methods.Where(m => m.HasBody && Catches(m.Body)).Select(m => $"{t.FullName}.{m.Name}"))];

        // A catch with a "when" names its type inside the filter, not on the handler.
        static bool Catches(Mono.Cecil.Cil.MethodBody body) => body.ExceptionHandlers.Any(h => IsHttp(h.CatchType))
            || (body.ExceptionHandlers.Any(h => h.HandlerType == Mono.Cecil.Cil.ExceptionHandlerType.Filter)
                && body.Instructions.Any(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Isinst && IsHttp(i.Operand as Mono.Cecil.TypeReference)));

        static bool IsHttp(Mono.Cecil.TypeReference? type) => type?.FullName.StartsWith("System.Net.", StringComparison.Ordinal) == true;

        static IEnumerable<Mono.Cecil.TypeDefinition> AllTypes(IEnumerable<Mono.Cecil.TypeDefinition> types) =>
            types.SelectMany(t => AllTypes(t.NestedTypes).Prepend(t));
    }

    [Theory]
    [MemberData(nameof(CapabilityNames))]
    public void No_core_catches_an_HTTP_failure(string capability)
    {
        var found = CatchersOfHttpFailures(AssemblyOf(capability));
        Assert.True(found.Count == 0, $"{string.Join(", ", found)}: catch the capability's own failure, not an HTTP one.");
    }

    private static class CatchesHttp
    {
        public static bool Plainly(Action call)
        {
            try { call(); return true; } catch (HttpRequestException) { return false; }
        }

        public static bool WithAFilter(Action call)
        {
            try { call(); return true; } catch (HttpRequestException e) when (e.StatusCode is null) { return false; }
        }
    }

    [Fact]
    public void A_catch_of_an_HTTP_failure_is_found_with_and_without_a_filter()
    {
        var found = CatchersOfHttpFailures(typeof(BoundaryTests).Assembly.GetName().Name!, $"{typeof(BoundaryTests).FullName}/{nameof(CatchesHttp)}");
        Assert.Equal([nameof(CatchesHttp.Plainly), nameof(CatchesHttp.WithAFilter)], found.Select(f => f[(f.LastIndexOf('.') + 1)..]).Order(StringComparer.Ordinal));
        Assert.True(CatchesHttp.Plainly(() => { }) && CatchesHttp.WithAFilter(() => { }));
    }

    [Fact]
    public void The_workers_reach_Library_only_through_its_Contracts() =>
        Assert.DoesNotContain(AssemblyOf("Library"), References("GameKnights.Workers"));

    [Fact]
    public void Shared_kernel_references_nothing_of_ours()
    {
        Assert.Empty(References(SharedKernel));
    }
}