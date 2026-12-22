namespace Hackdot.Core.Models.Definitions;

/// <summary>
/// The other machines a mission's computer can reach, in the mission JSON as <c>"network"</c>.
/// Everything is pretend: the addresses are documentation addresses (RFC 5737) and nothing leaves the browser.
/// </summary>
/// <example>
/// <code>
/// "network": {
///   "address": "192.0.2.5",
///   "hosts": [
///     {
///       "hostname": "lab-web",
///       "address": "192.0.2.10",
///       "services": [
///         { "port": 22, "name": "ssh", "version": "OpenSSH 9.6p1 Ubuntu" },
///         { "port": 80, "name": "http", "version": "nginx 1.24.0" }
///       ],
///       "fileSystem": { "users": [ … ], "files": [ … ] }
///     }
///   ]
/// }
/// </code>
/// </example>
public sealed class NetworkDefinition
{
    /// <summary>The player's own address. Defaults to <see cref="VirtualNetwork.DefaultAddress"/>.</summary>
    public string? Address { get; set; }

    /// <summary>What answers on the player's own machine. Defaults to ssh and a web server.</summary>
    public List<ServiceDefinition>? Services { get; set; }

    public List<HostDefinition> Hosts { get; set; } = [];
}

public sealed class HostDefinition
{
    public required string Hostname { get; set; }

    /// <summary>An IPv4 address, e.g. <c>192.0.2.10</c>.</summary>
    public required string Address { get; set; }

    public List<ServiceDefinition> Services { get; set; } = [];

    /// <summary>The machine's files and users, on top of the shared server base (<c>FileSystems/server.json</c>).</summary>
    public FileSystemDefinition FileSystem { get; set; } = new();
}

/// <summary>A program that answers on a port: <c>nmap</c> finds it, <c>ssh</c> and <c>curl</c> talk to it.</summary>
public sealed class ServiceDefinition
{
    public required int Port { get; set; }

    /// <summary>The service name nmap shows: <c>ssh</c> lets you log in, <c>http</c>/<c>https</c> serve web pages.</summary>
    public required string Name { get; set; }

    /// <summary>The program and version <c>nmap -sV</c> shows, e.g. <c>nginx 1.24.0</c>.</summary>
    public string? Version { get; set; }

    /// <summary>For web servers: the folder the pages come from. Defaults to <c>/var/www/html</c>.</summary>
    public string? Root { get; set; }

    /// <summary>For web servers: a login and pages behind it.</summary>
    public SiteDefinition? Site { get; set; }
}
