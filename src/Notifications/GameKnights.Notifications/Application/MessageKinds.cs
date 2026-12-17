using GameKnights.Notifications.Domain;

namespace GameKnights.Notifications.Application;

/// <summary>The start-up check on the message kinds the stage strategies declare (#114).</summary>
public static class MessageKinds
{
    /// <summary>
    /// Stops the app when a strategy declares a message kind Notifications doesn't know: it could neither be sent nor
    /// turned off, as preferences and messages are stored by kind.
    /// </summary>
    public static void CheckDeclared(IEnumerable<(string Option, string Kind)> declared)
    {
        var unknown = declared.Where(d => !Enum.TryParse<MessageKind>(d.Kind, out var k) || !Enum.IsDefined(k) || d.Kind != k.ToString()).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                "Notifications doesn't know these message kinds, so it can't send them or let members turn them off: "
                + string.Join(", ", unknown.Select(u => $"{u.Kind} (declared by {u.Option})"))
                + ". Add the kind to Notifications' MessageKind first.");
        }
    }
}
