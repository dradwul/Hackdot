using System.Text.Json;
using System.Text.RegularExpressions;
using Hackdot.Core.Models;
using Hackdot.Core.Models.Definitions;
using Hackdot.Core.Models.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Services.Missions;

/// <summary>All available missions, in play order, plus the shared base file system.</summary>
public sealed partial class MissionCatalog
{
    public const string MissionFolder = "Missions";

    private readonly FileSystemDefinition _baseFileSystem;

    public const string PhishingFile = "Mail/phishing.json";

    public const string PromotionsFile = "Mail/promotions.json";

    private readonly FileSystemDefinition _serverFileSystem;

    public MissionCatalog(
        IEnumerable<MissionDefinition> missions,
        FileSystemDefinition baseFileSystem,
        IEnumerable<PhishingMail>? phishing = null,
        FileSystemDefinition? serverFileSystem = null,
        IEnumerable<PromotionMail>? promotions = null)
    {
        Promotions = [.. promotions ?? []];
        Missions = [.. missions.OrderBy(mission => mission.Order).ThenBy(mission => mission.Id, StringComparer.Ordinal)];
        Phishing = [.. phishing ?? []];
        _baseFileSystem = baseFileSystem;
        _serverFileSystem = serverFileSystem ?? new FileSystemDefinition();
    }

    public IReadOnlyList<MissionDefinition> Missions { get; }

    /// <summary>The simulated phishing mails that arrive between missions.</summary>
    public IReadOnlyList<PhishingMail> Phishing { get; }

    /// <summary>The mails that congratulate on a new rank.</summary>
    public IReadOnlyList<PromotionMail> Promotions { get; }

    /// <summary>Loads the missions embedded in <c>Data/Missions/</c>.</summary>
    public static MissionCatalog LoadEmbedded() => new(
        EmbeddedContent.ReadAll(MissionFolder).Select(file => Parse(file.Content, file.Name)),
        FileSystemLoader.LoadEmbedded(FileSystemLoader.BaseFileSystem),
        ParsePhishing(EmbeddedContent.Read(PhishingFile)),
        FileSystemLoader.LoadEmbedded(NetworkLoader.ServerFileSystem),
        ParsePromotions(EmbeddedContent.Read(PromotionsFile)));

