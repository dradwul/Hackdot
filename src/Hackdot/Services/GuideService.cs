using Hackdot.Core.Models.Guide;
using Hackdot.Core.Services;

namespace Hackdot.Services;

public enum GuideTab
{
    Learn,
    Tools,
    Commands,
    Cards,
}

/// <summary>
/// State of the Guide app: the open tab and which entries are expanded. (The notes have their own app now,
/// dotNote – see <see cref="NotesService"/>.)
/// </summary>
public sealed class GuideService
{
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _commandNames;

    public GuideService(TerminalService terminal)
    {
        Guide = GuideCatalog.LoadEmbedded();
        Tools = ToolCatalog.LoadEmbedded();
        _commandNames = terminal.Interpreter.Commands.Select(command => command.Name).ToHashSet(StringComparer.Ordinal);
    }

    public GuideDefinition Guide { get; }

    public IReadOnlyList<ToolGroup> Tools { get; }

    public GuideTab Tab { get; private set; } = GuideTab.Learn;

    public event Action? Changed;

    public bool IsExpanded(string key) => _expanded.Contains(key);

    public void SelectTab(GuideTab tab)
    {
        Tab = tab;
        Changed?.Invoke();
    }

    public void Toggle(string key)
    {
        if (!_expanded.Remove(key))
        {
            _expanded.Add(key);
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Opens the guide entry for a mission skill: a command (<c>ls -a</c> → <c>ls</c>) or a topic (<c>pipes</c>).
    /// </summary>
    public void Focus(string skill)
    {
        var command = skill.Split(' ', 2)[0];

        if (_commandNames.Contains(command))
        {
            Tab = GuideTab.Commands;
            _expanded.Add(CommandKey(command));
        }
        else if (Guide.Topics.Any(topic => topic.Id == skill))
        {
            Tab = GuideTab.Learn;
            _expanded.Add(TopicKey(skill));
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// How a mission skill is shown: commands as typed (<c>grep -r</c>), topics by their title
    /// (<c>privilege-escalation</c> → "Privilege escalation and sudo").
    /// </summary>
    public string SkillLabel(string skill) =>
        Guide.Topics.FirstOrDefault(topic => topic.Id == skill)?.Title.Get() ?? skill;

    public static string CommandKey(string name) => "cmd:" + name;

    public static string TopicKey(string id) => "topic:" + id;

    public static string ToolKey(string name) => "tool:" + name;

    public static string CardKey(string id) => "card:" + id;

    /// <summary>Opens the Cards tab with one card unfolded (e.g. the one a mission just gave).</summary>
    public void FocusCard(string id)
    {
        Tab = GuideTab.Cards;
        _expanded.Add(CardKey(id));
        Changed?.Invoke();
    }

}
