using System.Text.RegularExpressions;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>bash</c> (or <c>sh</c>): a new shell, a script (<c>bash run.sh</c>) or one line (<c>bash -c "…"</c>). A shell
/// started by a program that runs as somebody else belongs to that somebody – the point of every "shell escape".
/// </summary>
public sealed class BashCommand : ICommand
{
    /// <summary>Other names for the same thing.</summary>
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal) { "bash", "sh", "dash", "zsh" };

    public string Name => "bash";

    public string Usage => "bash [-p] [-c <command>] [script]";

    public IReadOnlyList<string> Examples { get; } = ["bash /tmp/run.sh", "bash -c 'whoami; date'"];

    public static bool IsShell(string program) => Names.Contains(program[(program.LastIndexOf('/') + 1)..]);

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("pil", out var arguments, valueFlags: "c"))
        {
            return;
        }

        // Real shells protect against set-user-ID: without -p they go back to whoever started them.
        var user = context.IsSetUserId && !arguments.Has('p') ? context.Interpreter.Session.User : context.Session.User;
        var session = context.Session.RunningAs(user);
        context.RanAsRoot |= user.IsRoot;

        if (arguments.Value('c') is { } line)
        {
            context.Interpreter.RunLines(session, line.Split(';'), Name, context.Output);
        }
        else if (arguments.Operands.Count > 0)
        {
            foreach (var script in context.ReadInputs([arguments.Operands[0]]))
            {
                context.Interpreter.RunLines(session, TextHelpers.SplitLines(script.Content), script.Label!, context.Output);
            }
        }
        else if (context.StandardInput is { } piped)
        {
            context.Interpreter.RunLines(session, TextHelpers.SplitLines(piped), Name, context.Output);
        }
        else
        {
            context.Interpreter.OpenShell(user, Name, context.Output);
        }
    }
}

/// <summary><c>export NAME=value</c>: sets a variable, like <c>PATH</c> – the folders the shell looks for commands in.</summary>
public sealed partial class ExportCommand : ICommand
{
    public string Name => "export";

    public string Usage => "export [<name>=<value>]";

    public IReadOnlyList<string> Examples { get; } = ["export PATH=/tmp:$PATH", "echo $PATH"];

    public void Execute(CommandContext context)
    {
        if (context.Arguments.Count == 0)
        {
            foreach (var (name, value) in context.Session.Variables.OrderBy(variable => variable.Key, StringComparer.Ordinal))
            {
                context.Output.WriteLine($"declare -x {name}=\"{value}\"");
            }

            return;
        }

        foreach (var argument in context.Arguments)
        {
            if (TryParse(argument, out var name, out var value))
            {
                context.Session.Variables[name] = value;
            }
            else if (!NamePattern().IsMatch(argument))
            {
                context.Error("Export.Invalid", argument);
            }
        }
    }

    /// <summary><c>NAME=value</c>, as written after <c>export</c> or first on a line.</summary>
    public static bool TryParse(string word, out string name, out string value)
    {
        var equals = word.IndexOf('=');
        name = equals > 0 ? word[..equals] : "";
        value = equals > 0 ? word[(equals + 1)..] : "";
        return equals > 0 && NamePattern().IsMatch(name);
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex NamePattern();
}

/// <summary>
/// <c>less file</c>: reads a long text page by page. Like the real one it can run a command (<c>!ls</c>) – as the user
/// less runs as, which makes it as good as a root shell when sudo allows it.
/// </summary>
public sealed class LessCommand : ICommand
{
    private const int PageLength = 15;

    public string Name => "less";

    public string Usage => "less <file>";

    public IReadOnlyList<string> Examples { get; } = ["less /var/log/syslog", "ps aux | less"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("NRSi", out var arguments))
        {
            return;
        }

        var inputs = context.ReadInputs(arguments.Operands);
        if (inputs.Count == 0)
        {
            return;
        }

        var lines = inputs.SelectMany(input => TextHelpers.SplitLines(input.Content)).ToList();

        // Into a pipe, or in a script where nobody can press a key, it simply passes everything on.
        if (context.OutputIsPiped || !context.Interpreter.IsInteractive)
        {
            foreach (var line in lines)
            {
                context.Output.WriteLine(line);
            }

            return;
        }

        context.Output.WriteLine(context.Localize("Less.Keys"), OutputStyle.Muted);
        ShowPage(context, lines, 0, context.Output);
    }

    private static void ShowPage(CommandContext context, List<string> lines, int start, CommandOutput output)
    {
        var end = Math.Min(lines.Count, start + PageLength);

        for (var i = start; i < end; i++)
        {
            output.WriteLine(lines[i]);
        }

        Ask(context, lines, end);
    }

    private static void Ask(CommandContext context, List<string> lines, int position) =>
        context.RequestInput(position >= lines.Count ? "(END)" : ":", secret: false, (key, output) => OnKey(context, lines, position, key.Trim(), output));

    private static void OnKey(CommandContext context, List<string> lines, int position, string key, CommandOutput output)
    {
        switch (key)
        {
            case "q" or "Q" or ":q" or "ZZ":
                return;

            case "" or "f" or " ":
                ShowPage(context, lines, position, output);
                return;

            case "g":
                ShowPage(context, lines, 0, output);
                return;

            case "G":
                ShowPage(context, lines, Math.Max(0, lines.Count - PageLength), output);
                return;

            case "h":
                foreach (var line in TextHelpers.SplitLines(context.Localize("Less.Help")))
                {
                    output.WriteLine(line, OutputStyle.Muted);
                }

                break;

            case ['/', ..]:
                var found = lines.FindIndex(Math.Min(position, lines.Count), line => line.Contains(key[1..], StringComparison.OrdinalIgnoreCase));
                if (key.Length > 1 && found >= 0)
                {
                    ShowPage(context, lines, found, output);
                    return;
                }

                output.WriteLine("Pattern not found", OutputStyle.Muted);
                break;

            case ['!', ..]:
                var command = key[1..].Trim();
                if (context.Interpreter.RunLines(context.Session, [command.Length == 0 ? "bash" : command], "less", output))
                {
                    return;
                }

                break;

            default:
                output.WriteLine(context.Localize("Less.UnknownKey"), OutputStyle.Muted);
                break;
        }

        Ask(context, lines, position);
    }
}
