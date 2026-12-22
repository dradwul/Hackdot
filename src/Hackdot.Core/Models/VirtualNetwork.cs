using System.Net;
using System.Net.Sockets;
using Hackdot.Core.Models.Definitions;

namespace Hackdot.Core.Models;

/// <summary>A program answering on a port of a <see cref="VirtualHost"/>.</summary>
public sealed record NetworkService(int Port, string Name, string? Version = null, string? Root = null, SiteDefinition? Site = null)
{
    public const string DefaultWebRoot = "/var/www/html";

    /// <summary>Serves web pages that <c>curl</c> can fetch.</summary>
    public bool IsWeb => Name is "http" or "https" or "http-alt" or "http-proxy" || Root is not null || Site is not null;

    /// <summary>Lets you log in with <c>ssh</c>.</summary>
    public bool IsSsh => Name == "ssh";

    /// <summary>The folder web pages are served from.</summary>
    public string WebRoot => Root ?? DefaultWebRoot;
}

/// <summary>A machine on the network: its own file system (with users and a hostname), an address and its services.</summary>
public sealed class VirtualHost
{
    public VirtualHost(VirtualFileSystem fileSystem, string address, IEnumerable<NetworkService> services)
    {
        FileSystem = fileSystem;
        Address = address;
        Services = [.. services.OrderBy(service => service.Port)];
    }

    public VirtualFileSystem FileSystem { get; }

    public string Hostname => FileSystem.Hostname;

    public string Address { get; }

    /// <summary>Open ports, lowest first.</summary>
    public IReadOnlyList<NetworkService> Services { get; }

    public NetworkService? Service(int port) => Services.FirstOrDefault(service => service.Port == port);
}

/// <summary>The result of looking up a name or address: the machine and the address it was reached on.</summary>
public sealed record HostLookup(VirtualHost Host, string Address, string Name);

/// <summary>
/// The machines a mission's computer can reach. Every machine on it shares this object, so you can <c>ssh</c>
/// on from a machine you logged in to. Names work everywhere, as if they were all in DNS.
/// </summary>
public sealed class VirtualNetwork
{
    /// <summary>The player's address when a mission doesn't say (a documentation address, RFC 5737).</summary>
    public const string DefaultAddress = "192.0.2.5";

    public const string Loopback = "127.0.0.1";

    public VirtualNetwork(VirtualHost local, IEnumerable<VirtualHost>? others = null)
    {
        Local = local;
        Hosts = [local, .. others ?? []];
    }

    /// <summary>The player's own machine.</summary>
    public VirtualHost Local { get; }

    /// <summary>Every machine, the player's own first.</summary>
    public IReadOnlyList<VirtualHost> Hosts { get; }

    /// <summary>What a computer answers on when the mission doesn't say: ssh, and a web server for <c>/var/www/html</c>.</summary>
    public static IReadOnlyList<NetworkService> DefaultServices { get; } =
    [
        new(22, "ssh", "OpenSSH 9.6p1 Ubuntu 3ubuntu13"),
        new(80, "http", "nginx 1.24.0 (Ubuntu)"),
    ];

    /// <summary>A network with just this one computer on it.</summary>
    public static VirtualNetwork Alone(VirtualFileSystem fileSystem) =>
        new(new VirtualHost(fileSystem, DefaultAddress, DefaultServices));

    /// <summary>The machine a file system belongs to.</summary>
    public VirtualHost HostOf(VirtualFileSystem fileSystem) =>
        Hosts.FirstOrDefault(host => host.FileSystem == fileSystem) ?? Local;

    /// <summary>
    /// Finds a machine by name or address, seen from <paramref name="from"/>: <c>localhost</c> is the machine you
    /// are on. Returns <c>null</c> for an unknown name or an address where nothing answers.
    /// </summary>
    public HostLookup? Resolve(string target, VirtualFileSystem from)
    {
        var name = target.TrimEnd('.');

        if (name.Equals("localhost", StringComparison.OrdinalIgnoreCase) || name == Loopback)
        {
            return new HostLookup(HostOf(from), Loopback, "localhost");
        }

        return Hosts.FirstOrDefault(host => host.Address == name || host.Hostname.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found
            ? new HostLookup(found, found.Address, found.Hostname)
            : null;
    }

    /// <summary>Whether the text is an IPv4 address like <c>192.0.2.10</c> (not a name).</summary>
    public static bool IsAddress(string text) =>
        text.Count(c => c == '.') == 3 && IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetwork;

    /// <summary>The machines in a <c>/24</c> network like <c>192.0.2.0/24</c>, in address order.</summary>
    public IReadOnlyList<VirtualHost> InSubnet(string network)
    {
        var prefix = network[..(network.LastIndexOf('.') + 1)];
        return [.. Hosts.Where(host => host.Address.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(host => int.Parse(host.Address[prefix.Length..], System.Globalization.CultureInfo.InvariantCulture))];
    }
}
