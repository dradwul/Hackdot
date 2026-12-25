using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Hackdot.Core.Models;
using Hackdot.Core.Models.Definitions;
using Hackdot.Core.Services.Terminal;
using Hackdot.Core.Services.Web;

namespace Hackdot.Core.Services;

/// <summary>An answer from a pretend web server: the status line, a content type and the page.</summary>
public sealed record WebResponse(int Status, string Reason, string ContentType, string Body, string Server)
{
    /// <summary>A redirect: the address to go to instead.</summary>
    public string? Location { get; init; }

    /// <summary>The account that was just logged in (what a real server would put in a session cookie).</summary>
    public string? LogIn { get; init; }

    public bool LogOut { get; init; }

    /// <summary><c>Set-Cookie</c>: values the browser should keep and send back.</summary>
    public IReadOnlyDictionary<string, string>? SetCookies { get; init; }

    /// <summary>The part of the page other visitors wrote, exactly as it is – the only place scripts are acted out.</summary>
    public string? Written { get; init; }
}

/// <summary>
/// A tiny nginx: pages come from the web server's folder on that machine (<c>/var/www/html</c> by default).
/// Like a real web server it reads files as its own user, so a page must be readable by everyone (the last
/// <c>r</c> in <c>-rw-r--r--</c>) – the owner's permissions don't matter.
/// </summary>
public static partial class WebServer
{
    private const string LogInPath = "/login";
    private const string LogOutPath = "/logout";

    /// <summary>A request without a login or a form – what <c>curl</c> sends.</summary>
    public static WebResponse Get(VirtualFileSystem fileSystem, NetworkService service, string path) =>
        Send(fileSystem, service, path, account: null, form: null);

    /// <param name="account">Who the browser is logged in as on this site, if anyone.</param>
    /// <param name="form">The fields of a form sent with POST.</param>
    /// <param name="cookies">The cookies the browser has for this site.</param>
    public static WebResponse Send(
        VirtualFileSystem fileSystem, NetworkService service, string path, string? account, IReadOnlyDictionary<string, string>? form,
        IReadOnlyDictionary<string, string>? cookies = null)
    {
        cookies ??= new Dictionary<string, string>();
        var response = Answer(fileSystem, service, path, account, form, cookies);
        var missing = (service.Site?.Cookies ?? []).Where(cookie => !cookies.ContainsKey(cookie.Key)).ToDictionary();
        return missing.Count == 0 ? response : response with { SetCookies = missing };
    }

    private static WebResponse Answer(
        VirtualFileSystem fileSystem, NetworkService service, string path, string? account, IReadOnlyDictionary<string, string>? form,
        IReadOnlyDictionary<string, string> cookies)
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

