using Hackdot.Core.Models;

namespace Hackdot.Core.Services;

/// <summary>An answer from a pretend web server: the status line, a content type and the page.</summary>
public sealed record WebResponse(int Status, string Reason, string ContentType, string Body, string Server);

/// <summary>
/// A tiny nginx: pages come from the web server's folder on that machine (<c>/var/www/html</c> by default).
/// Like a real web server it reads files as its own user, so a page must be readable by everyone (the last
/// <c>r</c> in <c>-rw-r--r--</c>) – the owner's permissions don't matter.
/// </summary>
public static class WebServer
{
    public static WebResponse Get(VirtualFileSystem fileSystem, NetworkService service, string path)
    {
        var server = ServerName(service);
        var root = VirtualPath.Normalize(service.WebRoot);

        // The query string and #fragment are for the page, not part of the file name.
        var cut = path.IndexOfAny(['?', '#']);
        if (cut >= 0)
        {
            path = path[..cut];
        }

        try
        {
            path = Uri.UnescapeDataString(path);
        }
        catch (UriFormatException)
        {
            return Error(400, "Bad Request", server);
        }

        var full = VirtualPath.Normalize(root + "/" + path);

        // Nothing above the web folder is served, however many '../' you add.
        if (full != root && !full.StartsWith(root + VirtualPath.Separator, StringComparison.Ordinal))
        {
            return Error(400, "Bad Request", server);
        }

        var node = fileSystem.GetNode(full);

        if (node is VirtualDirectory directory)
        {
            // A folder shows its index.html – and nothing at all without one (no directory listings here).
            node = directory.GetChild("index.html");

            if (node is null)
            {
                return Error(403, "Forbidden", server);
            }
        }

        return node switch
        {
            null => Error(404, "Not Found", server),
            VirtualFile file when !IsPublic(file) => Error(403, "Forbidden", server),
            VirtualFile file => new WebResponse(200, "OK", ContentType(file.Name), file.Content, server),
            _ => Error(404, "Not Found", server),
        };
    }

    /// <summary>Every page the web server would hand out to anyone who asks.</summary>
    public static IEnumerable<VirtualFile> PublicFiles(VirtualFileSystem fileSystem, NetworkService service) =>
        fileSystem.GetDirectory(service.WebRoot) is { } root
            ? VirtualFileSystem.Descendants(root).OfType<VirtualFile>().Where(IsPublic)
            : [];

    /// <summary>The <c>Server:</c> header, e.g. <c>nginx/1.24.0 (Ubuntu)</c>.</summary>
    public static string ServerName(NetworkService service) =>
        service.Version is { Length: > 0 } version
            ? (version.IndexOf(' ') is var space and > 0 ? version[..space] + "/" + version[(space + 1)..] : version)
            : service.Name;

    private static bool IsPublic(VirtualFile file) => (file.Mode & FilePermissions.Read) != 0;

    private static WebResponse Error(int status, string reason, string server) => new(
        status,
        reason,
        "text/html",
        $"<html>\n<head><title>{status} {reason}</title></head>\n<body>\n<center><h1>{status} {reason}</h1></center>\n<hr><center>{server}</center>\n</body>\n</html>\n",
        server);

    private static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".html" or ".htm" or ".php" => "text/html",
        ".css" => "text/css",
        ".js" => "application/javascript",
        ".json" => "application/json",
        ".xml" => "application/xml",
        ".txt" or ".md" or ".log" or ".bak" or ".old" or "" => "text/plain",
        _ => "application/octet-stream",
    };
}
