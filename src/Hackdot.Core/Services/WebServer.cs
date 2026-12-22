using Hackdot.Core.Models;
using Hackdot.Core.Models.Definitions;

namespace Hackdot.Core.Services;

/// <summary>An answer from a pretend web server: the status line, a content type and the page.</summary>
public sealed record WebResponse(int Status, string Reason, string ContentType, string Body, string Server)
{
    /// <summary>A redirect: the address to go to instead.</summary>
    public string? Location { get; init; }

    /// <summary>The account that was just logged in (what a real server would put in a session cookie).</summary>
    public string? LogIn { get; init; }

    public bool LogOut { get; init; }
}

/// <summary>
/// A tiny nginx: pages come from the web server's folder on that machine (<c>/var/www/html</c> by default).
/// Like a real web server it reads files as its own user, so a page must be readable by everyone (the last
/// <c>r</c> in <c>-rw-r--r--</c>) – the owner's permissions don't matter.
/// </summary>
public static class WebServer
{
    private const string LogInPath = "/login";
    private const string LogOutPath = "/logout";

    /// <summary>A request without a login or a form – what <c>curl</c> sends.</summary>
    public static WebResponse Get(VirtualFileSystem fileSystem, NetworkService service, string path) =>
        Send(fileSystem, service, path, account: null, form: null);

    /// <param name="account">Who the browser is logged in as on this site, if anyone.</param>
    /// <param name="form">The fields of a form sent with POST.</param>
    public static WebResponse Send(VirtualFileSystem fileSystem, NetworkService service, string path, string? account, IReadOnlyDictionary<string, string>? form)
    {
        var server = ServerName(service);
        var root = VirtualPath.Normalize(service.WebRoot);

        // The query string and #fragment are for the page, not part of the file name.
        path = path.Split('#')[0];
        var query = "";

        if (path.IndexOf('?') is var cut and >= 0)
        {
            query = path[(cut + 1)..];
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

        if (service.Site is { } site && SitePage(fileSystem, site, full[root.Length..], query, account, form, server) is { } answer)
        {
            return answer;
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

    /// <summary>The parts of a site that aren't just files: logging in and out, protected pages and records.</summary>
    private static WebResponse? SitePage(
        VirtualFileSystem fileSystem, SiteDefinition site, string path, string query, string? account, IReadOnlyDictionary<string, string>? form, string server)
    {
        if (path == LogInPath)
        {
            if (form is null)
            {
                return Redirect(site.LoginPage, server);
            }

            var name = form.GetValueOrDefault("username", "").Trim();
            var password = form.GetValueOrDefault("password", "");
            var found = site.Accounts.FirstOrDefault(known => known.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && known.Password == password);

            return found is null
                ? Page(401, "Unauthorized", $"<h1>Wrong user name or password</h1>\n<p><a href=\"{site.LoginPage}\">Try again</a></p>", server)
                : Redirect(site.HomePage, server) with { LogIn = found.Name };
        }

        if (path == LogOutPath)
        {
            return Redirect(site.LoginPage, server) with { LogOut = true };
        }

        if (account is null && IsProtected(site, path))
        {
            return Redirect(site.LoginPage, server);
        }

        if (site.Records.FirstOrDefault(records => records.Path == path) is not { } match)
        {
            return null;
        }

        var id = query.Split('&').Select(pair => pair.Split('=', 2)).FirstOrDefault(pair => pair[0] == match.Parameter) is [_, var value] ? value : "";

        // Letters and digits only: no way out of the folder.
        return id.Length > 0 && id.All(char.IsAsciiLetterOrDigit) && fileSystem.GetFile(match.Folder + "/" + id + ".html") is { } record
            ? new WebResponse(200, "OK", "text/html", record.Content, server)
            : Page(404, "Not Found", $"<h1>Nothing here</h1>\n<p>There is no {match.Path.Trim('/')} with that number.</p>", server);
    }

    private static bool IsProtected(SiteDefinition site, string path) =>
        site.Protected.Any(page => path == page || path.StartsWith(page.TrimEnd('/') + "/", StringComparison.Ordinal));

    private static WebResponse Page(int status, string reason, string body, string server) => new(
        status, reason, "text/html", $"<html>\n<head><title>{reason}</title></head>\n<body>\n{body}\n</body>\n</html>\n", server);

    private static WebResponse Redirect(string location, string server) =>
        Page(302, "Found", $"<h1>302 Found</h1>\n<p>Moved to <a href=\"{location}\">{location}</a></p>", server) with { Location = location };

    /// <summary>Every page the web server would hand out to anyone who asks.</summary>
    public static IEnumerable<VirtualFile> PublicFiles(VirtualFileSystem fileSystem, NetworkService service) =>
        PagesIn(fileSystem, service).Where(page => service.Site is not { } site || !IsProtected(site, page.Path)).Select(page => page.File);

    /// <summary>Every page a logged-in visitor can open, one way or another: protected pages, and records with any number.</summary>
    public static IEnumerable<VirtualFile> MemberFiles(VirtualFileSystem fileSystem, NetworkService service) =>
    [
        .. PagesIn(fileSystem, service).Select(page => page.File),
        .. (service.Site?.Records ?? [])
            .SelectMany(records => fileSystem.GetDirectory(records.Folder) is { } folder ? VirtualFileSystem.Descendants(folder).OfType<VirtualFile>() : []),
    ];

    private static IEnumerable<(string Path, VirtualFile File)> PagesIn(VirtualFileSystem fileSystem, NetworkService service)
    {
        var root = VirtualPath.Normalize(service.WebRoot);

        return fileSystem.GetDirectory(root) is { } folder
            ? VirtualFileSystem.Descendants(folder).OfType<VirtualFile>().Where(IsPublic).Select(file => (file.Path[root.Length..], file))
            : [];
    }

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
