using Hackdot.Core.Models.Missions;

namespace Hackdot.Core.Models.Guide;

/// <summary>The overview of all tools (<c>Data/Guide/tools.json</c>), grouped by the steps of a security test.</summary>
public sealed class ToolsDefinition
{
    public int SchemaVersion { get; set; } = 1;

    public List<ToolGroup> Groups { get; set; } = [];
}

public sealed class ToolGroup
{
    public required LocalizedText Title { get; set; }

    /// <summary>When in a test you do this.</summary>
    public required LocalizedText When { get; set; }

    public List<ToolInfo> Tools { get; set; } = [];
}

/// <summary>One tool: an app, a command, or a few commands that belong together.</summary>
public sealed class ToolInfo
{
    /// <summary>As the player knows it (<c>nmap</c>, <c>sort, uniq</c>, <c>Browser</c>). Never translated.</summary>
    public required string Name { get; set; }

    /// <summary>The app's id, if the tool is an app and not a command.</summary>
    public string? App { get; set; }

    public List<string> Commands { get; set; } = [];

    /// <summary>What it is for, in one line.</summary>
    public required LocalizedText Summary { get; set; }

    /// <summary>How it is used outside the game, and well-known alternatives.</summary>
    public required LocalizedText RealWorld { get; set; }
}
