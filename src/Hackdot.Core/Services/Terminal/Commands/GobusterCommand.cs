using System.Globalization;
using System.Text;
using Hackdot.Core.Models;
using Hackdot.Core.Services.Web;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>gobuster dir -u &lt;url&gt; -w &lt;wordlist&gt;</c>: ask a web server for every name in a list, to find the pages and
/// folders nobody links to.
/// </summary>
public sealed class GobusterCommand : ICommand
{
    public const string DefaultWordlist = "/usr/share/wordlists/web.txt";

    /// <summary>Plenty for any mission, and never a hang in the browser.</summary>
    private const int MaxWords = 5000;

    private const string Line = "========================================";

    public string Name => "gobuster";

    public string Usage => "gobuster dir -u <url> -w <wordlist> [-x extensions]";

    public IReadOnlyList<string> Examples { get; } =
        [$"gobuster dir -u http://192.0.2.10/ -w {DefaultWordlist}", $"gobuster dir -u http://192.0.2.10/ -w {DefaultWordlist} -x txt,html"];

    public void Execute(CommandContext context)
    {
        string? url = null;
        string? wordlist = null;
        var extensions = new List<string> { "" };
        var modes = new List<string>();

        for (var i = 0; i < context.Arguments.Count; i++)
        {
            var argument = context.Arguments[i];

            // -q (quiet) and -t (threads) change nothing that matters here, so they are simply accepted.
            if (argument is "-q" or "--quiet")
            {
                continue;
            }

            if (argument is "-u" or "--url" or "-w" or "--wordlist" or "-x" or "--extensions" or "-t" or "--threads")
            {
                if (++i >= context.Arguments.Count)
                {
                    context.Error("Error.MissingArgument", Name, argument);
                    return;
                }

                var value = context.Arguments[i];

                switch (argument.TrimStart('-')[0])
                {
                    case 'u':
                        url = value;
                        break;
                    case 'w':
                        wordlist = value;
                        break;
                    case 'x':
                        extensions.AddRange(value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(extension => "." + extension.TrimStart('.')));
                        break;
                }
            }
            else if (argument.StartsWith('-'))
            {
                context.Error("Error.InvalidOption", Name, argument.TrimStart('-'));
                return;
            }
            else
            {
                modes.Add(argument);
            }
        }

        if (modes is not ["dir"])
        {
            context.Error("Gobuster.Mode");
            context.Output.Hint(context.Localize("Gobuster.TipUsage", DefaultWordlist));
            return;
        }

        if (url is null || wordlist is null)
        {
            context.Error("Gobuster.Required", url is null ? "url" : "wordlist");
            context.Output.Hint(context.Localize("Gobuster.TipUsage", DefaultWordlist));
            return;
        }

        if (ReadWords(context, wordlist) is { } words && FindServer(context, url) is var (address, host, service))
        {
            Scan(context, address, host, service, wordlist, [.. words.SelectMany(word => extensions.Select(extension => word + extension)).Distinct()]);
        }
    }

    private List<string>? ReadWords(CommandContext context, string path)
    {
        var node = context.Session.GetNode(path);

        if (node is not VirtualFile file)
        {
            context.Error(node is null ? "Error.NoSuchFile" : "Error.IsADirectory", Name, path);
            return null;
        }

        if (!context.Session.CanRead(file))
        {
            context.Error("Error.PermissionDenied", Name, path);
            return null;
        }

        return [.. TextHelpers.SplitLines(file.Content)
            .Select(word => word.Trim().Trim('/'))
            .Where(word => word.Length > 0 && !word.StartsWith('#'))
            .Take(MaxWords)];
    }

    private static (WebAddress Address, VirtualHost Host, NetworkService Service)? FindServer(CommandContext context, string url)
    {
        if (WebAddress.Parse(url, out _) is not { } address)
        {
            context.Error("Gobuster.BadUrl", url);
            return null;
        }

        if (NetworkHelp.Resolve(context, address.Host) is not { } lookup)
        {
            context.Error("Gobuster.Unreachable", address.Origin);

            if (!VirtualNetwork.IsAddress(address.Host))
            {
                NetworkHelp.HintFindHosts(context);
            }

            return null;
        }

        if (lookup.Host.Service(address.Port) is not { IsWeb: true } service)
        {
            context.Error("Gobuster.Unreachable", address.Origin);
            return null;
        }

        return (address, lookup.Host, service);
    }

    // Linux-style output: never translated.
    private static void Scan(CommandContext context, WebAddress address, VirtualHost host, NetworkService service, string wordlist, List<string> names)
    {
        var output = context.Output;
        var folder = address.Path.Split('?', '#')[0].TrimEnd('/');
        var width = Math.Min(20, names.Select(name => name.Length + 2).DefaultIfEmpty(0).Max());
        var found = 0;

        output.WriteLine(Line, OutputStyle.Muted);
        output.WriteLine("Gobuster v3.6");
        output.WriteLine($"[+] Url:       {address.Origin}{folder}/");
        output.WriteLine($"[+] Wordlist:  {wordlist}");
        output.WriteLine(Line, OutputStyle.Muted);

        foreach (var name in names)
        {
            var response = WebServer.Get(host.FileSystem, service, $"{folder}/{Uri.EscapeDataString(name)}");

            if (response.Status is 404 or 400)
            {
                continue;
            }

            found++;
            var size = Encoding.UTF8.GetByteCount(response.Body).ToString(CultureInfo.InvariantCulture);
            var location = response.Location is { } to ? $" [--> {to}]" : "";
            output.WriteLine($"{("/" + name).PadRight(width)} (Status: {response.Status}) [Size: {size}]{location}");
        }

        output.WriteLine(Line, OutputStyle.Muted);
        output.WriteLine($"Finished: {names.Count} names tried, {found} found");

        if (found == 0 && wordlist != DefaultWordlist)
        {
            output.Hint(context.Localize("Gobuster.TipWordlist", DefaultWordlist));
        }
        else if (found > 0)
        {
            output.Hint(context.Localize("Gobuster.TipOpen", address.Origin + folder + "/"));
        }
    }
}
