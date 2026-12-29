using System.Text;
using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>file &lt;path&gt; ...</c>: what kind of file it really is – judged by its content, not its name.
/// A <c>.jpg</c> that is really text, or a program hidden as <c>notes.txt</c>, gives itself away here.
/// </summary>
public sealed class FileCommand : ICommand
{
    public string Name => "file";

    public string Usage => "file <file> ...";

    public IReadOnlyList<string> Examples { get; } = ["file /etc/passwd", "file /etc /etc/hostname"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("", out var arguments))
        {
            return;
        }

        if (arguments.Operands.Count == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        foreach (var path in arguments.Operands)
        {
            // Linux-style output: never translated.
            var description = context.Session.GetNode(path) switch
            {
                null => $"cannot open `{path}' (No such file or directory)",
                VirtualDirectory => "directory",
                VirtualFile file when !context.Session.CanRead(file) => "regular file, no read permission",
                VirtualFile file => Describe(file.Content),
                _ => "data",
            };

            context.Output.WriteLine($"{path}: {description}");
        }
    }

    /// <summary>Recognises a file by its first bytes ("magic number") and what it contains – like the real <c>file</c>.</summary>
    public static string Describe(string content)
    {
        if (content.Length == 0)
        {
            return "empty";
        }

        if (content.StartsWith("\u007fELF", StringComparison.Ordinal))
        {
            return "ELF 64-bit LSB executable, x86-64, dynamically linked, stripped";
        }

        // JPEG starts with the bytes FF D8 FF.
        if (content.Length >= 3 && content[0] == (char)0xFF && content[1] == (char)0xD8 && content[2] == (char)0xFF)
        {
            // Photos straight from a camera or phone carry an "Exif" block with the camera's details.
            return content.Length >= 10 && content.AsSpan(6, 4).SequenceEqual("Exif")
                ? "JPEG image data, Exif standard"
                : "JPEG image data, JFIF standard 1.01";
        }

        if (content.StartsWith("\u0089PNG", StringComparison.Ordinal))
        {
            return "PNG image data";
        }

        if (content.StartsWith("%PDF", StringComparison.Ordinal))
        {
            return "PDF document";
        }

        if (content.StartsWith("PK\u0003\u0004", StringComparison.Ordinal))
        {
            return "Zip archive data";
        }

        if (TarCommand.Describe(content) is { } archive)
        {
            return archive;
        }

        if (content.StartsWith("#!", StringComparison.Ordinal))
        {
            var interpreter = content[2..].Split('\n')[0].Trim().Split(' ')[^1];
            var name = interpreter[(interpreter.LastIndexOf('/') + 1)..];
            return name switch
            {
                "bash" => "Bourne-Again shell script, ASCII text executable",
                "sh" => "POSIX shell script, ASCII text executable",
                _ => $"{name} script, ASCII text executable",
            };
        }

        if (content.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
        {
            return "data";
        }

        return content.All(char.IsAscii) ? "ASCII text" : "UTF-8 Unicode text";
    }
}

/// <summary>
/// <c>strings &lt;file&gt;</c>: prints the readable text hidden in a binary file – runs of at least four printable
/// characters. The first look a malware analyst takes at an unknown program.
/// </summary>
public sealed class StringsCommand : ICommand
{
    private const int DefaultMinimum = 4;

    public string Name => "strings";

    public string Usage => "strings [-n length] [file]";

    public IReadOnlyList<string> Examples { get; } = ["strings /etc/hostname", "strings -n 8 /etc/passwd"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("", out var arguments, valueFlags: "n"))
        {
            return;
        }

        var minimum = DefaultMinimum;
        if (arguments.Value('n') is { } value && (!int.TryParse(value, out minimum) || minimum < 1))
        {
            context.Error("Strings.InvalidLength", value);
            return;
        }

        foreach (var input in context.ReadInputs(arguments.Operands))
        {
            foreach (var text in Find(input.Content, minimum))
            {
                context.Output.WriteLine(text);
            }
        }
    }

    /// <summary>Every run of at least <paramref name="minimum"/> printable ASCII characters (tabs count, like GNU strings).</summary>
    public static IEnumerable<string> Find(string content, int minimum = DefaultMinimum)
    {
        var run = new StringBuilder();

        foreach (var c in content.Append('\0'))
        {
            if (c is >= ' ' and <= '~' or '\t')
            {
                run.Append(c);
                continue;
            }

            if (run.Length >= minimum)
            {
                yield return run.ToString();
            }

            run.Clear();
        }
    }
}
