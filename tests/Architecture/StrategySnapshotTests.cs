using System.Reflection;
using GameKnights.SharedKernel.Options;
using NetArchTest.Rules;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// #55 WP4 (#115): every strategy (selection mode, host-call strategy, table-building strategy) runs from the night's
/// own snapshot. Selection's and Seating's core code reads the club's live defaults only where a night has no
/// snapshot yet or is taking one (FR-001); no strategy can reach the club's defaults at all (FR-002); and no shared
/// screen or host page names a strategy (FR-003).
/// </summary>
public class StrategySnapshotTests
{
    /// <summary>The slots whose options are strategies a night chooses; placement rules and analyses are not strategies.</summary>
    private static readonly string[] StrategySlots = ["Modes", "HostSelection", "GameOffering", "ParticipantChoice", "TableBuilding"];

    /// <summary>
    /// Calls and keys that read the club's live defaults in Selection's or Seating's core code. Each use must be listed
    /// in <see cref="AllowedLiveDefaultReads"/> with its reason.
    /// </summary>
    private static readonly string[] LiveDefaultReads =
    [
        "GetClubSettingsAsync", "ClubNowAsync", "ClubModeAsync", "GetClubDefaultsAsync", "ClubStrategyKey", "ClubPointsKey", "TableBuildingData.Club(", "Club(all)",
        // Other routes to the same values: the raw keys of Seating's club defaults, Selection's club defaults table and
        // Seating's read of its club defaults, so a strategy can't be chosen from them by another name.
        "\"club:", ".ClubDefaults", "AddClubDefaults", "GetClubTableBuildingDefaultsAsync", "GetClubSelectionModeAsync", "ClubSelectionDefaults.Unset",
    ];

    /// <summary>Every place core code may read the club's live defaults: file, the line's code, and why it is not a strategy choice for an opened night.</summary>
    private static readonly (string File, string Code, string Reason)[] AllowedLiveDefaultReads =
    [
        // Selection: the snapshot itself, and what has no night.
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "Task<ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct);", "The repository port that stores the club's default mode."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "InMode(await ClubNowAsync(ct), night?.SelectionMode);", "NowAsync: what a snapshot taken now would hold. Used once to take the night's snapshot (at opening, or on first read for a night opened before snapshots were kept, #117 FR-003, FR-006), and by ForNightAsync and PeekAsync to preview a night not opened yet, which stores nothing."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "public async Task<SelectionClubSettings> ClubNowAsync(CancellationToken ct) =>", "Defines the club's current settings, used only to take a snapshot or preview a night without one."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "Resolved(SelectionOptions.ToSelection(await membership.GetClubSettingsAsync(ct), await ClubModeAsync(repo, ct)));", "The body of ClubNowAsync."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "public static async Task<string> ClubModeAsync(ISelectionRepository repo, CancellationToken ct) =>", "Defines the club's default mode (#117)."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "(await repo.GetClubDefaultsAsync(ct))?.Mode ?? ClubSelectionDefaults.Unset.Mode;", "The body of ClubModeAsync: the stored default mode, or no mode named when the club has set none."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "var current = await snapshots.ClubNowAsync(ct);", "Setting the club's default mode: the settings still in force, which fix every open night before the mode changes (#115 FR-003)."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "if (await repo.GetClubDefaultsAsync(ct) is { } stored)", "Setting the club's default mode, not choosing one for a night."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "if (await repo.GetClubDefaultsAsync(ct) is not null)", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "repo.AddClubDefaults(ClubSelectionDefaults.Start((await membership.GetClubSettingsAsync(ct)).SelectionMode));", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "public Task<SelectionClubSettings> ClubNowAsync(CancellationToken ct) => snapshots.ClubNowAsync(ct);", "The phase list for what no night has yet (the My messages list)."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "public async Task<string> GetClubSelectionModeAsync(CancellationToken ct) => phaseList.ModeForNight.ModeFor(await NightSettingsSnapshot.ClubModeAsync(repo, ct)).Name;", "Club settings shows the club's default mode, as SelectionModeForNight picks it; no night reads it."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "messages.For(night is { } n ? await snapshots.ForNightAsync(n, ct) : await phaseList.ClubNowAsync(ct));", "Phase messages with no night read the club; a night reads its snapshot."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "void AddClubDefaults(ClubSelectionDefaults defaults);", "The repository port that adds the club's default mode."),
        ("src/Selection/GameKnights.Selection/Application/SelectionApplication.cs", "repo.AddClubDefaults(ClubSelectionDefaults.Start(mode));", "Setting the club's default mode, not choosing one for a night."),
        ("src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs", "Task<string> GetClubSelectionModeAsync(CancellationToken ct) => Task.FromResult(\"\");", "Declares the query Club settings uses to show the club's default mode; no night reads it."),
        ("src/Selection/GameKnights.Selection/Data/SelectionAdapters.cs", "public async Task<ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct) =>", "The repository adapter that stores the club's default mode."),
        ("src/Selection/GameKnights.Selection/Data/SelectionAdapters.cs", "db.HeldRow<ClubSelectionDefaults>() ?? await db.ClubDefaults.FirstOrDefaultAsync(ct);", "The body of the adapter's GetClubDefaultsAsync."),
        ("src/Selection/GameKnights.Selection/Data/SelectionAdapters.cs", "public void AddClubDefaults(ClubSelectionDefaults defaults) => db.ClubDefaults.Add(defaults);", "The repository adapter that adds the club's default mode."),

