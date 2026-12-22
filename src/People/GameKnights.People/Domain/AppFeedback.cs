using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.People.Domain;

/// <summary>
/// Feedback about the app (#113, data-model.md AppFeedback), in the general form for any question: what was asked, the moment it was asked,
/// the answer (plain text, never shown as HTML, trimmed, at most 1000 characters), whether the person may be contacted,
/// who gave it and when. Read only by system administrators; deleted with the person and 365 days after it was given.
/// </summary>
public sealed class AppFeedback
{
    public const int MaxAnswerLength = 1000;
    public const int MaxQuestionLength = 200;
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(365);

    private AppFeedback()
    {
    }

    public Guid Id { get; private set; }
    public PersonId PersonId { get; private set; }
    public string Question { get; private set; } = "";
    public string Moment { get; private set; } = "";
    public string Answer { get; private set; } = "";
    public bool MayContact { get; private set; }
    public DateTimeOffset GivenAt { get; private set; }

    /// <summary>The feedback to keep, or null when there is nothing to keep (no text and no tick).</summary>
    public static Result<AppFeedback?> Give(PersonId person, AppFeedbackRequest request, DateTimeOffset now)
    {
        var question = request.Question?.Trim() ?? "";
        var moment = request.Moment?.Trim() ?? "";
        if (question.Length is 0 or > MaxQuestionLength || moment.Length is 0 or > MaxQuestionLength)
        {
            return Refuse.Invalid("feedback-invalid", "Say which question this answers and the moment it was asked.");
        }

        var answer = request.Answer?.Trim() ?? "";
        if (answer.Length > MaxAnswerLength)
        {
            return Refuse.Invalid("answer-too-long", $"Keep it to {MaxAnswerLength} characters.");
        }

        if (answer.Length == 0 && !request.MayContact)
        {
            return Result<AppFeedback?>.Ok(null);
        }

        return Result<AppFeedback?>.Ok(new AppFeedback
        {
            Id = Guid.NewGuid(), PersonId = person, Question = question, Moment = moment, Answer = answer, MayContact = request.MayContact, GivenAt = now,
        });
    }

    /// <summary>The oldest feedback kept at <paramref name="now"/>; anything given before it is deleted.</summary>
    public static DateTimeOffset KeptSince(DateTimeOffset now) => now - KeptFor;

    /// <summary>A merge moves the feedback to the account the name joined.</summary>
    public void Repoint(PersonId to) => PersonId = to;
}
