using System.Text.RegularExpressions;
using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Web;

public enum BrowserProblem
{
    None,
    BadAddress,
    UnknownHost,

    /// <summary>The machine is there, but nothing answers on the port.</summary>
    Refused,

    /// <summary>Something answers, but it isn't a web server.</summary>
    NotWeb,
}

/// <summary>What the browser shows. <see cref="Html"/> is <c>null</c> for plain text, scripts and problems.</summary>
public sealed record BrowserPage(string Address, BrowserProblem Problem, WebResponse? Response, HtmlPage? Html)
{
    /// <summary>The page as the server sent it (View source).</summary>
    public string Source => Response?.Body ?? "";
}

/// <summary>A piece of page source: plain text, a comment, or an address that can be opened.</summary>
public sealed record SourcePart(string Text, bool IsComment = false, bool IsLink = false);

/// <summary>
/// The pretend web browser: fetches pages from the mission's machines (never the real internet), follows links and
/// redirects, sends login forms, and remembers where it is logged in – like cookies do.
/// </summary>
public sealed partial class WebBrowser(VirtualFileSystem fileSystem)
{
    private const int MaxRedirects = 5;

    private readonly Dictionary<string, string> _logins = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SortedDictionary<string, string>> _cookies = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _history = [];
    private int _position = -1;

    /// <summary>The cookie of a login. The player can throw it away, but not guess somebody else's.</summary>
    private const string LoginCookie = "session";

    /// <summary>The page showing, or <c>null</c> on the start page.</summary>
    public BrowserPage? Page { get; private set; }

    public bool CanGoBack => _position >= 0;

    public bool CanGoForward => _position < _history.Count - 1;

    /// <summary>Opens an address from the address bar or a bookmark.</summary>
    public void Open(string address) => Show(WebAddress.Parse(address, out _), address.Trim(), remember: true);

    /// <summary>Follows a link on the page showing.</summary>
    public void Follow(string link)
    {
        if (Current is { } current && current.Follow(link) is { } target)
        {
            Show(target, link, remember: true);
        }
    }

    /// <summary>Sends a form. Forms with <c>method="post"</c> can log in; others put the fields in the address.</summary>
    public void Submit(string? action, string? method, IReadOnlyDictionary<string, string> fields)
    {
        if (Current is not { } current || current.Follow(action ?? "") is not { } target)
        {
            return;
        }

        fields = fields.ToDictionary(field => field.Key, field => PlainQuotes(field.Value));

        if (string.Equals(method, "post", StringComparison.OrdinalIgnoreCase))
        {
            Show(target, target.ToString(), remember: true, form: fields);
            return;
        }

        var query = string.Join('&', fields.Select(field => $"{Uri.EscapeDataString(field.Key)}={Uri.EscapeDataString(field.Value)}"));
        Show(target with { Path = target.Path.Split('?', '#')[0] + "?" + query }, target.ToString(), remember: true);
    }

    /// <summary>What the scripts on the page did when it was opened (only what other visitors wrote is acted out).</summary>
    public IReadOnlyList<ScriptEvent> Events { get; private set; } = [];

    /// <summary>The cookies of the site showing, in name order.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Cookies => Site is { } site ? [.. CookiesOf(site)] : [];

    /// <summary>Changes or adds a cookie for the site showing. Returns <c>false</c> for a name or value a cookie can't have.</summary>
    public bool SetCookie(string name, string value)
    {
        (name, value) = (name.Trim(), value.Trim());

        if (Site is not { } site || name.Length == 0 || name.Any(c => char.IsWhiteSpace(c) || c is '=' or ';') || value.Any(c => c == ';' || char.IsControl(c)))
        {
            return false;
        }

        if (name == LoginCookie && _logins.TryGetValue(site, out var account))
        {
            if (value == LoginToken(site, account))
            {
                return true;
            }

            _logins.Remove(site);
        }

        Jar(site)[name] = value;
        return true;
    }

    public void RemoveCookie(string name)
    {
        if (Site is { } site)
        {
            Jar(site).Remove(name);

            if (name == LoginCookie)
            {
                _logins.Remove(site);
            }
        }
    }

    /// <summary>Phones like to turn ' into ’ and -- into –, which would spoil what the player typed.</summary>
    private static string PlainQuotes(string text) =>
        text.Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"').Replace("—", "--").Replace("–", "--");

    public void Reload()
    {
        if (_position >= 0)
        {
            Show(WebAddress.Parse(_history[_position], out _), _history[_position], remember: false);
        }
    }

    /// <summary>One page back; from the first page, to the start page.</summary>
    public void Back()
    {
        if (CanGoBack)
        {
            _position--;
            Page = null;
            Reload();
        }
    }

    public void Forward()
    {
        if (CanGoForward)
        {
            _position++;
            Reload();
        }
    }