        if (service.Site is { } site && SitePage(fileSystem, site, full[root.Length..], query, account, form, cookies, server) is { } answer)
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
        VirtualFileSystem fileSystem, SiteDefinition site, string path, string query, string? account, IReadOnlyDictionary<string, string>? form,
        IReadOnlyDictionary<string, string> cookies, string server)
    {
        if (path == LogInPath && HasLogin(site))
        {
            if (form is null)
            {
                return Redirect(site.LoginPage, server);
            }

            if (site.LoginQuery is { } loginQuery)
            {
                return DatabaseLogin(site, loginQuery, form, server);
            }

            var name = form.GetValueOrDefault("username", "").Trim();
            var password = form.GetValueOrDefault("password", "");
            var found = site.Accounts.FirstOrDefault(known => known.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && known.Password == password);

            return found is null
                ? WrongLogin(site, server)
                : Redirect(site.HomePage, server) with { LogIn = found.Name };
        }

        if (path == LogOutPath && HasLogin(site))
        {
            return Redirect(site.LoginPage, server) with { LogOut = true };
        }

        if (account is null && IsProtected(site, path))
        {
            return Redirect(site.LoginPage, server);
        }

        if (site.CookiePages.FirstOrDefault(page => IsBelow(path, page.Path) && !Opens(page, cookies.GetValueOrDefault(page.Cookie))) is { } closed)
        {
            return Page(403, "Forbidden", closed.Denied.Length > 0 ? closed.Denied : "<h1>Not for you</h1>", server);
        }

        if (site.Messages is { } messages && messages.Path == path)
        {
            return Messages(fileSystem, site, messages, form, server);
        }

        if (site.Searches.FirstOrDefault(page => page.Path == path) is { } search)
        {
            return Search(fileSystem, site, search, Parameter(query, search.Parameter), server);
        }

        if (site.Records.FirstOrDefault(records => records.Path == path) is not { } match)
        {
            return null;
        }

        var id = Parameter(query, match.Parameter) ?? "";

        // Letters and digits only: no way out of the folder.
        return id.Length > 0 && id.All(char.IsAsciiLetterOrDigit) && fileSystem.GetFile(match.Folder + "/" + id + ".html") is { } record
            ? new WebResponse(200, "OK", "text/html", record.Content, server)
            : Page(404, "Not Found", $"<h1>Nothing here</h1>\n<p>There is no {match.Path.Trim('/')} with that number.</p>", server);
    }

    /// <summary>A value from the query string, decoded: <c>+</c> and <c>%20</c> are spaces.</summary>
    private static string? Parameter(string query, string name)
    {
        var value = query.Split('&').Select(pair => pair.Split('=', 2)).FirstOrDefault(pair => pair[0] == name) is [_, var found] ? found : null;
        return value is null ? null : WebUtility.UrlDecode(value);
    }

    private static WebResponse DatabaseLogin(SiteDefinition site, string query, IReadOnlyDictionary<string, string> form, string server)
    {
        var sql = Paste(query, form);

        try
        {
            return MiniSql.Run(site.Database, sql).Rows is [[{ } account, ..], ..]
                ? Redirect(site.HomePage, server) with { LogIn = account }
                : WrongLogin(site, server);
        }
        catch (SqlException ex)
        {
            return DatabaseError(ex, sql, server);
        }
    }

    private static WebResponse Search(VirtualFileSystem fileSystem, SiteDefinition site, SiteSearchDefinition search, string? text, string server)
    {
        var results = "";

        if (text is not null)
        {
            var sql = Paste(search.Query, new Dictionary<string, string> { [search.Parameter] = text });

            try
            {
                var rows = MiniSql.Run(site.Database, sql).Rows;
                results = rows.Count == 0
                    ? "<p>No matches.</p>"
                    : $"<table>\n<tr>{Cells("th", search.Headings)}</tr>\n{string.Concat(rows.Select(row => $"<tr>{Cells("td", row)}</tr>\n"))}</table>";
            }
            catch (SqlException ex)
            {
                return DatabaseError(ex, sql, server);
            }
        }

        return fileSystem.GetFile(search.Page) is { } page
            ? new WebResponse(200, "OK", "text/html", page.Content.Replace("{results}", results, StringComparison.Ordinal), server)
            : Error(500, "Internal Server Error", server);
    }

    private const int MaxMessages = 40;
    private const int MaxMessageLength = 1000;

    /// <summary>Shows the messages. A new one is saved first, and read at once by the site's own visitor.</summary>
    private static WebResponse Messages(
        VirtualFileSystem fileSystem, SiteDefinition site, SiteMessagesDefinition messages, IReadOnlyDictionary<string, string>? form, string server)
    {
        var store = fileSystem.GetFile(messages.Store);

        if (form is not null && form.GetValueOrDefault("message", "").Trim() is { Length: > 0 } text)
        {
            var name = form.GetValueOrDefault("name", "").Trim();
            var line = $"<p>{(name.Length > 0 ? $"<b>{Clean(name)}:</b> " : "")}{Clean(text)}</p>";
            var lines = (store is null ? [] : TextHelpers.SplitLines(store.Content)).Append(line).TakeLast(MaxMessages);
            fileSystem.WriteFile(messages.Store, string.Join('\n', lines) + "\n");

            if (messages.Visitor is { } visitor)
            {
                var origin = "http://" + fileSystem.Network.HostOf(fileSystem).Address + messages.Path;

                foreach (var request in PageScripts.Run(line, CookieText(visitor.Cookies), origin).Where(happened => happened.Kind == ScriptEventKind.Request))
                {
                    AccessLog.Visit(fileSystem, WebAddress.Parse(origin, out _)?.Follow(request.Text));
                }
            }

            // Back to the page with GET, so reloading it doesn't send the message again.
            return Redirect(site.Messages!.Path, server);
        }

        var written = store?.Content ?? "";

        return fileSystem.GetFile(messages.Page) is { } page
            ? new WebResponse(200, "OK", "text/html", page.Content.Replace("{messages}", written, StringComparison.Ordinal), server) { Written = written }
            : Error(500, "Internal Server Error", server);

        string Clean(string value)
        {
            value = value.Length > MaxMessageLength ? value[..MaxMessageLength] : value;
            return messages.Removes.Aggregate(value.ReplaceLineEndings(" "), (current, remove) => current.Replace(remove, "", StringComparison.Ordinal));
        }
    }

    /// <summary>What <c>document.cookie</c> looks like: <c>role=guest; theme=dark</c>.</summary>
    public static string CookieText(IEnumerable<KeyValuePair<string, string>> cookies) =>
        string.Join("; ", cookies.Select(cookie => $"{cookie.Key}={cookie.Value}"));

    private static bool Opens(SiteCookiePageDefinition page, string? value)
    {
        if (value is null || !page.Base64)
        {
            return value == page.Value;
        }

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value)).Trim() == page.Value;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Cells(string tag, IEnumerable<string?> values) =>
        string.Concat(values.Select(value => $"<{tag}>{Escape(value ?? "")}</{tag}>"));

    /// <summary>Text for a page. Quotes stay as they are: harmless between tags, and what the player needs to see.</summary>
    private static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Puts the visitor's text into the query as it is – the mistake this is all about.</summary>
    private static string Paste(string query, IReadOnlyDictionary<string, string> values) =>
        PlaceholderPattern().Replace(query, match => values.GetValueOrDefault(match.Groups[1].Value, ""));

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PlaceholderPattern();

    /// <summary>A careless site: it shows visitors the database's own error, and the query too.</summary>
    private static WebResponse DatabaseError(SqlException error, string sql, string server) =>
        Page(500, "Internal Server Error", $"<h1>Database error</h1>\n<p>{Escape(error.Message)}</p>\n<pre>{Escape(sql)}</pre>", server);

    private static WebResponse WrongLogin(SiteDefinition site, string server) =>
        Page(401, "Unauthorized", $"<h1>Wrong user name or password</h1>\n<p><a href=\"{site.LoginPage}\">Try again</a></p>", server);

    private static bool HasLogin(SiteDefinition site) => site.LoginQuery is not null || site.Accounts.Count > 0;

    private static bool IsProtected(SiteDefinition site, string path) =>
        site.Protected.Any(page => IsBelow(path, page));

    private static bool IsBelow(string path, string folder) =>
        path == folder || path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal);

    private static WebResponse Page(int status, string reason, string body, string server) => new(
        status, reason, "text/html", $"<html>\n<head><title>{reason}</title></head>\n<body>\n{body}\n</body>\n</html>\n", server);

    private static WebResponse Redirect(string location, string server) =>
        Page(302, "Found", $"<h1>302 Found</h1>\n<p>Moved to <a href=\"{location}\">{location}</a></p>", server) with { Location = location };

    /// <summary>Every page the web server would hand out to anyone who asks.</summary>
    public static IEnumerable<VirtualFile> PublicFiles(VirtualFileSystem fileSystem, NetworkService service) =>
        PagesIn(fileSystem, service).Where(page => service.Site is not { } site || !(IsProtected(site, page.Path) || site.CookiePages.Any(closed => IsBelow(page.Path, closed.Path)))).Select(page => page.File);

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