    public static IReadOnlyList<PromotionMail> ParsePromotions(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.PromotionDefinition)?.Mails ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid promotion mails: {ex.Message}", ex);
        }
    }

    public static IReadOnlyList<PhishingMail> ParsePhishing(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.PhishingDefinition)?.Mails ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid phishing mails: {ex.Message}", ex);
        }
    }

    public static MissionDefinition Parse(string json, string source = "mission")
    {
        try
        {
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.MissionDefinition)
                ?? throw new InvalidDataException($"{source}: the mission is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{source}: invalid mission definition: {ex.Message}", ex);
        }
    }

    public MissionDefinition? Find(string id) => Missions.FirstOrDefault(mission => mission.Id == id);

    public int IndexOf(MissionDefinition mission) => Missions.ToList().IndexOf(mission);

    /// <summary>
    /// A fresh file system for the mission: the base system with the mission's files on top, connected to the
    /// mission's other machines (if it has any).
    /// </summary>
    public VirtualFileSystem CreateFileSystem(MissionDefinition mission)
    {
        var fileSystem = FileSystemLoader.Build(_baseFileSystem, mission.FileSystem);

        if (mission.Network is { } network)
        {
            NetworkLoader.Connect(fileSystem, network, _serverFileSystem);
        }

        return fileSystem;
    }

    /// <summary>
    /// Checks that a mission can actually be played: required texts, three hints and – most importantly –
    /// that the flag exists in a file the player is allowed to read.
    /// </summary>
    public IReadOnlyList<string> Validate(MissionDefinition mission)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(mission.Id) || !IdPattern().IsMatch(mission.Id))
        {
            errors.Add($"Id '{mission.Id}' must be lowercase letters, digits and dashes.");
        }

        if (!FlagPattern().IsMatch(mission.Flag))
        {
            errors.Add($"Flag '{mission.Flag}' must look like FLAG{{...}}.");
        }

        if (mission.Hints.Count != MissionDefinition.HintCount)
        {
            errors.Add($"Expected exactly {MissionDefinition.HintCount} hints, found {mission.Hints.Count}.");
        }

        if (mission.Points <= 0)
        {
            errors.Add("Points must be greater than zero.");
        }

        if (mission.CommandLimit is null && mission.Bookmarks.Count == 0)
        {
            errors.Add("A mission without bookmarks needs a commandLimit for its third star.");
        }
        else if (mission.CommandLimit is <= 0)
        {
            errors.Add("commandLimit must be greater than zero.");
        }

        foreach (var mails in mission.Mails.GroupBy(mail => mail.Trigger))
        {
            if (mails.Key is not (MissionMail.Assigned or MissionMail.Solved))
            {
                errors.Add($"Mail trigger '{mails.Key}' must be '{MissionMail.Assigned}' or '{MissionMail.Solved}'.");
            }
            else if (mails.Count() > 1)
            {
                errors.Add($"Only one '{mails.Key}' mail per mission.");
            }
        }

        VirtualFileSystem fileSystem;

        try
        {
            fileSystem = CreateFileSystem(mission);
        }
        catch (InvalidDataException ex)
        {
            errors.Add(ex.Message);
            return errors;
        }

        var network = fileSystem.Network;
        var allFiles = network.Hosts
            .SelectMany(host => VirtualFileSystem.Descendants(host.FileSystem.Root).OfType<VirtualFile>().Select(file => new HostFile(host.FileSystem, file)))
            .ToList();
        var flagFiles = allFiles.Where(file => ContainsSecret(file.File.Content, mission.Flag)).ToList();
        var publicText = PublicText(network);
        var flagIsPublic = publicText.Any(text => ContainsSecret(text, mission.Flag));

        if (flagFiles.Count == 0 && !flagIsPublic)
        {
            errors.Add($"The flag {mission.Flag} does not appear in any file.");
        }
        else if (!flagIsPublic && !ReachableUsers(network, allFiles, publicText).Any(session => flagFiles.Any(file => CanReadFile(session, file))))
        {
            errors.Add($"The flag {mission.Flag} is only in files the player cannot read – not even as another user whose password can be found.");
        }

        return errors;
    }

    /// <summary>A file and the machine it is on.</summary>
    private sealed record HostFile(VirtualFileSystem FileSystem, VirtualFile File);

    /// <summary>
    /// What the player can read over the network: web pages, the versions services announce, and – when a site's password
    /// is on one of those pages or in a file the player starts with – the pages behind that site's login.
    /// </summary>
    private static List<string> PublicText(VirtualNetwork network)
    {
        var text = OpenText(network);
        var player = new ShellSession(network.Local.FileSystem);
        var clues = VirtualFileSystem.Descendants(network.Local.FileSystem.Root).OfType<VirtualFile>()
            .Where(file => CanReadFile(player, file))
            .Select(file => file.Content)
            .Concat(text)
            .ToList();

        // A search that pastes what you type into its query can be made to show every table (the solution test proves it).
        text.AddRange(network.Hosts.SelectMany(host => host.Services)
            .Where(service => service.Site is { Searches.Count: > 0 })
            .SelectMany(service => service.Site!.Database)
            .SelectMany(table => table.Rows)
            .SelectMany(row => row)
            .OfType<string>());

        foreach (var host in network.Hosts)
        {
            foreach (var service in host.Services.Where(service => service.Site is { } site
                && (site.LoginQuery is not null || site.Records.Count > 0 && site.Accounts.Count == 0 || site.Accounts.Any(account => clues.Any(clue => ContainsSecret(clue, account.Password))))))
            {
                text.AddRange(WebServer.MemberFiles(host.FileSystem, service).Select(file => file.Content));
            }
        }

        // A cookie can be changed, and a page that shows what visitors write can be made to send other visitors' cookies
        // to the player (the solution test proves it).
        foreach (var host in network.Hosts)
        {
            foreach (var service in host.Services.Where(service => service.Site is not null))
            {
                text.AddRange(service.Site!.Messages?.Visitor?.Cookies.Values.AsEnumerable() ?? []);

                if (service.Site.CookiePages.Count > 0 && service.Site.CookiePages.All(page => page.Base64 || text.Concat(clues).Any(clue => ContainsSecret(clue, page.Value))))
                {
                    text.AddRange(WebServer.MemberFiles(host.FileSystem, service).Select(file => file.Content));
                }
            }
        }

        return text;
    }

    private static List<string> OpenText(VirtualNetwork network) =>
    [
        .. network.Hosts.SelectMany(host => host.Services
            .Where(service => service.IsWeb)
            .SelectMany(service => WebServer.PublicFiles(host.FileSystem, service))
            .Select(file => file.Content)),
        .. network.Hosts.SelectMany(host => host.Services).Select(service => service.Version).OfType<string>(),
    ];

    /// <summary>
    /// The users a player can become, step by step like a real attack: the starting user, accounts without a
    /// password, accounts whose password appears in a file a reachable user can read, the users a reachable user
    /// may run commands as with sudo (root, or e.g. <c>(kim)</c>), the owner of a set-user-ID program a reachable
    /// user may run (or one that calls other commands by their short name), and the user of a cron job whose script a reachable user
    /// can change – or that packs a folder they may write in with <c>tar … *</c>. Those are assumed to be exploitable – the mission's solution test proves it.
    /// On another machine of the network, any account with ssh and a password that can be found (in a file or on a
    /// web page) – and from there the same steps as above.
    /// </summary>
    private static List<ShellSession> ReachableUsers(VirtualNetwork network, List<HostFile> allFiles, List<string> publicText)
    {
        var reachable = new List<ShellSession> { new(network.Local.FileSystem) };
        bool foundMore;

        do
        {
            foundMore = false;
            var readableText = allFiles
                .Where(file => reachable.Any(session => CanReadFile(session, file)))
                .Select(file => file.File.Content)
                .Concat(publicText)
                .ToList();

            foreach (var host in network.Hosts)
            {
                var fileSystem = host.FileSystem;
                var here = reachable.Where(session => session.FileSystem == fileSystem).ToList();

                // To get onto another machine you need ssh – after that, it is like any other computer.
                if (here.Count == 0 && !host.Services.Any(service => service.IsSsh))
                {
                    continue;
                }

                var sudoRules = here.SelectMany(session => Sudoers.RulesFor(fileSystem, session.User.Name)).ToList();
                var setUidOwners = SetUidPrograms.All(fileSystem, CommandInterpreter.DefaultCommands().Select(command => command.Name))
                    .Where(program => here.Any(session => session.CanExecute(program)))
                    .Select(program => program.Owner)
                    .ToHashSet(StringComparer.Ordinal);
                setUidOwners.UnionWith(VirtualFileSystem.Descendants(fileSystem.Root).OfType<VirtualFile>()
                    .Where(program => CallsByShortName(program) && FilePermissions.HasSetUid(program.Mode) && here.Any(session => session.CanExecute(program)))
                    .Select(program => program.Owner));
                var cronUsers = Cron.Jobs(fileSystem)
                    .Where(job => job.ScriptPath is { } path && fileSystem.GetFile(path) is { } script
                        && here.Any(session => session.CanWrite(script) || PacksWildcardIn(session, script)))
                    .Select(job => job.User)
                    .ToHashSet(StringComparer.Ordinal);

                foreach (var user in fileSystem.Users.Where(user => here.All(session => session.User != user)))
                {
                    // su works without a password for accounts that have none; ssh never logs in without one.
                    var passwordKnown = user.CanLogIn && (user.RequiresPassword
                        ? readableText.Any(text => ContainsSecret(text, user.Password ?? "")) || CanCrack(readableText, user.Password)
                        : here.Count > 0);

                    if (passwordKnown || sudoRules.Any(rule => rule.CanRunAs(user.Name)) || setUidOwners.Contains(user.Name) || cronUsers.Contains(user.Name))
                    {
                        reachable.Add(new ShellSession(fileSystem, user.Name));
                        foundMore = true;
                    }
                }
            }
        }
        while (foundMore);

        return reachable;
    }

    /// <summary>A compiled program that starts another one without its full path: whoever sets <c>PATH</c> decides which one it is.</summary>
    private static bool CallsByShortName(VirtualFile program) =>
        program.Runs?.Any(line => line.Split(' ')[0] is var name && name != "echo" && !name.Contains('/')) == true;

    /// <summary>The script goes to a folder the user may write in and runs <c>tar</c> on a bare <c>*</c>, so a file name can be an option.</summary>
    private static bool PacksWildcardIn(ShellSession session, VirtualFile script)
    {
        VirtualDirectory? folder = null;

        foreach (var words in TextHelpers.SplitLines(script.Content).Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
        {
            if (words is ["cd", var path])
            {
                folder = session.FileSystem.GetDirectory(session.Resolve(path));
            }
            else if (words is [var command, ..] && VirtualPath.GetName(command) == "tar" && words.Contains("*") && !words.Contains("--")
                && folder is not null && session.CanWrite(folder))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The password's hash can be read, and it is a word the player can read too – maybe with a year or a <c>!</c> (<c>john --rules</c>).</summary>
    private static bool CanCrack(List<string> readableText, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var hash = PasswordHash.Sha256(password);
        return readableText.Any(text => text.Contains(hash, StringComparison.OrdinalIgnoreCase))
            && readableText.Any(text => PasswordHash.IsGuessableFrom(text, password));
    }

    private static bool CanReadFile(ShellSession session, HostFile file) =>
        session.FileSystem == file.FileSystem && CanReadFile(session, file.File);

    // CanRead also checks that every folder on the way can be passed through. The owner of a file can always
    // read it in the end: they may chmod it, whatever its permissions are.
    private static bool CanReadFile(ShellSession session, VirtualFile file) =>
        session.CanRead(file) || (file.Owner == session.User.Name && session.CanReach(file));

    /// <summary>
    /// The secret is in the text as-is or base64-encoded once or twice – or the whole text is base64 that
    /// decodes to something containing it. The player decodes such things with <c>base64 -d</c>.
    /// </summary>
    private static bool ContainsSecret(string text, string secret, int depth = 0)
    {
        var encoded = secret;

        for (var layer = 0; layer <= 2; layer++)
        {
            if (text.Contains(encoded, StringComparison.Ordinal))
            {
                return true;
            }

            encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(encoded));
        }

        return depth < 2 && TryDecodeBase64(text, out var decoded) && ContainsSecret(decoded, secret, depth + 1);
    }

    private static bool TryDecodeBase64(string text, out string decoded)
    {
        var compact = new string([.. text.Where(c => !char.IsWhiteSpace(c))]);
        var buffer = new byte[compact.Length];
        decoded = "";

        if (compact.Length < 8 || compact.Length % 4 != 0 || !Convert.TryFromBase64String(compact, buffer, out var length))
        {
            return false;
        }

        decoded = System.Text.Encoding.UTF8.GetString(buffer, 0, length);
        return true;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"^FLAG\{[^{}\s]+\}$")]
    private static partial Regex FlagPattern();
}
