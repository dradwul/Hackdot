using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// Supports the real syntax (<c>find [path] -name pattern -type f</c>) plus a beginner shortcut:
/// <c>find &lt;name&gt;</c> searches the whole system for names containing <c>&lt;name&gt;</c>.
/// </summary>
public sealed class FindCommand : ICommand
{
    public string Name => "find";

    public string Usage => "find [path] [-name <pattern>] [-iname <pattern>] [-type f|d] [-perm <mode>] [-exec <command> {} ;] [-quit]";

    public IReadOnlyList<string> Examples { get; } = ["find flag", "find / -name \"*.txt\"", "find /var -type f", "find ~ -name \".*\"", "find / -perm -4000 2>/dev/null"];

    public void Execute(CommandContext context)
    {
        var arguments = context.Arguments;
        var paths = new List<string>();
        var filter = new Filter();
        var index = 0;
        IReadOnlyList<string>? exec = null;
        var quit = false;

        while (index < arguments.Count && !arguments[index].StartsWith('-'))
        {
            paths.Add(arguments[index++]);
        }

        while (index < arguments.Count)
        {
            var option = arguments[index++];

            switch (option)
            {
                case "-name" or "-iname":
                    if (index >= arguments.Count)
                    {
                        context.Error("Error.MissingArgument", Name, option);
                        return;
                    }

                    filter = filter with { Pattern = arguments[index++], IgnoreCase = option == "-iname" };
                    break;

                case "-type":
                    if (index >= arguments.Count || arguments[index] is not ("f" or "d"))
                    {
                        context.Error("Error.FindInvalidType");
                        return;
                    }

                    filter = filter with { Type = arguments[index++][0] };
                    break;

                case "-perm":
                    if (index >= arguments.Count || !PermissionTest.TryParse(arguments[index], out var permission))
                    {
                        context.Error("Error.FindInvalidPerm", index < arguments.Count ? arguments[index] : "");
                        return;
                    }

                    index++;
                    filter = filter with { Permission = permission };
                    break;

                // -exec runs a command for every match, {} standing for the match: find . -name "*.log" -exec cat {} ;
                case "-exec":
                    var end = index;
                    while (end < arguments.Count && arguments[end] is not (";" or "+"))
                    {
                        end++;
                    }

                    if (end >= arguments.Count || end == index)
                    {
                        context.Error("Error.MissingArgument", Name, option);
                        return;
                    }

                    exec = [.. arguments.Skip(index).Take(end - index)];
                    index = end + 1;
                    break;

                case "-quit":
                    quit = true;
                    break;

                default:
                    context.Error("Error.FindUnknownPredicate", option);
                    return;
            }
        }

        if (IsQuickSearch(context, paths, filter))
        {
            var name = paths[0];
            filter = new Filter(name, IgnoreCase: true, Contains: !Glob.HasWildcards(name));
            paths = ["/"];
        }

        if (paths.Count == 0)
        {
            paths.Add(".");
        }

        var search = new Search(context, filter, exec, quit);

        foreach (var path in paths)
        {
            if (context.Session.GetNode(path) is not { } start)
            {
                context.PathNotFound("Error.NoSuchFile", path);
                continue;
            }

            if (Visit(search, start, path))
            {
                break;
            }
        }
    }

    /// <summary><c>find secret</c> where "secret" is not an existing path: treat it as a name to look for.</summary>
    private static bool IsQuickSearch(CommandContext context, List<string> paths, Filter filter)
    {
        if (paths.Count != 1 || filter != new Filter())
        {
            return false;
        }

        var candidate = paths[0];
        var looksLikePath = candidate.Contains('/') || candidate.StartsWith('~') || candidate is "." or "..";

        return !looksLikePath && context.Session.GetNode(candidate) is null;
    }

    private sealed record Search(CommandContext Context, Filter Filter, IReadOnlyList<string>? Exec, bool Quit);

