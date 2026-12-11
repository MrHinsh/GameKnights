namespace GameKnights.Library.Razor;

/// <summary>One choice of a filter on <see cref="GameFilterBar"/>: its value, the words shown and, where a page counts them, how many games have it.</summary>
public sealed record FilterBarChoice(string Value, string Label, int? Count = null);

/// <summary>
/// One of a page's filters on <see cref="GameFilterBar"/>: a select when <see cref="Multi"/> is false (one choice or
/// any), otherwise a drop-down of choices where several may be on.
/// </summary>
public sealed record FilterBarField(
    string Key, string Label, IReadOnlyList<FilterBarChoice> Choices, IReadOnlyCollection<string> Chosen, bool Multi, string AnyLabel = "Any");

/// <summary>A filter's choices after a change.</summary>
public sealed record FilterBarChange(string Key, IReadOnlyList<string> Chosen);