    /// <summary>Splits page source so comments stand out and <c>href</c>/<c>src</c> addresses can be opened.</summary>
    public static IEnumerable<SourcePart> SourceParts(string source)
    {
        var position = 0;

        foreach (Match match in SourcePattern().Matches(source))
        {
            var part = match.Groups["link"].Success ? match.Groups["link"] : match.Groups["comment"];

            if (part.Index > position)
            {
                yield return new SourcePart(source[position..part.Index]);
            }

            yield return new SourcePart(part.Value, IsComment: match.Groups["comment"].Success, IsLink: match.Groups["link"].Success);
            position = part.Index + part.Length;
        }

        if (position < source.Length)
        {
            yield return new SourcePart(source[position..]);
        }
    }

    /// <summary>The site showing. A login or a cookie belongs to the machine, whether it was reached by name or by address.</summary>
    private string? Site =>
        Current is { } current && fileSystem.Network.Resolve(current.Host, fileSystem) is { } lookup ? $"{lookup.Host.Address}:{current.Port}" : null;

    private SortedDictionary<string, string> Jar(string site) =>
        _cookies.TryGetValue(site, out var jar) ? jar : _cookies[site] = new SortedDictionary<string, string>(StringComparer.Ordinal);

    private SortedDictionary<string, string> CookiesOf(string site)
    {
        var cookies = new SortedDictionary<string, string>(Jar(site), StringComparer.Ordinal);

        if (_logins.TryGetValue(site, out var account))
        {
            cookies[LoginCookie] = LoginToken(site, account);
        }

        return cookies;
    }

    private static string LoginToken(string site, string account) => PasswordHash.Sha256($"{site}/{account}")[..16];

    private WebAddress? Current => Page is { } page ? WebAddress.Parse(page.Address, out _) : null;

    private void Show(WebAddress? target, string typed, bool remember, IReadOnlyDictionary<string, string>? form = null)
    {
        Events = [];
        Page = target is null ? new BrowserPage(typed, BrowserProblem.BadAddress, null, null) : Fetch(target, form);

        if (!remember)
        {
            return;
        }

        // The same address again (a wrong password, say) isn't a new step to go back over.
        if (_position < 0 || _history[_position] != Page.Address)
        {
            _history.RemoveRange(_position + 1, _history.Count - _position - 1);
            _history.Add(Page.Address);
            _position++;
        }
    }

    private BrowserPage Fetch(WebAddress target, IReadOnlyDictionary<string, string>? form)
    {
        for (var redirects = 0; ; redirects++)
        {
            var address = target.ToString();

            if (fileSystem.Network.Resolve(target.Host, fileSystem) is not { } lookup)
            {
                return new BrowserPage(address, BrowserProblem.UnknownHost, null, null);
            }

            if (lookup.Host.Service(target.Port) is not { } service)
            {
                return new BrowserPage(address, BrowserProblem.Refused, null, null);
            }

            if (!service.IsWeb)
            {
                return new BrowserPage(address, BrowserProblem.NotWeb, null, null);
            }

            var site = $"{lookup.Host.Address}:{target.Port}";
            var response = WebServer.Send(lookup.Host.FileSystem, service, target.Path, _logins.GetValueOrDefault(site), form, CookiesOf(site));
            AccessLog.Record(lookup.Host, fileSystem.Network.HostOf(fileSystem).Address, target.Path, response.Status);
            form = null;

            foreach (var (name, value) in response.SetCookies ?? new Dictionary<string, string>())
            {
                Jar(site)[name] = value;
            }

            if (response.LogIn is { } account)
            {
                _logins[site] = account;
            }

            if (response.LogOut)
            {
                _logins.Remove(site);
            }

            if (response.Location is { } location && redirects < MaxRedirects && target.Follow(location) is { } next)
            {
                target = next;
                continue;
            }

            Events = response.Written is { } written ? Act(written, target, site) : [];
            return new BrowserPage(address, BrowserProblem.None, response, response.ContentType == "text/html" ? HtmlPage.Parse(response.Body) : null);
        }
    }

    /// <summary>Acts out the scripts on the page as the player's own browser: requests are made, the rest is told.</summary>
    private List<ScriptEvent> Act(string written, WebAddress page, string site)
    {
        var events = new List<ScriptEvent>();

        foreach (var happened in PageScripts.Run(written, WebServer.CookieText(CookiesOf(site)), page.ToString()))
        {
            var failed = happened.Kind == ScriptEventKind.Request && !AccessLog.Visit(fileSystem, page.Follow(happened.Text));
            events.Add(failed ? new ScriptEvent(ScriptEventKind.Error, $"net::ERR_CONNECTION_FAILED {happened.Text}") : happened);
        }

        return events;
    }

    [GeneratedRegex("""(?<comment><!--.*?-->)|\b(?:href|src)\s*=\s*["'](?<link>[^"'#][^"']*)["']""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex SourcePattern();
}
