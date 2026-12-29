using System.Globalization;
using System.Text;
using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>tar</c>: packs files into one archive (<c>-c</c>), lists it (<c>-t</c>) or unpacks it (<c>-x</c>). Its
/// <c>--checkpoint-action=exec=…</c> runs a command while it works – harmless, until the option comes from a file
/// <em>name</em> that a <c>*</c> in somebody else's script picked up.
/// </summary>
public sealed class TarCommand : ICommand
{
    private const string ActionOption = "--checkpoint-action=";

    // Archives are text in the simulated file system: a header line per file, then its content.
    private const string Magic = "ustar";
    private const string GzipMagic = "\u001f\u008b";

    public string Name => "tar";

    public string Usage => "tar -c|-t|-x [-z] -f <archive> [-C <folder>] [file]...";

    public IReadOnlyList<string> Examples { get; } = ["tar -czf /tmp/docs.tgz Documents", "tar -tf /tmp/docs.tgz", "tar -xf /tmp/docs.tgz -C /tmp"];

    private sealed record Entry(string Path, string Content);

    public void Execute(CommandContext context)
    {
        if (!TryParse(context, out var flags, out var archive, out var folder, out var operands, out var actions))
        {
            return;
        }

        if ("ctx".Count(flags.Contains) != 1)
        {
            context.Error("Tar.NeedsMode");
            return;
        }

        if (archive is null)
        {
            context.Error("Error.MissingArgument", Name, "-f");
            return;
        }

        if (flags.Contains('c'))
        {
            Create(context, archive, folder, operands, flags, actions);
            return;
        }

        if (Read(context, archive) is not { } entries)
        {
            return;
        }

        foreach (var entry in entries.Where(entry => operands.Count == 0 || operands.Any(operand => IsIn(entry.Path, operand))))
        {
            if (flags.Contains('t') || flags.Contains('v'))
            {
                context.Output.WriteLine(entry.Path);
            }

            if (flags.Contains('x'))
            {
                Extract(context, entry, folder);
            }
        }

        RunActions(context, actions);
    }

    /// <summary>Like the real tar: <c>czf x.tgz a b</c> without a dash works, and long options may come anywhere – even after the files.</summary>
    private bool TryParse(CommandContext context, out HashSet<char> flags, out string? archive, out string? folder, out List<string> operands, out List<string> actions)
    {
        (flags, archive, folder, operands, actions) = ([], null, null, [], []);
        var words = new Queue<string>(context.Arguments);
        var found = new List<string>();
        var checkpoints = false;
        var first = true;
        var optionsEnded = false;

        while (words.TryDequeue(out var word))
        {
            if (!optionsEnded && word == "--")
            {
                optionsEnded = true;
            }
            else if (!optionsEnded && word.StartsWith("--", StringComparison.Ordinal))
            {
                if (word.StartsWith("--checkpoint", StringComparison.Ordinal) && !word.StartsWith(ActionOption, StringComparison.Ordinal))
                {
                    checkpoints = true;
                }
                else if (word.StartsWith(ActionOption + "exec=", StringComparison.Ordinal))
                {
                    found.Add(word[(ActionOption.Length + "exec=".Length)..]);
                }
                else
                {
                    // The real tar stops here. This one goes on, so a mistyped file name can't break somebody's job for good.
                    context.Error("Tar.UnknownOption", word);
                }
            }
            else if (!optionsEnded && (word is ['-', _, ..] || first))
            {
                foreach (var flag in word.TrimStart('-'))
                {
                    if (!"ctxzvfC".Contains(flag))
                    {
                        context.Error("Error.InvalidOption", Name, flag);
                        return false;
                    }

                    flags.Add(flag);

                    if (flag is 'f' or 'C')
                    {
                        if (!words.TryDequeue(out var value))
                        {
                            context.Error("Error.MissingArgument", Name, "-" + flag);
                            return false;
                        }

                        (archive, folder) = flag == 'f' ? (value, folder) : (archive, value);
                    }
                }
            }
            else
            {
                operands.Add(word);
            }

            first = false;
        }

        // An action only happens at a checkpoint, so both options are needed.
        actions = checkpoints ? found : [];
        return true;
    }

