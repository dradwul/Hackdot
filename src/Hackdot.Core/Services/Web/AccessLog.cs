using System.Globalization;
using Hackdot.Core.Models;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Services.Web;

/// <summary>
/// A web server's log: one line per visit, as nginx writes it. Only machines where the file already exists keep one, so
/// a mission turns it on by adding the file.
/// </summary>
public static class AccessLog
{
    public const string File = "/var/log/nginx/access.log";

    private const int MaxLines = 200;

    public static void Record(VirtualHost host, string visitor, string path, int status)
    {
        if (host.FileSystem.GetFile(File) is not { } log)
        {
            return;
        }

        var time = host.FileSystem.Now.ToString("dd/MMM/yyyy:HH:mm:ss", CultureInfo.InvariantCulture);
        var line = $"{visitor} - - [{time} +0000] \"GET {path.Split('#')[0].Replace(" ", "%20").Replace("\"", "%22").Replace("\n", "")} HTTP/1.1\" {status}";
        var lines = TextHelpers.SplitLines(log.Content).Append(line).TakeLast(MaxLines);
        log.Content = string.Join('\n', lines) + "\n";
    }

    /// <summary>Asks for an address the way a page does (a picture, a <c>fetch</c>). Returns whether a web server answered.</summary>
    public static bool Visit(VirtualFileSystem from, WebAddress? target)
    {
        if (target is null || from.Network.Resolve(target.Host, from) is not { Host: var host } || host.Service(target.Port) is not { IsWeb: true } service)
        {
            return false;
        }

        Record(host, from.Network.HostOf(from).Address, target.Path, WebServer.Get(host.FileSystem, service, target.Path).Status);
        return true;
    }
}
