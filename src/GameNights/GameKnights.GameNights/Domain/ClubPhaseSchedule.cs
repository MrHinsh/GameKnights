namespace GameKnights.GameNights.Domain;

/// <summary>
/// The club's phase schedule (#117), GameNights' own: when each phase of a new night opens and closes, and its
/// reminders, as <see cref="PhaseSchedule"/> text. One row; a club that has set none has an empty schedule (every
/// phase opened and closed by hand).
/// </summary>
public sealed class ClubPhaseSchedule
{
    private ClubPhaseSchedule() { }

    public int Id { get; private set; } = 1;

    public string Schedule { get; private set; } = "";

    public static ClubPhaseSchedule Start(string schedule) => new() { Schedule = schedule };

    public void Set(string schedule) => Schedule = schedule;
}
