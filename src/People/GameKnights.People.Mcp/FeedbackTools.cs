using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.People.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.People.Mcp;

/// <summary>Feedback about the app (#113) for an AI assistant: send it as yourself; system administrators read it.</summary>
[McpServerToolType]
public sealed class FeedbackTools
{
    [McpServerTool(Name = "send_app_feedback")]
    [Description("Tell the people who build GameKnights (not the club) how the app could be better, as yourself (the app adds who you are and when). question is the question being answered, for example \"How can we make the app better?\"; askedWhere says where, for example \"Switching back to Sheet view\"; answer is plain text, at most 1000 characters; contactOk says whether you're happy to be contacted for more details (by your notifications email, where you have one). Empty text with contactOk false is accepted but keeps nothing. Says when it is done; refused feedback comes back as an error with the reason.")]
    public static async Task<string> SendAppFeedback(
        IClubApi api,
        [Description("The question being answered.")] string question,
        [Description("Where it was asked.")] string askedWhere,
        [Description("Your answer, plain text, at most 1000 characters.")] string answer,
        [Description("True if you're happy to be contacted for more details.")] bool contactOk,
        CancellationToken ct)
    {
        // The API answers 204 whether or not there was anything to keep; empty text with no tick is the one case it keeps nothing.
        Answer.From(await api.SendFeedbackAsync(new FeedbackRequest(question, askedWhere, answer, contactOk), ct));
        return string.IsNullOrWhiteSpace(answer) && !contactOk ? "There was nothing to keep: no text, and no tick to be contacted." : "Your feedback is sent.";
    }

    [McpServerTool(Name = "list_feedback", ReadOnly = true, Idempotent = true)]
    [Description("System administrators only: the feedback people gave about the app, newest first: the question, where it was asked, the answer (plain text), whether they're happy to be contacted, who gave it and when. Optionally only feedback given from one time (inclusive) to another (exclusive). Feedback is deleted a year after it was given.")]
    public static async Task<IReadOnlyList<FeedbackDto>> ListFeedback(
        IClubApi api,
        CancellationToken ct,
        [Description("Only feedback given at or after this time; leave out for all.")] DateTimeOffset? from = null,
        [Description("Only feedback given before this time; leave out for all.")] DateTimeOffset? to = null) =>
        Answer.From(await api.ListFeedbackAsync(from, to, ct));
}
