using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary><c>sha256sum [file ...]</c>: the SHA-256 hash of a file, or of piped text.</summary>
public sealed class Sha256SumCommand : ICommand
{
    public string Name => "sha256sum";

    public string Usage => "sha256sum [file ...]";

    public IReadOnlyList<string> Examples { get; } = ["echo -n sunshine | sha256sum", "sha256sum notes.txt"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("", out var arguments))
        {
            return;
        }

        foreach (var input in context.ReadInputs(arguments.Operands))
        {
            context.Output.WriteLine($"{PasswordHash.Sha256(input.Content)}  {input.Label ?? "-"}");
        }
    }
}

/// <summary>
/// <c>john [--wordlist=file] [--rules] &lt;hashes&gt;</c>: guess the passwords behind SHA-256 hashes, word by word.
/// Cracked ones are remembered in <c>~/.john/john.pot</c>, like the real John the Ripper; <c>--show</c> lists them.
/// </summary>
public sealed class JohnCommand : ICommand
{
    public const string DefaultWordlist = "/usr/share/wordlists/common.txt";

    /// <summary>Plenty for any mission, and never a hang in the browser.</summary>
    private const int MaxWords = 5000;

    public string Name => "john";

    public string Usage => "john [--wordlist=file] [--rules] [--show] <hash file>";

    public IReadOnlyList<string> Examples { get; } =
        ["john hashes.txt", "john --rules hashes.txt", "john --wordlist=words.txt hashes.txt", "john --show hashes.txt"];

    public void Execute(CommandContext context)
    {
        var wordlist = DefaultWordlist;
        var rules = false;
        var show = false;
        var files = new List<string>();

        for (var i = 0; i < context.Arguments.Count; i++)
        {
            var argument = context.Arguments[i];

            if (argument is "--wordlist" or "-w")
            {
                if (++i >= context.Arguments.Count)
                {
                    context.Error("Error.MissingArgument", Name, argument);
                    return;
                }

                wordlist = context.Arguments[i];
            }
            else if (argument.StartsWith("--wordlist=", StringComparison.Ordinal) || argument.StartsWith("-w=", StringComparison.Ordinal))
            {
                wordlist = argument[(argument.IndexOf('=') + 1)..];
            }
            else if (argument == "--rules")
            {
                rules = true;
            }
            else if (argument == "--show")
            {
                show = true;
            }
            else if (argument.StartsWith("--format=", StringComparison.OrdinalIgnoreCase))
            {
                if (!argument.EndsWith("=raw-sha256", StringComparison.OrdinalIgnoreCase))
                {
                    context.Error("John.Format");
                    return;
                }
            }
            else if (argument.StartsWith('-') && argument.Length > 1)
            {
                context.Error("Error.InvalidOption", Name, argument.TrimStart('-'));
                return;
            }
            else
            {
                files.Add(argument);
            }
        }

        var inputs = context.ReadInputs(files);

        if (inputs.Count == 0)
        {
            return;
        }

        var entries = inputs.SelectMany(input => PasswordHash.Find(input.Content)).Distinct().ToList();

        if (entries.Count == 0)
        {
            context.Error("John.NoHashes");
            return;
        }

        var known = ReadPot(context.Session);

        if (show)
        {
            Show(context.Output, entries, known);
            return;
        }

        var words = context.Session.GetNode(wordlist);

        if (words is not VirtualFile list)
        {
            context.Error(words is null ? "Error.NoSuchFile" : "Error.IsADirectory", Name, wordlist);
            return;
        }

        if (!context.Session.CanRead(list))
        {
            context.Error("Error.PermissionDenied", Name, wordlist);
            return;
        }

        Crack(context, entries, TextHelpers.SplitLines(list.Content).Take(MaxWords), rules, known);
    }

    // Linux-style output: never translated.
    private static void Crack(CommandContext context, List<HashEntry> entries, IEnumerable<string> words, bool rules, Dictionary<string, string> known)
    {
        var output = context.Output;
        var left = entries.Select(entry => entry.Hash).ToHashSet(StringComparer.Ordinal);
        var cracked = 0;
        output.WriteLine($"Loaded {Count(entries.Count)} (Raw-SHA256)");

        foreach (var guess in words.Select(word => word.Trim()).Where(word => word.Length > 0).SelectMany(word => PasswordHash.Guesses(word, rules)))
        {
            if (left.Count == 0)
            {
                break;
            }

            var hash = PasswordHash.Sha256(guess);

            if (!left.Remove(hash))
            {
                continue;
            }

            known[hash] = guess;

            foreach (var entry in entries.Where(entry => entry.Hash == hash))
            {
                output.Write(guess.PadRight(16), OutputStyle.Success).WriteLine($" ({entry.Account})");
                cracked++;
            }
        }

        output.WriteLine($"{Count(cracked)} cracked, {entries.Count - cracked} left");

        if (cracked > 0)
        {
            WritePot(context.Session, known);
        }

        if (!rules && cracked < entries.Count)
        {
            output.Hint(context.Localize("John.TipRules"));
        }
        else if (cracked == 0)
        {
            output.Hint(context.Localize("John.TipWordlist"));
        }
    }

    private static void Show(CommandOutput output, List<HashEntry> entries, Dictionary<string, string> known)
    {
        var cracked = entries.Where(entry => known.ContainsKey(entry.Hash)).ToList();

        foreach (var entry in cracked)
        {
            output.WriteLine($"{entry.Account}:{known[entry.Hash]}");
        }

        output.WriteLine($"{Count(cracked.Count)} cracked, {entries.Count - cracked.Count} left");
    }

    private static string Count(int hashes) => $"{hashes} password hash{(hashes == 1 ? "" : "es")}";

    private static string PotPath(ShellSession session) => session.User.Home + "/.john/john.pot";

    private static Dictionary<string, string> ReadPot(ShellSession session)
    {
        var known = new Dictionary<string, string>(StringComparer.Ordinal);

        if (session.FileSystem.GetFile(PotPath(session)) is { } pot)
        {
            foreach (var line in TextHelpers.SplitLines(pot.Content))
            {
                if (line.IndexOf(':') is var colon and > 0)
                {
                    known[line[..colon]] = line[(colon + 1)..];
                }
            }
        }

        return known;
    }

    private static void WritePot(ShellSession session, Dictionary<string, string> known) =>
        session.FileSystem.WriteFile(
            PotPath(session),
            string.Concat(known.Select(entry => $"{entry.Key}:{entry.Value}\n")),
            session.User.Name,
            FilePermissions.Parse("600"),
            session.FileSystem.Now);
}
