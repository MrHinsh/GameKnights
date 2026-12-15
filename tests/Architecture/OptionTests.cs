using System.Reflection;
using GameKnights.SharedKernel.Options;
using NetArchTest.Rules;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// Options of the capabilities' slots (docs/archive/design.md, Extension points; constitution, Architecture
/// Rules): each implements one slot interface from its capability's Contracts, has a typed settings
/// record whose defaults give today's behaviour, and a README in its folder; no capability code
/// names an option, so options are chosen only through each slot's registry.
/// </summary>
public class OptionTests
{
    /// <summary>Every slot option: its capability, slot and name, as its folder src/Capability/Slot/Name/.</summary>
    private static readonly (string Capability, string Slot, string Name)[] SlotOptions =
    [
        ("Selection", "Modes", "Democracy"),
        ("Selection", "HostSelection", "Volunteer"),
        ("Selection", "GameOffering", "HostPicks"),
        ("Selection", "ParticipantChoice", "RankedChoice"),
        ("Seating", "TableBuilding", "ByHand"),
        ("Seating", "TableBuilding", "Borda"),
        ("Seating", "TableBuilding", "Stv"),
        ("Seating", "PlacementRules", "KeepApart"),
        ("Seating", "PlacementRules", "NewcomersOffHeavyGames"),
        ("Seating", "PlacementRules", "NewcomersAtTeachingTables"),
        ("Seating", "PlacementRules", "NeedsATeachAtTeachingTables"),
        ("Seating", "Analyses", "DemandVsSeats"),
        ("Seating", "Analyses", "ForecastTables"),
    ];

    /// <summary>The capabilities with slots, and the projects that are their own code.</summary>
    private static readonly string[] CapabilitiesWithSlots = ["Selection", "Seating"];

