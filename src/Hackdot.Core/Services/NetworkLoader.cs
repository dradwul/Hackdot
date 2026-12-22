using Hackdot.Core.Models;
using Hackdot.Core.Models.Definitions;

namespace Hackdot.Core.Services;

/// <summary>Builds the machines of a mission's <c>"network"</c> and connects them to the player's computer.</summary>
public static class NetworkLoader
{
    /// <summary>The shared base for every other machine: a plain Linux server.</summary>
    public const string ServerFileSystem = "FileSystems/server.json";

    /// <summary>
    /// Creates the other machines (each from <paramref name="serverBase"/> plus its own files) and sets
    /// <see cref="VirtualFileSystem.Network"/> on every machine, the player's own included.
    /// </summary>
    public static VirtualNetwork Connect(VirtualFileSystem local, NetworkDefinition definition, FileSystemDefinition serverBase)
    {
        var address = definition.Address ?? VirtualNetwork.DefaultAddress;
        var localHost = new VirtualHost(
            local,
            RequireAddress(address, "network.address"),
            definition.Services is { } services ? Services(services, local.Hostname) : VirtualNetwork.DefaultServices);

        var hosts = new List<VirtualHost>();

        foreach (var host in definition.Hosts)
        {
            if (string.IsNullOrWhiteSpace(host.Hostname) || host.Hostname.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '.')))
            {
                throw new InvalidDataException($"Host name '{host.Hostname}' must be letters, digits, dots and dashes.");
            }

            var fileSystem = FileSystemLoader.Build(serverBase, new FileSystemDefinition { Hostname = host.Hostname }, host.FileSystem);
            fileSystem.WriteFile("/etc/hostname", host.Hostname + "\n");
            hosts.Add(new VirtualHost(fileSystem, RequireAddress(host.Address, host.Hostname), Services(host.Services, host.Hostname)));
        }

        var all = hosts.Prepend(localHost).ToList();

        if (all.GroupBy(host => host.Hostname, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1) is { } sameName)
        {
            throw new InvalidDataException($"Two machines are called '{sameName.Key}'.");
        }

        if (all.GroupBy(host => host.Address).FirstOrDefault(group => group.Count() > 1) is { } sameAddress)
        {
            throw new InvalidDataException($"Two machines have the address {sameAddress.Key}.");
        }

        var network = new VirtualNetwork(localHost, hosts);

        foreach (var host in network.Hosts)
        {
            host.FileSystem.Network = network;
        }

        return network;
    }

    private static List<NetworkService> Services(IEnumerable<ServiceDefinition> definitions, string hostname)
    {
        var services = new List<NetworkService>();

        foreach (var service in definitions)
        {
            if (service.Port is < 1 or > 65535)
            {
                throw new InvalidDataException($"{hostname}: port {service.Port} must be between 1 and 65535.");
            }

            if (services.Any(existing => existing.Port == service.Port))
            {
                throw new InvalidDataException($"{hostname}: port {service.Port} is listed twice.");
            }

            if (string.IsNullOrWhiteSpace(service.Name) || service.Name.Any(char.IsWhiteSpace))
            {
                throw new InvalidDataException($"{hostname}: the service on port {service.Port} needs a name without spaces, e.g. 'http'.");
            }

            services.Add(new NetworkService(service.Port, service.Name, service.Version, service.Root is null ? null : VirtualPath.Normalize(service.Root), service.Site));
        }

        return services;
    }

    private static string RequireAddress(string address, string context) =>
        VirtualNetwork.IsAddress(address) && address != VirtualNetwork.Loopback
            ? address
            : throw new InvalidDataException($"{context}: '{address}' is not an IPv4 address like 192.0.2.10.");
}
