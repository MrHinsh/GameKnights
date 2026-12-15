namespace GameKnights.SharedKernel.Options;

/// <summary>
/// What a club reads about an option: its name, one plain-language sentence for "How it works", and
/// the phases it contributes, if any (docs/archive/design.md, Extension points).
/// </summary>
public sealed record OptionDescription(string Name, string HowItWorks, IReadOnlyList<string> Phases);

/// <summary>
/// One named way of doing a slot's job. Each slot's interface, in its capability's Contracts,
/// extends this. <see cref="SettingsType"/> is the option's typed settings record; every property
/// of it has a default, so <c>new()</c> gives today's behaviour.
/// </summary>
public interface IOption
{
    /// <summary>The name a club's settings use to choose this option.</summary>
    string Name { get; }

    OptionDescription Description { get; }

    Type SettingsType { get; }
}

/// <summary>
/// The options of one slot, by name. The host registers each option; the capability resolves the
/// one its settings name through here, and never names or creates an option itself.
/// </summary>
public sealed class OptionRegistry<TSlot>
    where TSlot : IOption
{
    private readonly Dictionary<string, TSlot> _byName;

    public OptionRegistry(IEnumerable<TSlot> options)
    {
        _byName = new Dictionary<string, TSlot>(StringComparer.OrdinalIgnoreCase);
        foreach (var option in options)
        {
            if (!_byName.TryAdd(option.Name, option))
            {
                throw new InvalidOperationException($"Two {typeof(TSlot).Name} options are named {option.Name}.");
            }
        }
    }

    public IReadOnlyCollection<TSlot> All => _byName.Values;

    /// <summary>The option with this name; an unknown name is a configuration error, not a choice.</summary>
    public TSlot Get(string name) =>
        _byName.TryGetValue(name, out var option)
            ? option
            : throw new InvalidOperationException(
                $"No {typeof(TSlot).Name} option is named '{name}'. Registered: {string.Join(", ", _byName.Keys)}.");
}
