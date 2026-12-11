using System.Reflection;

namespace GameKnights.Mcp;

/// <summary>
/// The .Mcp projects whose tools, resources and prompts the MCP server serves: each capability's shared
/// journeys and each option's own. Add a new .Mcp project here (and as a project reference), the way a
/// .Razor project joins GameKnights.Web's ScreenAssemblies.
/// </summary>
public static class McpAssemblies
{
    public static IReadOnlyList<Assembly> All { get; } =
    [
        typeof(GameKnights.People.Mcp.MeTools).Assembly,
        typeof(GameKnights.GameNights.Mcp.NightTools).Assembly,
        typeof(GameKnights.Selection.Mcp.GameChoiceTools).Assembly,
        typeof(GameKnights.Seating.Mcp.TableTools).Assembly,
        typeof(GameKnights.Membership.Mcp.OrganiserTools).Assembly,
        typeof(GameKnights.Notifications.Mcp.EmailTools).Assembly,
        typeof(GameKnights.Library.Mcp.CollectionTools).Assembly,
        typeof(GameKnights.Stats.Mcp.StatsTools).Assembly,
    ];
}