    private void Create(CommandContext context, string archive, string? folder, List<string> operands, HashSet<char> flags, List<string> actions)
    {
        if (operands.Count == 0)
        {
            context.Error("Tar.EmptyArchive");
            return;
        }

        var session = context.Session;
        var entries = new List<Entry>();

        foreach (var operand in operands)
        {
            var path = folder is null ? operand : TextHelpers.JoinDisplayPath(folder, operand);

            if (session.GetNode(path) is { } node)
            {
                Collect(context, node, operand.TrimStart('/').TrimEnd('/'), session.Resolve(archive), entries);
            }
            else
            {
                context.Error("Tar.CannotStat", operand);
            }
        }

        foreach (var entry in entries.Where(_ => flags.Contains('v')))
        {
            context.Output.WriteLine(entry.Path);
        }

        var text = new StringBuilder();
        foreach (var entry in entries)
        {
            text.Append(CultureInfo.InvariantCulture, $"{entry.Path}\0{entry.Content.Length}\0{Magic}\n{entry.Content}\n");
        }

        var content = flags.Contains('z') ? GzipMagic + Convert.ToBase64String(Encoding.UTF8.GetBytes(text.ToString())) : text.ToString();
        if (FileWriter.Write(session, archive, content, append: false) is { } problem)
        {
            context.Error(problem, archive);
            return;
        }

        RunActions(context, actions);
    }

    private void Collect(CommandContext context, VirtualNode node, string path, string archive, List<Entry> entries)
    {
        switch (node)
        {
            case VirtualFile file when file.Path == archive:
                break;

            case VirtualFile file when context.Session.CanRead(file):
                entries.Add(new Entry(path, file.Content));
                break;

            case VirtualDirectory directory when context.Session.CanRead(directory) && context.Session.CanEnter(directory):
                foreach (var child in directory.SortedChildren().ToList())
                {
                    Collect(context, child, path.Length == 0 ? child.Name : path + "/" + child.Name, archive, entries);
                }

                break;

            default:
                context.Error("Error.PermissionDenied", Name, path);
                break;
        }
    }

    private List<Entry>? Read(CommandContext context, string archive)
    {
        if (context.ReadInputs([archive]) is not [var input])
        {
            return null;
        }

        try
        {
            var text = input.Content.StartsWith(GzipMagic, StringComparison.Ordinal)
                ? Encoding.UTF8.GetString(Convert.FromBase64String(input.Content[GzipMagic.Length..]))
                : input.Content;
            var entries = new List<Entry>();

            for (var position = 0; position < text.Length;)
            {
                var headerEnd = text.IndexOf('\n', position);
                if (headerEnd < 0 || text[position..headerEnd].Split('\0') is not [var path, var size, Magic]
                    || !int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var length)
                    || headerEnd + 1 + (long)length >= text.Length)
                {
                    throw new FormatException();
                }

                entries.Add(new Entry(path, text.Substring(headerEnd + 1, length)));
                position = headerEnd + 1 + length + 1;
            }

            return entries;
        }
        catch (FormatException)
        {
            context.Error("Tar.NotAnArchive");
            return null;
        }
    }

    private void Extract(CommandContext context, Entry entry, string? folder)
    {
        var session = context.Session;
        var path = session.Resolve(TextHelpers.JoinDisplayPath(folder ?? ".", entry.Path));

        // Make the folders on the way – as far as the user may.
        var missing = new Stack<string>();
        for (var parent = VirtualPath.GetParent(path); session.FileSystem.GetNode(parent) is null; parent = VirtualPath.GetParent(parent))
        {
            missing.Push(parent);
        }

        foreach (var directory in missing)
        {
            if (session.FileSystem.GetDirectory(VirtualPath.GetParent(directory)) is not { } above || !session.CanWrite(above))
            {
                context.Error("Error.PermissionDenied", Name, entry.Path);
                return;
            }

            session.FileSystem.CreateDirectory(directory, session.User.Name, FilePermissions.DefaultDirectory);
        }

        if (FileWriter.Write(session, path, entry.Content, append: false) is not null)
        {
            context.Error("Error.PermissionDenied", Name, entry.Path);
        }
    }

    private static void RunActions(CommandContext context, List<string> actions)
    {
        foreach (var action in actions)
        {
            context.Interpreter.RunLines(context.Session, [action], "tar", context.Output);
        }
    }

    private static bool IsIn(string path, string operand)
    {
        var name = operand.Trim('/');
        return path == name || path.StartsWith(name + "/", StringComparison.Ordinal);
    }

    /// <summary>What <c>file</c> says about an archive, or <c>null</c> if it isn't one.</summary>
    public static string? Describe(string content) =>
        content.StartsWith(GzipMagic, StringComparison.Ordinal) ? "gzip compressed data, from Unix"
        : content.Split('\n', 2)[0].EndsWith("\0" + Magic, StringComparison.Ordinal) ? "POSIX tar archive"
        : null;
}
