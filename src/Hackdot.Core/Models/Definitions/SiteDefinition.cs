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
