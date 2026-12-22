using System.Globalization;
using System.Text;
using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>Shared helpers for the network commands.</summary>
internal static class NetworkHelp
{
    /// <summary>The network the current machine is on, written like <c>192.0.2.0/24</c> – for tips.</summary>
    public static string Subnet(CommandContext context)
    {
        var address = context.Session.FileSystem.Network.HostOf(context.Session.FileSystem).Address;
        return address[..(address.LastIndexOf('.') + 1)] + "0/24";
    }

    public static HostLookup? Resolve(CommandContext context, string target)
    {
        var lookup = context.Session.FileSystem.Network.Resolve(target, context.Session.FileSystem);

        if (lookup is not null)
        {
            context.Interpreter.AddFoundHost(lookup.Host);
        }

        return lookup;
    }

    /// <summary>"Check the name – or find the machines first", after a name that doesn't exist.</summary>
    public static void HintFindHosts(CommandContext context) =>
        context.Output.Hint(context.Localize("Hint.FindHosts", Subnet(context)));

    /// <summary>A made-up but stable round-trip time for a machine, in milliseconds.</summary>
    public static double Latency(string address, int salt = 0)
    {
        var hash = address.Aggregate(17 + salt * 31, (current, c) => unchecked((current * 31) + c));
        return 0.2 + (Math.Abs(hash % 400) / 1000.0);
    }

