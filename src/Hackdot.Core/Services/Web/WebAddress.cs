using System.Globalization;

namespace Hackdot.Core.Services.Web;

public enum WebAddressError
{
    None,

    /// <summary>Not http or https.</summary>
    Protocol,
    BadPort,

    /// <summary>No machine in the address.</summary>
    BadUrl,
}

/// <summary>A web address taken apart. <paramref name="Path"/> starts with <c>/</c> and includes the query string.</summary>
public sealed record WebAddress(string Scheme, string Host, int Port, string Path)
{
    private int DefaultPort => Scheme == "https" ? 443 : 80;

    /// <summary>The site: scheme, machine and port – what a login (a cookie) belongs to.</summary>
    public string Origin => Port == DefaultPort ? $"{Scheme}://{Host}" : $"{Scheme}://{Host}:{Port}";

    public override string ToString() => Origin + Path;

    /// <summary>Reads what was typed after <c>curl</c> or in the address bar; <c>http://</c> may be left out.</summary>
    public static WebAddress? Parse(string url, out WebAddressError error)
    {
        var rest = url.Trim();
        var scheme = "http";

        if (rest.IndexOf("://", StringComparison.Ordinal) is var schemeEnd and >= 0)
        {
            scheme = rest[..schemeEnd].ToLowerInvariant();
            rest = rest[(schemeEnd + 3)..];
        }

        if (scheme is not ("http" or "https"))
        {
            error = WebAddressError.Protocol;
            return null;
        }

        var pathStart = rest.IndexOfAny(['/', '?', '#']);
        var authority = pathStart < 0 ? rest : rest[..pathStart];
        var path = pathStart < 0 ? "/" : rest[pathStart..];
        authority = authority[(authority.LastIndexOf('@') + 1)..];

        if (path[0] != '/')
        {
            path = "/" + path;
        }

        var port = scheme == "https" ? 443 : 80;

        if (authority.IndexOf(':') is var colon and >= 0)
        {
            if (!int.TryParse(authority[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
            {
                error = WebAddressError.BadPort;
                return null;
            }

            authority = authority[..colon];
        }

        error = authority.Length == 0 ? WebAddressError.BadUrl : WebAddressError.None;
        return authority.Length == 0 ? null : new WebAddress(scheme, authority, port, path);
    }

    /// <summary>Follows a link on this page: <c>/team.html</c>, <c>team.html</c>, <c>?id=8</c> or a whole address.</summary>
    public WebAddress? Follow(string link)
    {
        link = link.Trim();

        if (link.Contains("://", StringComparison.Ordinal))
        {
            return Parse(link, out _);
        }

        var file = Path.Split('?', '#')[0];

        return link switch
        {
            "" => this,
            ['#', ..] => this with { Path = Path.Split('#')[0] + link },
            ['?', ..] => this with { Path = file + link },
            ['/', '/', ..] => Parse(Scheme + ":" + link, out _),
            ['/', ..] => this with { Path = link },
            _ when link.IndexOf(':') is var colon and > 0 && link[..colon].All(char.IsAsciiLetter) => null,   // mailto:, javascript:
            _ => this with { Path = file[..(file.LastIndexOf('/') + 1)] + link },
        };
    }
}
