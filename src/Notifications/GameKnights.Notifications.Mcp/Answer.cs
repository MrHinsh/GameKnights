using GameKnights.SharedKernel;
using ModelContextProtocol;

namespace GameKnights.Notifications.Mcp;

/// <summary>An API result as a tool's answer: the value, or a tool error carrying the API's plain message.</summary>
internal static class Answer
{
    public static T From<T>(ApiResult<T> result) =>
        result.Ok ? result.Value! : throw new McpException($"{result.Message} ({result.Code})");
}