    /// <returns>True when the search should stop (<c>-quit</c>, or <c>-exec</c> started a shell).</returns>
    private bool Visit(Search search, VirtualNode node, string displayPath)
    {
        var context = search.Context;

        if (search.Filter.Matches(node))
        {
            if (search.Exec is { } exec)
            {
                if (RunExec(context, exec, displayPath))
                {
                    return true;
                }
            }
            else
            {
                context.Output.WriteLine(displayPath, node.IsDirectory ? OutputStyle.Directory : OutputStyle.Default);
            }

            if (search.Quit)
            {
                return true;
            }
        }

        if (node is not VirtualDirectory directory)
        {
            return false;
        }

        if (!context.Session.CanRead(directory) || !context.Session.CanEnter(directory))
        {
            context.Error("Error.PermissionDenied", Name, displayPath);
            return false;
        }

        foreach (var child in directory.SortedChildren())
        {
            if (Visit(search, child, TextHelpers.JoinDisplayPath(displayPath, child.Name)))
            {
                return true;
            }
        }

        return false;
    }

    private static readonly HashSet<string> Shells = new(StringComparer.Ordinal) { "sh", "bash", "dash", "zsh" };

    /// <summary>
    /// Runs the <c>-exec</c> command for one match, as the user find runs as. Starting a shell (<c>-exec /bin/sh \;</c>)
    /// gives the terminal that user – which is why sudo rights on find are as good as root (a classic GTFOBins trick).
    /// </summary>
    /// <returns>True if a shell was started.</returns>
    private bool RunExec(CommandContext context, IReadOnlyList<string> exec, string displayPath)
    {
        var program = exec[0];
        var commandName = program[(program.LastIndexOf('/') + 1)..];
        IReadOnlyList<string> arguments = [.. exec.Skip(1).Select(argument => argument.Replace("{}", displayPath, StringComparison.Ordinal))];

        if (Shells.Contains(commandName))
        {
            var terminal = context.Interpreter.Session;
            if (terminal.User == context.Session.User)
            {
                context.Output.WriteLine(context.Localize("Find.ShellSame", context.Session.User.Name), OutputStyle.Muted);
            }
            else
            {
                terminal.PushUser(context.Session.User, goHome: false);
                context.Output.WriteLine(context.Localize("Find.ShellEscape", context.Session.User.Name), OutputStyle.Muted);
            }

            return true;
        }

        if (context.Interpreter.FindCommand(commandName) is not { } command)
        {
            context.Error("Find.ExecNotFound", program);
            return false;
        }

        var inner = new CommandContext(command.Name, arguments, null, context.Session, context.Text, context.Interpreter);
        command.Execute(inner);
        context.Output.Append(inner.Output);
        return false;
    }

    private sealed record Filter(string? Pattern = null, bool IgnoreCase = false, bool Contains = false, char? Type = null, PermissionTest? Permission = null)
    {
        public bool Matches(VirtualNode node)
        {
            if (Permission is { } permission && !permission.Matches(node.Mode))
            {
                return false;
            }

            if (Type is 'f' && node.IsDirectory || Type is 'd' && !node.IsDirectory)
            {
                return false;
            }

            if (Pattern is null)
            {
                return true;
            }

            return Contains
                ? node.Name.Contains(Pattern, StringComparison.OrdinalIgnoreCase)
                : Glob.IsMatch(node.Name, Pattern, IgnoreCase);
        }
    }
}

/// <summary>
/// <c>-perm</c>: <c>-4000</c> = all these bits are set, <c>/222</c> = any of them is set, <c>644</c> = exactly
/// this mode. Symbolic modes work too, e.g. <c>-u=s</c> (set-user-ID) or <c>-o=w</c> (writable by everyone).
/// </summary>
internal sealed record PermissionTest(int Bits, char Kind)
{
    public static bool TryParse(string value, out PermissionTest test)
    {
        test = new PermissionTest(0, '=');
        var kind = value.Length > 0 && value[0] is '-' or '/' ? value[0] : '=';
        var mode = kind == '=' ? value : value[1..];

        if (mode.Length == 0 || !FilePermissions.TryApply(mode, 0, out var bits))
        {
            return false;
        }

        test = new PermissionTest(bits, kind);
        return true;
    }

    public bool Matches(int mode) => Kind switch
    {
        '-' => (mode & Bits) == Bits,
        '/' => Bits == 0 || (mode & Bits) != 0,
        _ => FilePermissions.ToOctal(mode) == FilePermissions.ToOctal(Bits),
    };
}