    public static TheoryData<string, string, string> Options()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var (c, s, n) in SlotOptions)
        {
            data.Add(c, s, n);
        }

        return data;
    }

    private static string AssemblyName(string capability, string slot, string name) => $"GameKnights.{capability}.{slot}.{name}";

    private static IEnumerable<Type> OptionTypes(Assembly assembly) =>
        assembly.GetExportedTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IOption).IsAssignableFrom(t));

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

    [Theory]
    [MemberData(nameof(Options))]
    public void Every_option_implements_one_slot_interface_of_its_capability(string capability, string slot, string name)
    {
        var assembly = Assembly.Load(AssemblyName(capability, slot, name));
        var option = Assert.Single(OptionTypes(assembly));
        var slots = option.GetInterfaces()
            .Where(i => i != typeof(IOption) && typeof(IOption).IsAssignableFrom(i))
            .ToList();
        var slotInterface = Assert.Single(slots);
        Assert.Equal($"GameKnights.{capability}.Contracts", slotInterface.Assembly.GetName().Name);

        var instance = (IOption)Activator.CreateInstance(option)!;
        Assert.False(string.IsNullOrWhiteSpace(instance.Name), $"{option.Name} has no name.");
        Assert.False(string.IsNullOrWhiteSpace(instance.Description.Name), $"{option.Name} has no display name.");
        Assert.False(string.IsNullOrWhiteSpace(instance.Description.HowItWorks), $"{option.Name} has no How it works sentence.");
    }

    [Theory]
    [MemberData(nameof(Options))]
    public void Every_option_has_a_settings_record_with_defaults(string capability, string slot, string name)
    {
        var assembly = Assembly.Load(AssemblyName(capability, slot, name));
        var option = (IOption)Activator.CreateInstance(Assert.Single(OptionTypes(assembly)))!;
        var settings = option.SettingsType;

        Assert.Equal(assembly, settings.Assembly);
        Assert.True(settings.GetMethod("<Clone>$") is not null, $"{settings.Name} is not a record.");
        var defaults = settings.GetConstructors().FirstOrDefault(c => c.GetParameters().All(p => p.HasDefaultValue));
        Assert.True(defaults is not null, $"{settings.Name} has a setting with no default.");
        Assert.NotNull(defaults!.Invoke(defaults.GetParameters().Select(p => p.DefaultValue).ToArray()));
    }

    [Theory]
    [MemberData(nameof(Options))]
    public void Every_option_folder_has_a_README(string capability, string slot, string name)
    {
        var folder = Path.Combine(RepositoryRoot(), "src", capability, slot, name);
        Assert.True(File.Exists(Path.Combine(folder, "README.md")), $"src/{capability}/{slot}/{name}/README.md is missing.");
        var readme = File.ReadAllText(Path.Combine(folder, "README.md"));
        foreach (var section in new[] { "## Why it exists", "## What it allows", "## How it works", "## Settings", "## Journeys", "### Organiser", "### Host", "### Attendee", "## Technical" })
        {
            Assert.True(readme.Contains(section, StringComparison.Ordinal), $"src/{capability}/{slot}/{name}/README.md has no \"{section}\" section.");
        }

        var slotReadme = Path.Combine(RepositoryRoot(), "src", capability, slot, "README.md");
        Assert.True(File.Exists(slotReadme), $"src/{capability}/{slot}/README.md is missing.");
        var slotText = File.ReadAllText(slotReadme);
        Assert.True(slotText.Contains("## Why it exists", StringComparison.Ordinal), $"src/{capability}/{slot}/README.md has no \"## Why it exists\" section.");
        Assert.True(slotText.Contains("| Name | In one line | Status |", StringComparison.Ordinal), $"src/{capability}/{slot}/README.md has no strategies table.");
        Assert.True(slotText.Contains($"]({name}/README.md)", StringComparison.Ordinal), $"src/{capability}/{slot}/README.md does not list {name}.");

        var extensionPoints = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "extension-points.md"));
        Assert.True(extensionPoints.Contains($"](../src/{capability}/{slot}/{name}/README.md)", StringComparison.Ordinal), $"docs/extension-points.md does not link src/{capability}/{slot}/{name}.");

        var capabilityReadme = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", capability, "README.md"));
        Assert.True(capabilityReadme.Contains($"]({slot}/README.md)", StringComparison.Ordinal), $"src/{capability}/README.md does not list the {slot} slot.");
    }

    [Fact]
    public void Every_option_folder_has_a_README_linked_from_the_extension_points_doc()
    {
        var root = RepositoryRoot();
        var extensionPoints = File.ReadAllText(Path.Combine(root, "docs", "extension-points.md"));
        var src = Path.Combine(root, "src");
        var folders = Directory.GetDirectories(src).Where(d => Path.GetFileName(d) != "Hosts")
            .SelectMany(Directory.GetDirectories)
            .SelectMany(Directory.GetDirectories)
            .Where(d => Directory.GetDirectories(d).Any(p => Directory.GetFiles(p, "*.csproj").Length > 0))
            .Select(d => Path.GetRelativePath(root, d).Replace('\\', '/'))
            .ToList();
        Assert.NotEmpty(folders);
        foreach (var folder in folders)
        {
            Assert.True(File.Exists(Path.Combine(root, folder, "README.md")), $"{folder}/README.md is missing.");
            Assert.True(extensionPoints.Contains($"](../{folder}/README.md)", StringComparison.Ordinal), $"docs/extension-points.md does not link {folder}.");
        }
    }

    [Fact]
    public void Every_slot_option_project_is_listed()
    {
        var listed = SlotOptions.Select(o => AssemblyName(o.Capability, o.Slot, o.Name)).ToHashSet();
        var found = Directory.GetFiles(AppContext.BaseDirectory, "GameKnights.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(n => OptionTypes(Assembly.Load(n)).Any())
            .ToList();
        var unknown = found.Where(n => !listed.Contains(n)).ToList();
        Assert.True(unknown.Count == 0, $"Options this test does not know: {string.Join(", ", unknown)}");
    }

    [Theory]
    [InlineData("Selection")]
    [InlineData("Seating")]
    public void No_capability_code_names_an_option(string capability)
    {
        var options = SlotOptions.Select(o => AssemblyName(o.Capability, o.Slot, o.Name)).ToArray();
        foreach (var project in new[] { $"GameKnights.{capability}", $"GameKnights.{capability}.Contracts", $"GameKnights.{capability}.Razor" })
        {
            var assembly = Assembly.Load(project);
            var references = assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith($"GameKnights.{capability}.", StringComparison.Ordinal));
            Assert.DoesNotContain(references, r => r.Count(c => c == '.') >= 3 && !r.EndsWith(".Contracts", StringComparison.Ordinal) && !r.EndsWith(".Razor", StringComparison.Ordinal));

            var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(options).GetResult();
            Assert.True(result.IsSuccessful, $"{project} names an option: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Theory]
    [InlineData("Selection")]
    [InlineData("Seating")]
    public void Capabilities_resolve_options_only_through_their_slot_registries(string capability)
    {
        // Each slot interface the capability uses is reached through OptionRegistry<TSlot>: no
        // constructor of the capability's code asks for a slot interface directly.
        Assert.Contains(capability, CapabilitiesWithSlots);
        var core = Assembly.Load($"GameKnights.{capability}");
        var slotInterfaces = Assembly.Load($"GameKnights.{capability}.Contracts").GetExportedTypes()
            .Where(t => t.IsInterface && typeof(IOption).IsAssignableFrom(t))
            .ToHashSet();
        Assert.NotEmpty(slotInterfaces);
        var direct = core.GetTypes()
            .Where(t => t.GetMethod("<Clone>$") is null) // records only carry what was resolved
            .SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => (t, p.ParameterType)))
            .Where(x => slotInterfaces.Contains(x.ParameterType) || (x.ParameterType.IsGenericType && x.ParameterType.GetGenericArguments().Any(slotInterfaces.Contains) && x.ParameterType.GetGenericTypeDefinition() != typeof(OptionRegistry<>)))
            .Select(x => $"{x.t.Name}({x.ParameterType.Name})")
            .ToList();
        Assert.True(direct.Count == 0, $"{capability} takes options other than through a registry: {string.Join(", ", direct)}");
    }
}
