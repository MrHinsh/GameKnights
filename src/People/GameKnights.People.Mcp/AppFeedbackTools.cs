using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.People.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.People.Mcp;

/// <summary>Feedback about the app (#113) for an AI assistant: send it as yourself; system administrators read it.</summary>
[McpServerToolType]
public sealed class AppFeedbackTools
{
    [McpServerTool(Name = "give_app_feedback")]
    [Description($"Tell the people who build GameKnights (not the club) how the app could be better, as yourself (the app adds who you are and when). question is the question being answered, for example \"How can we make the app better?\"; moment says what you were doing when it was asked, as the app says it: \"{AppFeedbackMoments.ReadingNight}\", \"{AppFeedbackMoments.Nominating}\" or \"{AppFeedbackMoments.Ranking}\"; answer is plain text, at most 1000 characters; mayContact says whether you're happy to be contacted for more details (by your notifications email, where you have one). Empty text with mayContact false is accepted but keeps nothing. Says when it is done; refused feedback comes back as an error with the reason.")]
    public static async Task<string> GiveAppFeedback(
        IClubApi api,
        [Description("The question being answered.")] string question,
        [Description("The moment it was asked: what you were doing.")] string moment,
        [Description("Your answer, plain text, at most 1000 characters.")] string answer,
        [Description("True if you're happy to be contacted for more details.")] bool mayContact,
        CancellationToken ct)
    {
        // The API answers 204 whether or not there was anything to keep; empty text with no tick is the one case it keeps nothing.
        Answer.From(await api.GiveAppFeedbackAsync(new AppFeedbackRequest(question, moment, answer, mayContact), ct));
        return string.IsNullOrWhiteSpace(answer) && !mayContact ? "There was nothing to keep: no text, and no tick to be contacted." : "Your feedback is sent.";
    }

    [McpServerTool(Name = "list_app_feedback", ReadOnly = true, Idempotent = true)]
    [Description("System administrators only: the feedback people gave about the app, newest first: the question, the moment it was asked, the answer (plain text), whether they're happy to be contacted, who gave it and when. Optionally only feedback given from one date to another, both included, in the club's local time. Feedback is deleted a year after it was given.")]
    public static async Task<IReadOnlyList<AppFeedbackDto>> ListAppFeedback(
        IClubApi api,
        CancellationToken ct,
        [Description("From this date, in the club's local time (yyyy-MM-dd), included.")] DateOnly? from = null,
        [Description("Up to this date, in the club's local time (yyyy-MM-dd), included.")] DateOnly? to = null) =>
        Answer.From(await api.ListAppFeedbackAsync(from, to, ct));
}