        // Seating: its own club defaults store, fixing a night once, and settings that are not strategy choices.
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "public const string ClubStrategyKey = \"club:table-building\";", "Defines the key of the club's default strategy."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "public const string ClubPointsKey = \"club:points\";", "Defines the key of the club's default points."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "all.GetValueOrDefault(ClubStrategyKey) ?? unset.TableBuilding,", "Reads the club's defaults for Club settings (Club)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "PointsFrom(all.GetValueOrDefault(ClubPointsKey)) ?? unset.Points,", "Reads the club's defaults for Club settings (Club)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "await repo.SetAsync(ClubStrategyKey, d.TableBuilding, ct);", "Sets the club's defaults."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "await repo.SetAsync(ClubPointsKey, PointsText(d.Points), ct);", "Sets the club's defaults."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "var club = Club(all);", "FixOpenNightsAsync: fixes every unfixed open night with the defaults still in force, before they change (#117)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "return await repo.AddOnceAsync(NightStrategyKey(night), details.TableBuilding ?? Club(all).TableBuilding, ct);", "Fixes the night's strategy once, at opening or on first read for a night opened before (#117 FR-006)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "return PointsFrom(await repo.AddOnceAsync(NightPointsKey(night), PointsText(Club(all).Points), ct))!;", "Fixes the night's points once, at opening or on first read for a night opened before (#117 FR-003)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "var club = await membership.GetClubSettingsAsync(ct);", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "if (!all.ContainsKey(TableBuildingData.ClubStrategyKey))", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "copies.Add((TableBuildingData.ClubStrategyKey, club.TableBuilding));", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "if (!all.ContainsKey(TableBuildingData.ClubPointsKey))", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "copies.Add((TableBuildingData.ClubPointsKey, TableBuildingData.PointsText(new PointsPerRank(club.Borda.First, club.Borda.Second, club.Borda.Third, club.Borda.Ok))));", "The copy-first upgrade step (#117 FR-002)."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "var club = TableBuildingData.Club(all).TableBuilding;", "The upgrade that fixes, once, open nights opened before a night kept its own strategy (#55 FR-004a)."),
        ("src/Seating/GameKnights.Seating/Application/PlacementRulesApplication.cs", "var limit = TableBuildingData.Club(await repo.GetAllAsync(ct)).NewcomerNights;", "Newcomer nights is a club setting for placement rules, not a strategy choice."),
        ("src/Seating/GameKnights.Seating/Application/PlacementRulesApplication.cs", "if (TableBuildingData.Club(all).NewcomerNights > 0)", "Newcomer nights is a club setting for placement rules, not a strategy choice."),
        ("src/Seating/GameKnights.Seating/Application/ClubTableBuildingDefaultsApplication.cs", "public const string ClubNewcomerNightsKey = \"club:newcomer-nights\";", "Newcomer nights is a club setting for placement rules, not a strategy choice."),
        ("src/Seating/GameKnights.Seating.Contracts/SeatingContracts.cs", "Task<ClubTableBuildingDefaults> GetClubTableBuildingDefaultsAsync(CancellationToken ct) => Task.FromResult(ClubTableBuildingDefaults.Unset);", "Declares the query Club settings uses to show the club's defaults; no night reads it."),
        ("src/Seating/GameKnights.Seating/Application/SeatingApplication.cs", "public async Task<ClubTableBuildingDefaults> GetClubTableBuildingDefaultsAsync(CancellationToken ct) =>", "Club settings shows the club's defaults; no night reads it."),
        ("src/Seating/GameKnights.Seating/Application/SeatingApplication.cs", "TableBuildingData.Club(await settings.GetAllAsync(ct));", "GetClubTableBuildingDefaultsAsync: Club settings shows the club's defaults."),
    ];

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameKnights.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Can't find the repository root (GameKnights.slnx).");
    }

    private static IEnumerable<string> SourceFiles(string folder, params string[] patterns) =>
        patterns.SelectMany(p => Directory.EnumerateFiles(folder, p, SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

    /// <summary>
    /// Each line's code with its comments taken out: a trailing <c>//</c> comment and any <c>/* */</c> or Razor <c>@* *@</c> comment, even one
    /// spanning lines, so code before or after a comment is still read, and a comment naming a read is not. Text in
    /// string and character literals is kept as code.
    /// </summary>
    private static IEnumerable<(int Line, string Code)> CodeLines(string file)
    {
        var inBlock = false;
        var inRazor = false;
        var number = 0;
        foreach (var line in File.ReadLines(file))
        {
            number++;
            var code = new System.Text.StringBuilder();
            char? quote = null;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                var next = i + 1 < line.Length ? line[i + 1] : '\0';
                if (inRazor)
                {
                    if (c == '*' && next == '@')
                    {
                        inRazor = false;
                        i++;
                        code.Append(' ');
                    }

                    continue;
                }

                if (inBlock)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlock = false;
                        i++;
                        code.Append(' ');
                    }

                    continue;
                }

                if (quote is { } q)
                {
                    code.Append(c);
                    if (c == '\\' && i + 1 < line.Length)
                    {
                        code.Append(next);
                        i++;
                    }
                    else if (c == q)
                    {
                        quote = null;
                    }

                    continue;
                }

                if (c == '/' && next == '/')
                {
                    break;
                }

                if (c == '@' && next == '*')
                {
                    inRazor = true;
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlock = true;
                    i++;
                    continue;
                }

                if (c is '"' or '\'')
                {
                    quote = c;
                }

                code.Append(c);
            }

            yield return (number, code.ToString().Trim());
        }
    }

    /// <summary>
    /// FR-001 reads every C# file of the capability, not only its core project: its contracts, screens, MCP tools and
    /// every strategy under it. The EF migrations are generated history of the store's shape and read nothing at run time.
    /// </summary>
    private static IEnumerable<string> CapabilityFiles(string root, string capability) =>
        SourceFiles(Path.Combine(root, "src", capability), "*.cs")
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("Migrations"));

    [Theory]
    [InlineData("Selection")]
    [InlineData("Seating")]
    public void Core_code_reads_the_clubs_live_defaults_only_where_listed_with_a_reason(string capability)
    {
        var root = RepositoryRoot();
        var found = CapabilityFiles(root, capability)
            .SelectMany(f => CodeLines(f).Select(l => (File: Relative(root, f), l.Line, l.Code)))
            .Where(l => l.Code.Length > 0)
            .Where(l => LiveDefaultReads.Any(r => l.Code.Contains(r, StringComparison.Ordinal)))
            .ToList();
        Assert.NotEmpty(found);

        var unlisted = found.Where(l => !AllowedLiveDefaultReads.Any(a => a.File == l.File && a.Code == l.Code)).ToList();
        Assert.True(unlisted.Count == 0,
            "Core code reads the club's live defaults outside the allowed list; a night's strategy must come from its snapshot:\n"
            + string.Join("\n", unlisted.Select(u => $"  {u.File}:{u.Line}: {u.Code}")));

        var stale = AllowedLiveDefaultReads.Where(a => a.File.StartsWith($"src/{capability}/", StringComparison.Ordinal))
            .Where(a => !found.Any(l => l.File == a.File && l.Code == a.Code)).ToList();
        Assert.True(stale.Count == 0, "Allowed reads no longer in the code; remove them from the list:\n" + string.Join("\n", stale.Select(s => $"  {s.File}: {s.Code}")));
        Assert.All(AllowedLiveDefaultReads, a => Assert.False(string.IsNullOrWhiteSpace(a.Reason), $"{a.File}: {a.Code} has no reason."));
    }

    /// <summary>Every strategy assembly the host ships: each GameKnights.*.dll holding an option of a strategy slot.</summary>
    public static TheoryData<string> StrategyAssemblies()
    {
        var data = new TheoryData<string>();
        // Each strategy's own assembly, and its screens: GameKnights.<Capability>.<Slot>.<Name>.Razor beside it.
        var strategies = Strategies().Select(s => s.Assembly).Distinct().ToList();
        var screens = Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.Razor.dll")
            .Select(Path.GetFileNameWithoutExtension).OfType<string>()
            .Where(n => strategies.Contains(n[..^".Razor".Length]));
        foreach (var name in strategies.Concat(screens).Distinct().Order(StringComparer.Ordinal))
        {
            data.Add(name);
        }

        return data;
    }

    /// <summary>Every strategy found in the built assemblies: its assembly, slot interface and name.</summary>
    private static List<(string Assembly, string Slot, string Name)> Strategies() =>
        Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(n => n.Split('.') is { Length: 4 } parts && StrategySlots.Contains(parts[2]))
            .Select(Assembly.Load)
            .SelectMany(a => a.GetExportedTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IOption).IsAssignableFrom(t))
                .Select(t => (IOption)Activator.CreateInstance(t)!)
                .Select(o => (a.GetName().Name!, o.GetType().GetInterfaces().Single(i => i != typeof(IOption) && typeof(IOption).IsAssignableFrom(i)).Name, o.Name)))
            .ToList();

    [Theory]
    [MemberData(nameof(StrategyAssemblies))]
    public void No_strategy_uses_Membership_or_the_clubs_defaults(string assemblyName)
    {
        var result = Types.InAssembly(Assembly.Load(assemblyName)).ShouldNot().HaveDependencyOnAny(
            "GameKnights.Membership",
            "GameKnights.Membership.Contracts.IMembershipQueries",
            "GameKnights.Membership.Contracts.ClubSettingsDto",
            "GameKnights.Seating.Contracts.ClubTableBuildingDefaults",
            "GameKnights.Seating.Contracts.ISetClubTableBuildingDefaults",
            "GameKnights.Seating.Contracts.ISeatingQueries",
            "GameKnights.Selection.Contracts.ISetClubSelectionDefaults",
            "GameKnights.Selection.Contracts.ISelectionQueries",
            "GameKnights.Selection.Domain.Settings.ClubSelectionDefaults")
            .GetResult();
        Assert.True(result.IsSuccessful, $"{assemblyName} reaches Membership or the club's defaults: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    /// <summary>The types that hold the club's table-building and selection defaults, or set them.</summary>
    private static readonly string[] ClubDefaultsTypes =
    [
        "GameKnights.Seating.Contracts.ClubTableBuildingDefaults",
        "GameKnights.Seating.Contracts.ISetClubTableBuildingDefaults",
        "GameKnights.Selection.Contracts.ISetClubSelectionDefaults",
        "GameKnights.Selection.Domain.Settings.ClubSelectionDefaults",
    ];

    /// <summary>Every screen that may depend on a club-defaults type, and why it is not a night choosing its strategy from them.</summary>
    private static readonly (string Type, string Reason)[] AllowedClubDefaultsScreens =
    [
        ("GameKnights.Api.Screens.ClubDefaultsScreen", "Club settings: shows and sets the club's defaults; no night reads it."),
        ("GameKnights.Api.Screens.ClubExportScreen", "The club's data export writes the club's default points as a club setting; it chooses nothing for a night."),
        ("GameKnights.Api.Screens.SeatingScreen", "FR-006: names By hand as Seating's own default (ClubTableBuildingDefaults.Unset.TableBuilding) when no strategy is adopted; it reads no club value."),
    ];

    /// <summary>Seating's and Selection's shared screens.</summary>
    private static readonly string[] ScreenAssemblies = ["GameKnights.Seating.Razor", "GameKnights.Selection.Razor"];

    [Fact]
    public void No_night_screen_or_screen_assembly_depends_on_a_club_defaults_type()
    {
        Assert.All(AllowedClubDefaultsScreens, a => Assert.False(string.IsNullOrWhiteSpace(a.Reason), $"{a.Type} has no reason."));
        var screens = Types.InAssembly(Assembly.Load("GameKnights.Api")).That().ResideInNamespace("GameKnights.Api.Screens")
            .ShouldNot().HaveDependencyOnAny(ClubDefaultsTypes).GetResult();
        var razor = ScreenAssemblies.Select(n => Types.InAssembly(Assembly.Load(n)).ShouldNot().HaveDependencyOnAny(ClubDefaultsTypes).GetResult());
        var failing = (screens.FailingTypeNames ?? []).Concat(razor.SelectMany(r => r.FailingTypeNames ?? []))
            .Where(t => !AllowedClubDefaultsScreens.Any(a => t == a.Type || t.StartsWith(a.Type + "+", StringComparison.Ordinal) || t.StartsWith(a.Type + "/", StringComparison.Ordinal)))
            .ToList();
        Assert.True(failing.Count == 0, "A night screen depends on a club-defaults type; a night's strategy must come from its snapshot:\n  " + string.Join("\n  ", failing));
    }

    [Fact]
    public void Every_strategy_slot_has_strategies_to_check()
    {
        var found = Strategies();
        Assert.All(StrategySlots, slot => Assert.True(
            found.Any(s => s.Assembly.Split('.')[2] == slot),
            $"No strategy assembly (GameKnights.<Capability>.{slot}.<Name>) was found for the {slot} slot."));
    }

    /// <summary>The composition roots that register options; they may name them.</summary>
    private static readonly string[] CompositionRoots = ["Program.cs", "ScreenAssemblies.cs"];

    /// <summary>
    /// The lines of a mode's own screen in the host that may name their mode, each with its reason (FR-007). The host
    /// serves the screen, but no other mode's night shows it, so it is not a shared screen.
    /// </summary>
    private static readonly (string File, string Code, string Reason)[] AllowedModeNames =
    [
        ("src/Hosts/GameKnights.Api/Screens/DemocracyNightScreen.cs", "using GameKnights.Selection.Modes.Democracy;", "Democracy's own screen: names its mode to refuse another mode's night."),
        ("src/Hosts/GameKnights.Api/Screens/DemocracyNightScreen.cs", "private static readonly string Mode = new Democracy().Name;", "Democracy's own screen: names its mode to refuse another mode's night."),
        ("src/Hosts/GameKnights.Api/Screens/DemocracyNightScreen.cs", "if (nightSettings.Mode != Mode)", "Democracy's own screen: refuses a night of another mode."),
    ];

    /// <summary>
    /// Every shared screen and host page: the hosts' code and pages, each capability's shared Razor screens and MCP
    /// tools, and every strategy's own screens (a strategy's screens may not name another strategy either).
    /// </summary>
    private static IEnumerable<string> SharedScreens(string root)
    {
        var src = Path.Combine(root, "src");
        var hosts = SourceFiles(Path.Combine(src, "Hosts"), "*.cs", "*.razor");
        var screens = Directory.GetDirectories(src)
            .SelectMany(cap => Directory.GetDirectories(cap, $"GameKnights.{Path.GetFileName(cap)}.Razor")
                .Concat(Directory.GetDirectories(cap, $"GameKnights.{Path.GetFileName(cap)}.Mcp"))
                .Concat(Directory.GetDirectories(cap, "GameKnights.*.Razor", SearchOption.AllDirectories)
                    .Where(d => !d.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj"))))
            .Distinct()
            .SelectMany(d => SourceFiles(d, "*.cs", "*.razor"));
        return hosts.Concat(screens).Where(f => !CompositionRoots.Contains(Path.GetFileName(f)));
    }

    /// <summary>Every strategy's type name, as code refers to it (its type, its constants, nameof, its namespace).</summary>
    private static List<string> StrategyTypeNames() =>
        Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(n => n.Split('.') is { Length: 4 } parts && StrategySlots.Contains(parts[2]))
            .Select(Assembly.Load)
            .SelectMany(a => a.GetExportedTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IOption).IsAssignableFrom(t)).Select(t => t.Name))
            .Distinct()
            .ToList();

    /// <summary>
    /// A comparison of a night's or club's mode with anything (<c>x.Mode == ...</c>, <c>... != y.Mode</c>, <c>x.Mode is ...</c>):
    /// a screen whose behaviour differs by strategy asks the strategy (FR-003), it never compares the mode's name.
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex ComparesMode =
        new(@"(?<![\w])(?:\w+\??\.)+Mode\s*(?:==|!=|\bis\b)|(?:==|!=)\s*(?:\w+\??\.)+Mode\b");

    [Fact]
    public void No_shared_screen_or_host_page_names_a_strategy()
    {
        var root = RepositoryRoot();
        var names = Strategies().Select(s => s.Name).Distinct().ToList();
        var types = StrategyTypeNames();
        Assert.NotEmpty(names);
        Assert.NotEmpty(types);
        // A reference to the type as a type: a member or constant of it, nameof, typeof, new, a generic argument, a
        // using of its namespace, or a variable of it; not a property or argument that happens to share its name.
        var references = types.Select(t => (Name: t, Pattern: new System.Text.RegularExpressions.Regex(
            $@"(?<![.\w]){t}\.|nameof\(\s*{t}\s*\)|typeof\(\s*{t}\s*\)|\bnew\s+{t}\b|<\s*{t}\s*>|\.{t}\s*;|(?<![.\w]){t}\s+[a-z_]\w*\s*[=;,)]"))).ToList();
        var hits = SharedScreens(root)
            .SelectMany(f => CodeLines(f).Select(l => (File: Relative(root, f), l.Line, l.Code)))
            .Where(l => l.Code.Length > 0)
            .SelectMany(l =>
            {
                // A quoted strategy name, or, outside string literals, a reference to a strategy type: the type, its
                // constants, nameof(it) or its namespace.
                var code = System.Text.RegularExpressions.Regex.Replace(l.Code, "\"(?:\\\\.|[^\"\\\\])*\"", "\"\"");
                return names.Where(n => l.Code.Contains($"\"{n}\"", StringComparison.Ordinal)).Select(n => $"\"{n}\"")
                    .Concat(references.Where(r => r.Pattern.IsMatch(code)).Select(r => r.Name))
                    .Concat(ComparesMode.IsMatch(code) ? ["a comparison of the mode"] : [])
                    .Distinct()
                    .Select(n => (l.File, l.Line, n, l.Code));
            })
            .ToList();
        Assert.All(AllowedModeNames, a => Assert.False(string.IsNullOrWhiteSpace(a.Reason), $"{a.File}: {a.Code} has no reason."));
        var stale = AllowedModeNames.Where(a => !hits.Any(h => h.File == a.File && h.Code == a.Code)).ToList();
        Assert.True(stale.Count == 0, "Allowed names no longer in the code; remove them from the list:\n" + string.Join("\n", stale.Select(s => $"  {s.File}: {s.Code}")));
        var named = hits.Where(h => !AllowedModeNames.Any(a => a.File == h.File && a.Code == h.Code)).ToList();
        Assert.True(named.Count == 0,
            "A shared screen or host page names a strategy; take it from Seating or Selection instead:\n"
            + string.Join("\n", named.Select(x => $"  {x.File}:{x.Line} names {x.n}: {x.Code}")));
    }

    /// <summary>
    /// FR-007: a mode's own screens on shared pages are registered with their mode, so a night of any other mode, or one
    /// whose mode is not known, never shows them.
    /// </summary>
    [Theory]
    [InlineData(GameKnights.Api.Client.Screens.ScreenAreas.NightView)]
    [InlineData(GameKnights.Api.Client.Screens.ScreenAreas.NightViewSwitch)]
    public void A_modes_own_screen_shows_only_on_a_night_of_that_mode(string area)
    {
        var areas = GameKnights.Web.ScreenAssemblies.Areas();
        Assert.Null(areas.For(area));
        Assert.Null(areas.For(area, null));
        Assert.Null(areas.For(area, "A mode no host registers"));

        var modes = Strategies().Where(s => s.Slot == nameof(GameKnights.Selection.Contracts.ISelectionMode)).ToList();
        var bringing = modes.Where(m => areas.For(area, m.Name) is not null).ToList();
        Assert.NotEmpty(bringing);
        Assert.All(bringing, m => Assert.Equal($"{m.Assembly}.Razor", areas.For(area, m.Name)!.Assembly.GetName().Name));
    }

    /// <summary>The web host registers a mode's screens without writing the mode's name again: the mode's own project says it.</summary>
    [Fact]
    public void The_screen_registration_never_writes_a_strategys_name()
    {
        var names = Strategies().Select(s => s.Name).Distinct().ToList();
        Assert.NotEmpty(names);
        var written = CodeLines(Path.Combine(RepositoryRoot(), "src", "Hosts", "GameKnights.Web", "ScreenAssemblies.cs"))
            .Where(l => names.Any(n => l.Code.Contains($"\"{n}\"", StringComparison.Ordinal)))
            .Select(l => $"{l.Line}: {l.Code}")
            .ToList();
        Assert.True(written.Count == 0, "ScreenAssemblies.cs writes a strategy's name:\n  " + string.Join("\n  ", written));
    }

    /// <summary>Every phase id a registered selection mode declares: only the mode names them (FR-003).</summary>
    private static List<string> PhaseIds() =>
        Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(n => n.Split('.') is { Length: 4 } parts && parts[2] == "Modes")
            .Select(Assembly.Load)
            .SelectMany(a => a.GetExportedTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(GameKnights.Selection.Contracts.ISelectionMode).IsAssignableFrom(t)))
            .Select(t => (GameKnights.Selection.Contracts.ISelectionMode)Activator.CreateInstance(t)!)
            .SelectMany(m => m.Phases(new GameKnights.Selection.Contracts.SelectionClubSettings()).Select(p => p.Id))
            .Distinct()
            .ToList();

    /// <summary>
    /// Every line outside a mode that may hold a phase id's text, and why. Reading old events keeps the ids (FR-003); the
    /// other is the word a person reads, which happens to be the same.
    /// </summary>
    private static readonly (string File, string Code, string Reason)[] AllowedPhaseIds =
    [
        ("src/Selection/GameKnights.Selection.Contracts/Phases.cs", "private static readonly string[] Before = [\"HostCall\", \"Voting\"];", "PhaseIdJsonConverter: reads events stored before a mode named its phases, when 0 and 1 meant these two."),
        ("src/Selection/GameKnights.Selection.Contracts/Phases.cs", "PhasePurpose.Voting => \"Voting\",", "PhasePurposeWords: the word a person reads for the ballot, chosen by purpose; not a phase id."),
    ];

    /// <summary>A phase id in text: the whole of a quoted text, or a phase of a schedule written as text ("HostCall=Mon 21:00/").</summary>
    private static bool HoldsPhaseId(string code, string id) =>
        System.Text.RegularExpressions.Regex.IsMatch(code, $@"""{id}""|""(?:[^""]*[;\s])?{id}=");

    [Theory]
    [InlineData("x.Kind == \"HostCall\"", true)]
    [InlineData("SetAsync(\"HostCall=Mon 21:00/\")", true)]
    [InlineData("SetAsync(\"Other=/;HostCall=Mon 21:00/\")", true)]
    [InlineData("\"The HostCall opens\"", false)]
    [InlineData("HostCall = 1", false)]
    public void A_phase_id_is_found_whole_or_in_schedule_text(string code, bool found) => Assert.Equal(found, HoldsPhaseId(code, "HostCall"));

    /// <summary>Every C# and Razor file of src outside the modes' own folders; the EF migrations are generated history.</summary>
    private static IEnumerable<string> FilesOutsideModes(string root) =>
        SourceFiles(Path.Combine(root, "src"), "*.cs", "*.razor")
            .Where(f => !Relative(root, f).StartsWith("src/Selection/Modes/", StringComparison.Ordinal) && !Relative(root, f).Contains("/Migrations/", StringComparison.Ordinal));

    [Fact]
    public void No_code_outside_a_mode_names_a_phase_id()
    {
        var root = RepositoryRoot();
        var ids = PhaseIds();
        Assert.NotEmpty(ids);
        // Selection's contract holds no list of phase names: no constant of it is a phase id.
        var constants = typeof(GameKnights.Selection.Contracts.ISelectionMode).Assembly.GetExportedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string)))
            .Where(f => ids.Contains((string)f.GetRawConstantValue()!))
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}")
            .ToList();
        Assert.True(constants.Count == 0, "Selection's contract names a phase; only a mode names its phases: " + string.Join(", ", constants));

        var named = FilesOutsideModes(root)
            .SelectMany(f => CodeLines(f).Select(l => (File: Relative(root, f), l.Line, l.Code)))
            .Where(l => l.Code.Length > 0)
            .Where(l => ids.Any(id => HoldsPhaseId(l.Code, id))
                || System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace(l.Code, "\"(?:\\\\.|[^\"\\\\])*\"", "\"\""), @"\bPhaseKinds\b"))
            .ToList();
        Assert.All(AllowedPhaseIds, a => Assert.False(string.IsNullOrWhiteSpace(a.Reason), $"{a.File}: {a.Code} has no reason."));
        var stale = AllowedPhaseIds.Where(a => !named.Any(l => l.File == a.File && l.Code == a.Code)).ToList();
        Assert.True(stale.Count == 0, "Allowed phase ids no longer in the code; remove them from the list:\n" + string.Join("\n", stale.Select(s => $"  {s.File}: {s.Code}")));
        var hits = named.Where(l => !AllowedPhaseIds.Any(a => a.File == l.File && a.Code == l.Code)).ToList();
        Assert.True(hits.Count == 0,
            "Code outside a mode names a phase id; find the phase by its purpose (PhasePurpose) in the night's mode instead:\n"
            + string.Join("\n", hits.Select(u => $"  {u.File}:{u.Line}: {u.Code}")));
    }
}