    public static string Format(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary><c>ping &lt;host&gt;</c>: is a machine there and does it answer?</summary>
public sealed class PingCommand : ICommand
{
    public string Name => "ping";

    public string Usage => "ping [-c count] <host>";

    public IReadOnlyList<string> Examples { get; } = ["ping localhost", "ping -c 2 192.0.2.10"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("", out var arguments, valueFlags: "c"))
        {
            return;
        }

        var count = 4;

        if (arguments.Value('c') is { } value && (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count is < 1 or > 20))
        {
            context.Error("Ping.InvalidCount", value);
            return;
        }

        if (arguments.Operands.Count == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        if (arguments.Operands.Count > 1)
        {
            context.Error("Error.TooManyArguments", Name);
            return;
        }

        var target = arguments.Operands[0];
        var output = context.Output;

        // Linux-style output: never translated, invariant number format.
        if (NetworkHelp.Resolve(context, target) is not { } lookup)
        {
            if (!VirtualNetwork.IsAddress(target))
            {
                context.Error("Ping.UnknownHost", target);
                NetworkHelp.HintFindHosts(context);
                return;
            }

            var from = context.Session.FileSystem.Network.HostOf(context.Session.FileSystem).Address;
            output.WriteLine($"PING {target} ({target}) 56(84) bytes of data.");

            for (var i = 1; i <= count; i++)
            {
                output.WriteLine($"From {from} icmp_seq={i} Destination Host Unreachable");
            }

            output.WriteLine();
            output.WriteLine($"--- {target} ping statistics ---");
            output.WriteLine($"{count} packets transmitted, 0 received, +{count} errors, 100% packet loss, time {(count - 1) * 1000 + 60}ms");
            return;
        }

        output.WriteLine($"PING {lookup.Name} ({lookup.Address}) 56(84) bytes of data.");
        var times = new List<double>();

        for (var i = 1; i <= count; i++)
        {
            var time = lookup.Address == VirtualNetwork.Loopback ? 0.03 + (i % 3) * 0.01 : NetworkHelp.Latency(lookup.Address, i);
            times.Add(time);
            output.WriteLine($"64 bytes from {lookup.Address}: icmp_seq={i} ttl=64 time={NetworkHelp.Format(time, "0.000")} ms");
        }

        output.WriteLine();
        output.WriteLine($"--- {lookup.Name} ping statistics ---");
        output.WriteLine($"{count} packets transmitted, {count} received, 0% packet loss, time {(count - 1) * 1001}ms");
        output.WriteLine($"rtt min/avg/max = {NetworkHelp.Format(times.Min(), "0.000")}/{NetworkHelp.Format(times.Average(), "0.000")}/{NetworkHelp.Format(times.Max(), "0.000")} ms");
    }
}

/// <summary>
/// <c>nmap [-sV] [-sn] [-p ports] &lt;target&gt;</c>: which machines are up, and which ports (doors) are open on them.
/// A target is a name, an address or a whole <c>/24</c> network like <c>192.0.2.0/24</c>.
/// </summary>
public sealed class NmapCommand : ICommand
{
    private const int DefaultPortCount = 1000;

    public string Name => "nmap";

    public string Usage => "nmap [-sV] [-sn] [-p ports] <host | network/24>";

    public IReadOnlyList<string> Examples { get; } = ["nmap -sn 192.0.2.0/24", "nmap 192.0.2.10", "nmap -sV 192.0.2.10"];

    public void Execute(CommandContext context)
    {
        var versions = false;
        var discoveryOnly = false;
        HashSet<int>? ports = null;
        var portCount = DefaultPortCount;
        var targets = new List<string>();
        var arguments = context.Arguments;

        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];

            switch (argument)
            {
                case "-sV" or "-A":
                    versions = true;
                    break;
                case "-sn" or "-sP":
                    discoveryOnly = true;
                    break;
                // Accepted and ignored: they change how real nmap scans, not what it finds here.
                case "-Pn" or "-sS" or "-sT" or "-v" or "-T4" or "-T3" or "--open":
                    break;
                case "-p":
                    if (i + 1 >= arguments.Count)
                    {
                        context.Error("Error.MissingArgument", Name, "-p");
                        return;
                    }

                    if (!TryParsePorts(arguments[++i], out ports, out portCount))
                    {
                        context.Error("Nmap.InvalidPorts", arguments[i]);
                        return;
                    }

                    break;
                case var _ when argument.StartsWith("-p", StringComparison.Ordinal):
                    if (!TryParsePorts(argument[2..], out ports, out portCount))
                    {
                        context.Error("Nmap.InvalidPorts", argument[2..]);
                        return;
                    }

                    break;
                case var _ when argument.StartsWith('-'):
                    context.Error("Error.InvalidOption", Name, argument.TrimStart('-'));
                    return;
                default:
                    targets.Add(argument);
                    break;
            }
        }

        if (targets.Count == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        var network = context.Session.FileSystem.Network;
        var output = context.Output;
        var addresses = 0;
        var up = 0;
        var showedPorts = false;

        // Find the machines first, so a typo is reported before the scan "starts".
        var scans = new List<(string Target, IReadOnlyList<HostLookup> Hosts, int Addresses)>();

        foreach (var target in targets)
        {
            if (target.Contains('/'))
            {
                var parts = target.Split('/');

                if (parts.Length != 2 || !VirtualNetwork.IsAddress(parts[0]) || parts[1] != "24")
                {
                    context.Error("Nmap.OnlySlash24", target, NetworkHelp.Subnet(context));
                    return;
                }

                scans.Add((target, [.. network.InSubnet(parts[0]).Select(host => new HostLookup(host, host.Address, host.Hostname))], 256));
            }
            else if (network.Resolve(target, context.Session.FileSystem) is { } lookup)
            {
                scans.Add((target, [lookup], 1));
            }
            else if (VirtualNetwork.IsAddress(target))
            {
                scans.Add((target, [], 1));
            }
            else
            {
                output.WriteLine($"Failed to resolve \"{target}\".");
                NetworkHelp.HintFindHosts(context);
            }
        }

        // Linux-style output: never translated, invariant number format.
        output.WriteLine($"Starting Nmap 7.94 ( https://nmap.org ) at {context.Session.FileSystem.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC");

        foreach (var (target, hosts, count) in scans)
        {
            addresses += count;
            up += hosts.Count;

            if (hosts.Count == 0 && count == 1)
            {
                output.WriteLine("Note: Host seems down. If it is really up, but blocking our ping probes, try -Pn");
            }

            foreach (var lookup in hosts)
            {
                context.Interpreter.AddFoundHost(lookup.Host);
                output.WriteLine($"Nmap scan report for {lookup.Name} ({lookup.Address})");
                output.WriteLine($"Host is up ({NetworkHelp.Format(NetworkHelp.Latency(lookup.Address) / 1000, "0.00000")}s latency).");

                if (!discoveryOnly)
                {
                    showedPorts |= WritePorts(output, lookup, ports, portCount, versions);
                }

                if (!discoveryOnly && hosts.Count > 1)
                {
                    output.WriteLine();
                }
            }
        }

        if (scans.Count == 0)
        {
            output.WriteLine("WARNING: No targets were specified, so 0 hosts scanned.");
        }

        var seconds = discoveryOnly ? 2.05 + up * 0.01 : 0.11 + addresses * 0.009 + up * 0.04;
        output.WriteLine($"Nmap done: {addresses} IP address{(addresses == 1 ? "" : "es")} ({up} host{(up == 1 ? "" : "s")} up) scanned in {NetworkHelp.Format(seconds, "0.00")} seconds");

        if (showedPorts && !versions)
        {
            output.Hint(context.Localize("Nmap.TipVersions"));
        }
    }

    /// <summary>Writes the port table. Returns <c>true</c> if any open port was shown.</summary>
    private static bool WritePorts(CommandOutput output, HostLookup lookup, HashSet<int>? ports, int portCount, bool versions)
    {
        var open = lookup.Host.Services.Where(service => ports is null || ports.Contains(service.Port)).ToList();

        if (open.Count == 0)
        {
            output.WriteLine($"All {portCount} scanned ports on {lookup.Name} ({lookup.Address}) are in ignored states.");
            output.WriteLine($"Not shown: {portCount} closed tcp ports (conn-refused)");
            return false;
        }

        if (portCount > open.Count)
        {
            output.WriteLine($"Not shown: {portCount - open.Count} closed tcp ports (conn-refused)");
        }

        var portWidth = Math.Max("PORT".Length, open.Max(service => $"{service.Port}/tcp".Length)) + 1;
        var serviceWidth = Math.Max("SERVICE".Length, open.Max(service => service.Name.Length)) + 1;

        output.WriteLine(("PORT".PadRight(portWidth) + "STATE " + (versions ? "SERVICE".PadRight(serviceWidth) + "VERSION" : "SERVICE")).TrimEnd());

        foreach (var service in open)
        {
            var line = $"{service.Port}/tcp".PadRight(portWidth) + "open  " + (versions ? service.Name.PadRight(serviceWidth) + service.Version : service.Name);
            output.WriteLine(line.TrimEnd());
        }

        return true;
    }

    /// <summary><c>22</c>, <c>22,80,8080</c>, <c>1-1024</c> or <c>-</c> (all of them).</summary>
    private static bool TryParsePorts(string text, out HashSet<int>? ports, out int count)
    {
        ports = null;
        count = 0;

        if (text == "-")
        {
            count = 65535;
            return true;
        }

        var result = new HashSet<int>();

        foreach (var part in text.Split(','))
        {
            var range = part.Split('-');

            if (range.Length is < 1 or > 2
                || !int.TryParse(range[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first)
                || first is < 1 or > 65535)
            {
                return false;
            }

            var last = first;

            if (range.Length == 2 && (!int.TryParse(range[1], NumberStyles.None, CultureInfo.InvariantCulture, out last) || last < first || last > 65535))
            {
                return false;
            }

            for (var port = first; port <= last; port++)
            {
                result.Add(port);
            }
        }

        ports = result;
        count = result.Count;
        return true;
    }
}

/// <summary><c>ssh user@host</c>: log in to another machine. The terminal is then on that machine until <c>exit</c>.</summary>
public sealed class SshCommand : ICommand
{
    public string Name => "ssh";

    public string Usage => "ssh [-p port] user@host";

    public IReadOnlyList<string> Examples { get; } = ["ssh admin@192.0.2.10", "exit"];

    public void Execute(CommandContext context)
    {
        if (!context.TryParseOptions("", out var arguments, valueFlags: "pl"))
        {
            return;
        }

        if (arguments.Operands.Count == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        if (arguments.Operands.Count > 1)
        {
            context.Error("Ssh.RemoteCommand");
            return;
        }

        var port = 22;

        if (arguments.Value('p') is { } portText && (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535))
        {
            context.Error("Ssh.BadPort", portText);
            return;
        }

        var destination = arguments.Operands[0];
        var at = destination.LastIndexOf('@');
        var hostName = destination[(at + 1)..];
        var userName = at >= 0 ? destination[..at] : arguments.Value('l') ?? context.Session.User.Name;

        if (hostName.Length == 0 || userName.Length == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        if (NetworkHelp.Resolve(context, hostName) is not { } lookup)
        {
            if (VirtualNetwork.IsAddress(hostName))
            {
                context.Error("Ssh.NoRoute", hostName, port);
            }
            else
            {
                context.Error("Ssh.UnknownHost", hostName);
                NetworkHelp.HintFindHosts(context);
            }

            return;
        }

        if (lookup.Host.Service(port) is not { IsSsh: true })
        {
            context.Error("Ssh.Refused", hostName, port);
            return;
        }

        // Like ~/.ssh/known_hosts: the first visit to a machine is remembered.
        if (context.Interpreter.AddKnownHost(lookup.Address))
        {
            context.Output.WriteLine(context.Localize("Ssh.KnownHost", hostName), OutputStyle.Warning);
        }

        var interpreter = context.Interpreter;
        var from = context.Session.FileSystem.Hostname;

        context.RequestInput(context.Localize("Ssh.Password", userName, hostName), secret: true, (password, output) =>
        {
            var host = lookup.Host;

            // ssh never logs in to an account without a password – and never says whether the user name was right.
            if (host.FileSystem.FindUser(userName) is not { CanLogIn: true, RequiresPassword: true } user || !user.Accepts(password))
            {
                output.Error(context.Localize("Ssh.Denied", userName, hostName));
                output.Hint(context.Localize("Ssh.DeniedHint"));
                return;
            }

            var remote = new ShellSession(host.FileSystem, user.Name);
            interpreter.Connect(remote);

            if (host.FileSystem.GetFile("/etc/motd") is { } motd)
            {
                foreach (var line in TextHelpers.SplitLines(motd.Content))
                {
                    output.WriteLine(line);
                }

                output.WriteLine();
            }

            output.WriteLine(context.Localize("Ssh.Connected", user.Name, host.Hostname, from), OutputStyle.Muted);
        });
    }
}

/// <summary><c>curl [-i] [-I] &lt;url&gt;</c>: fetch a web page and show its source.</summary>
public sealed class CurlCommand : ICommand
{
    public string Name => "curl";

    public string Usage => "curl [-i] [-I] <url>";

    public IReadOnlyList<string> Examples { get; } = ["curl http://192.0.2.10/", "curl http://192.0.2.10/robots.txt", "curl -i http://192.0.2.10/"];

    public void Execute(CommandContext context)
    {
        // -s (silent), -L (follow redirects), -k (insecure) and -v change nothing here, so they are simply accepted.
        if (!context.TryParseOptions("iIsSLkv", out var arguments))
        {
            return;
        }

        if (arguments.Operands.Count == 0)
        {
            context.Error("Error.MissingOperand", Name);
            return;
        }

        foreach (var url in arguments.Operands)
        {
            Fetch(context, url, includeHeaders: arguments.Has('i') || arguments.Has('I'), bodyToo: !arguments.Has('I'));
        }
    }

    private static void Fetch(CommandContext context, string url, bool includeHeaders, bool bodyToo)
    {
        var rest = url;
        var scheme = "http";
        var schemeEnd = rest.IndexOf("://", StringComparison.Ordinal);

        if (schemeEnd >= 0)
        {
            scheme = rest[..schemeEnd].ToLowerInvariant();
            rest = rest[(schemeEnd + 3)..];
        }

        if (scheme is not ("http" or "https"))
        {
            context.Error("Curl.Protocol", scheme);
            return;
        }

        var pathStart = rest.IndexOfAny(['/', '?', '#']);
        var authority = pathStart < 0 ? rest : rest[..pathStart];
        var path = pathStart < 0 ? "/" : rest[pathStart..];
        authority = authority[(authority.LastIndexOf('@') + 1)..];

        var port = scheme == "https" ? 443 : 80;
        var colon = authority.IndexOf(':');

        if (colon >= 0)
        {
            if (!int.TryParse(authority[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
            {
                context.Error("Curl.BadPort", url);
                return;
            }

            authority = authority[..colon];
        }

        if (authority.Length == 0)
        {
            context.Error("Curl.BadUrl", url);
            return;
        }

        if (NetworkHelp.Resolve(context, authority) is not { } lookup)
        {
            if (VirtualNetwork.IsAddress(authority))
            {
                context.Error("Curl.NoRoute", authority, port);
            }
            else
            {
                context.Error("Curl.UnknownHost", authority);
                NetworkHelp.HintFindHosts(context);
            }

            return;
        }

        var host = lookup.Host;

        if (host.Service(port) is not { } service)
        {
            context.Error("Curl.Refused", authority, port);

            // A friendly nudge when the web server is just on another port, like 8080.
            if (host.Services.FirstOrDefault(other => other.IsWeb) is { } web)
            {
                context.Output.Hint(context.Localize("Curl.TryPort", authority, web.Port, $"curl http://{authority}:{web.Port}/"));
            }

            return;
        }

        if (!service.IsWeb)
        {
            context.Error("Curl.NotHttp");
            context.Output.Hint(context.Localize("Curl.NotWeb", port, service.Name));
            return;
        }

        var response = WebServer.Get(host.FileSystem, service, path);
        var output = context.Output;

        if (includeHeaders)
        {
            output.WriteLine($"HTTP/1.1 {response.Status} {response.Reason}", OutputStyle.Muted);
            output.WriteLine($"Server: {response.Server}", OutputStyle.Muted);
            output.WriteLine($"Content-Type: {response.ContentType}", OutputStyle.Muted);
            output.WriteLine($"Content-Length: {Encoding.UTF8.GetByteCount(response.Body)}", OutputStyle.Muted);
            output.WriteLine();
        }

        if (bodyToo)
        {
            foreach (var line in TextHelpers.SplitLines(response.Body))
            {
                output.WriteLine(line);
            }
        }
    }
}
