using System.Text.Json;
using Hackdot.Core.Models.Guide;
using Hackdot.Core.Models.Missions;
using Hackdot.Core.Services.Missions;

namespace Hackdot.Core.Services;

/// <summary>The tools at a glance, and which missions use them.</summary>
public static class ToolCatalog
{
    public const string ToolsFile = "Guide/tools.json";

    private const string Browser = "Browser";

    public static IReadOnlyList<ToolGroup> LoadEmbedded() => Parse(EmbeddedContent.Read(ToolsFile));

    public static IReadOnlyList<ToolGroup> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.ToolsDefinition)?.Groups
                ?? throw new InvalidDataException("There are no tools.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid tools: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// The missions that practise a tool, in play order: they list one of its commands as a skill
    /// (<c>ls -a</c> → <c>ls</c>), or have bookmarks for the Browser.
    /// </summary>
    public static IEnumerable<MissionDefinition> UsedIn(MissionCatalog catalog, ToolInfo tool) =>
        catalog.Missions.Where(mission =>
            mission.Skills.Any(skill => tool.Commands.Contains(skill.Split(' ')[0]))
            || (tool.App == Browser && mission.Bookmarks.Count > 0));
}
