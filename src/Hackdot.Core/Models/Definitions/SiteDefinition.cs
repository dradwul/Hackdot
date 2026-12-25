namespace Hackdot.Core.Models.Definitions;

/// <summary>
/// What makes a pretend web site more than a folder of files: a login, pages behind it, and pages picked by a
/// number in the address (<c>/payslip?id=1007</c>). In the mission JSON as a service's <c>"site"</c>.
/// </summary>
public sealed class SiteDefinition
{
    /// <summary>The page with the login form. The form sends <c>username</c> and <c>password</c> to <c>/login</c>.</summary>
    public string LoginPage { get; set; } = "/";

    /// <summary>Where you land after logging in.</summary>
    public string HomePage { get; set; } = "/home/";

    public List<SiteAccountDefinition> Accounts { get; set; } = [];

    /// <summary>Pages and folders that need a login, e.g. <c>/home</c> (with everything under it).</summary>
    public List<string> Protected { get; set; } = [];

    /// <summary>Pages picked by a parameter in the address.</summary>
    public List<SiteRecordsDefinition> Records { get; set; } = [];

    /// <summary>The tables of the site's database, for <see cref="LoginQuery"/> and <see cref="Searches"/>.</summary>
    public List<SqlTableDefinition> Database { get; set; } = [];

    /// <summary>
    /// Instead of <see cref="Accounts"/>: the login asks the database, e.g.
    /// <c>SELECT name FROM users WHERE name = '{username}' AND password = '{password}'</c>. What the visitor typed is
    /// pasted straight in – that is the point (SQL injection). The first row that comes back is who you are.
    /// </summary>
    public string? LoginQuery { get; set; }

    /// <summary>Pages that search the database.</summary>
    public List<SiteSearchDefinition> Searches { get; set; } = [];

    /// <summary>Cookies every new visitor gets, e.g. <c>"role": "guest"</c>. The visitor can change them in the Browser.</summary>
    public Dictionary<string, string> Cookies { get; set; } = [];

    /// <summary>Pages that only look at a cookie to decide who may see them.</summary>
    public List<SiteCookiePageDefinition> CookiePages { get; set; } = [];

    /// <summary>A page where visitors can write (a guest book, a contact form).</summary>
    public SiteMessagesDefinition? Messages { get; set; }
}

/// <summary>A page (and everything below it) that needs a cookie with a certain value.</summary>
public sealed class SiteCookiePageDefinition
{
    public required string Path { get; set; }

    public required string Cookie { get; set; }

    public required string Value { get; set; }

    /// <summary>The cookie is base64 for <see cref="Value"/>. A line break at the end (from <c>echo</c>) is forgiven.</summary>
    public bool Base64 { get; set; }

    /// <summary>What a visitor without the right cookie is told (HTML).</summary>
    public string Denied { get; set; } = "";
}

/// <summary>
/// Shows what visitors write without making it harmless – so HTML and scripts in a message become part of the page
/// (cross-site scripting). Each message is <c>name</c> (optional) and <c>message</c>, sent with POST to <see cref="Path"/>.
/// </summary>
public sealed class SiteMessagesDefinition
{
    public required string Path { get; set; }

    /// <summary>The HTML file around the messages, outside the web folder. <c>{messages}</c> is where they go.</summary>
    public required string Page { get; set; }

    /// <summary>The file on the server the messages are kept in, one per line.</summary>
    public required string Store { get; set; }

    /// <summary>Text a naive filter cuts out, once each and only exactly as written here.</summary>
    public List<string> Removes { get; set; } = [];

    /// <summary>Somebody who reads every new message, in a browser of their own.</summary>
    public SiteVisitorDefinition? Visitor { get; set; }
}

/// <summary>The reader of the messages: their scripts run with these cookies.</summary>
public sealed class SiteVisitorDefinition
{
    public Dictionary<string, string> Cookies { get; set; } = [];
}

/// <summary>A database table. All values are text; numbers in text compare as numbers.</summary>
public sealed class SqlTableDefinition
{
    public required string Name { get; set; }

    public List<string> Columns { get; set; } = [];

    public List<List<string?>> Rows { get; set; } = [];
}

/// <summary><c>/search?q=max</c>: runs <see cref="Query"/> with the text pasted in where it says <c>{q}</c>.</summary>
public sealed class SiteSearchDefinition
{
    public required string Path { get; set; }

    public string Parameter { get; set; } = "q";

    /// <summary>E.g. <c>SELECT name, phone FROM staff WHERE name LIKE '%{q}%'</c>.</summary>
    public required string Query { get; set; }

    /// <summary>The headings of the table with the result.</summary>
    public List<string> Headings { get; set; } = [];

    /// <summary>The HTML file around the result, outside the web folder. <c>{results}</c> is where the table goes.</summary>
    public required string Page { get; set; }
}

public sealed class SiteAccountDefinition
{
    public required string Name { get; set; }

    public required string Password { get; set; }
}

/// <summary>
/// <c>/payslip?id=1007</c> shows <c>1007.html</c> from <see cref="Folder"/>. Nobody checks whose record it is –
/// that is the point (an insecure direct object reference).
/// </summary>
public sealed class SiteRecordsDefinition
{
    /// <summary>The address of the page, e.g. <c>/payslip</c>. Put it in <see cref="SiteDefinition.Protected"/> to require a login.</summary>
    public required string Path { get; set; }

    public string Parameter { get; set; } = "id";

    /// <summary>The folder with one <c>.html</c> file per record – outside the web folder.</summary>
    public required string Folder { get; set; }
}
