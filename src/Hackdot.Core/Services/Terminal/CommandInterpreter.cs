using Hackdot.Core.Models;
using Hackdot.Core.Services.Terminal.Commands;
using Microsoft.Extensions.Localization;

namespace Hackdot.Core.Services.Terminal;

/// <summary>Parses and runs command lines against a <see cref="ShellSession"/>.</summary>
public sealed class CommandInterpreter
{
    private readonly Dictionary<string, ICommand> _commandsByName;
    private readonly List<ICommand> _hiddenCommands;
    private readonly List<string> _history;
    private readonly IStringLocalizer<TerminalResources> _text;

    /// <param name="history">
    /// Where typed commands are remembered (for <c>history</c> and the ↑ key). Pass the same list to the next
    /// interpreter to keep the history when the terminal reconnects to another machine.
    /// </param>
    public CommandInterpreter(
        ShellSession session,
        IStringLocalizer<TerminalResources> text,
        IEnumerable<ICommand>? commands = null,
        List<string>? history = null)
    {
        Session = session;
        Text = text;
        _text = text;
        Commands = [.. commands ?? DefaultCommands()];
        _history = history ?? [];
        _terminal = this;

        // Hidden commands run like any other, but help, Tab and the Guide only know Commands.
        // Case-insensitive on purpose: phone keyboards love to capitalize the first letter.
        _hiddenCommands = commands is null ? [.. HiddenCommands()] : [];
        _commandsByName = Commands.Concat(_hiddenCommands).ToDictionary(command => command.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Who and where you are. Changes when you log in to another machine with <c>ssh</c>.</summary>
    public ShellSession Session { get; private set; }

    private readonly Stack<ShellSession> _connections = new();

    private readonly HashSet<string> _knownHosts = new(StringComparer.Ordinal);

    /// <summary>The terminal is logged in to another machine (with <c>ssh</c>); <c>exit</c> goes back.</summary>
    public bool IsRemote => _connections.Count > 0;

    /// <summary>The machine you would return to with <c>exit</c>, if you are logged in to another one.</summary>
    public string? PreviousHostname => _connections.TryPeek(out var previous) ? previous.FileSystem.Hostname : null;

    /// <summary>Logs the terminal in to another machine, remembering where it was so <c>exit</c> can go back.</summary>
    internal void Connect(ShellSession remote)
    {
        _connections.Push(Session);
        Session = remote;
    }

    /// <summary>Closes the connection to the machine you are logged in to. Returns the session that was closed, or <c>null</c>.</summary>
    internal ShellSession? Disconnect()
    {
        if (!_connections.TryPop(out var previous))
        {
            return null;
        }

        var closed = Session;
        Session = previous;
        return closed;
    }

    private readonly List<VirtualHost> _foundHosts = [];

    /// <summary>The machines the player has reached or scanned so far – what Tab may complete without spoiling anything.</summary>
    public IReadOnlyList<VirtualHost> FoundHosts => _foundHosts;

    internal void AddFoundHost(VirtualHost host)
    {
        if (!_foundHosts.Contains(host))
        {
            _foundHosts.Add(host);
        }
    }

    /// <summary>Remembers a machine like <c>~/.ssh/known_hosts</c>. Returns <c>true</c> the first time.</summary>
    internal bool AddKnownHost(string address) => _knownHosts.Add(address);

    public IStringLocalizer Text { get; }

    /// <summary>Commands in the order <c>help</c> lists them.</summary>
    public IReadOnlyList<ICommand> Commands { get; }

    public static IReadOnlyList<ICommand> DefaultCommands() =>
    [
        new HelpCommand(),
        new LsCommand(),
        new CdCommand(),
        new PwdCommand(),
        new CatCommand(),
        new HeadCommand(),
        new TailCommand(),
        new LessCommand(),
        new GrepCommand(),
        new FindCommand(),
        new ChmodCommand(),
        new TouchCommand(),
        new WcCommand(),
        new SortCommand(),
        new UniqCommand(),
        new CutCommand(),
        new EchoCommand(),
        new Base64Command(),
        new Sha256SumCommand(),
        new JohnCommand(),
        new GobusterCommand(),
        new FileCommand(),
        new StringsCommand(),
        new DateCommand(),
        new TarCommand(),
        new SleepCommand(),
        new PsCommand(),
        new WhoamiCommand(),
        new SuCommand(),
        new SudoCommand(),
        new BashCommand(),
        new ExportCommand(),
        new PingCommand(),
        new NmapCommand(),
        new SshCommand(),
        new CurlCommand(),
        new ExitCommand(),
        new HistoryCommand(),
        new ClearCommand(),
    ];

    /// <summary>Secrets: they work when typed, but aren't listed anywhere.</summary>
    public static IReadOnlyList<ICommand> HiddenCommands() => [new DotSnakeCommand()];

    /// <summary>A command asked the desktop to open an app (e.g. <c>dotsnake</c> → the game).</summary>
    public event Action<string>? AppRequested;

    public void RequestApp(string app) => AppRequested?.Invoke(app);

    public ICommand? FindCommand(string name) =>
        _commandsByName.GetValueOrDefault(name) ?? (BashCommand.Names.Contains(name) ? _commandsByName.GetValueOrDefault("bash") : null);

    /// <summary>Part of the shell itself: always found, whatever <c>PATH</c> says.</summary>
    private static readonly HashSet<string> BuiltIns = new(StringComparer.Ordinal) { "cd", "pwd", "echo", "exit", "export", "help", "history", "clear" };

    /// <summary>
    /// Finds the command for the first word of a stage: a name (<c>cat</c>) or a path to its program
    /// (<c>/usr/bin/cat</c>). <paramref name="program"/> is the program file, which may be set-user-ID.
    /// A name is looked up folder by folder in <c>PATH</c>, and the first match wins – so a script called <c>date</c> in a
    /// folder that comes first is run instead of the real one. Then there is no command, only <paramref name="program"/>.
    /// </summary>
    private ICommand? ResolveCommand(string word, out VirtualFile? program)
    {
        program = null;

        if (!word.Contains('/'))
        {
            var command = FindCommand(word);

            if (command is not null && BuiltIns.Contains(command.Name))
            {
                return command;
            }

            foreach (var folder in (Session.GetVariable(ShellSession.PathVariable) ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                var directory = Session.Resolve(folder);

                if (command is not null && SetUidPrograms.SearchPath.Contains(directory))
                {
                    break;
                }

                if (Session.FileSystem.GetFile(directory + "/" + word) is { } file && Session.CanExecute(file)
                    && (file.Runs is not null || !SetUidPrograms.SearchPath.Contains(directory) || file.Content.StartsWith("#!", StringComparison.Ordinal)))
                {
                    program = file;
                    return null;
                }
            }

            // Kinder than a real shell: a PATH without the system's folders still finds the commands.
            program = command is null ? null : SetUidPrograms.FindProgram(Session.FileSystem, command.Name);
            return command;
        }

        var path = Session.Resolve(word);
        var name = VirtualPath.GetName(path);
        program = Session.FileSystem.GetFile(path);

        // Only the program folders hold commands – even when the mission didn't put a file there. Anywhere else,
        // a file is a script (or nothing at all).
        return SetUidPrograms.SearchPath.Contains(VirtualPath.GetParent(path)) ? FindCommand(name) : null;
    }

    /// <summary>
    /// Whether time passes (and cron jobs run) after each command. Off for the shells that run scripts and jobs.
    /// </summary>
    public bool RunsScheduledJobs { get; init; } = true;

    /// <summary>How many scripts deep this shell is (0 for the terminal).</summary>
    public int ScriptDepth { get; init; }

    /// <summary>The terminal ran a command line (not raised for scripts and cron jobs). Used for achievements.</summary>
    public event Action<Missions.CommandRun>? CommandRan;

    /// <summary>Commands the player has typed, oldest first. Answers to questions (like passwords) are never included.</summary>
    public IReadOnlyList<string> History => _history;

    public void ClearHistory() => _history.Clear();

    /// <summary>
    /// Set while a command waits for the player to type something, e.g. <c>Password:</c> after <c>su</c>.
    /// The next <see cref="Execute"/> call answers the question instead of running a command.
    /// </summary>
    public string? PendingInputLabel => _pendingInput?.Label;

    /// <summary>The pending input should not be shown or remembered (a password).</summary>
    public bool PendingInputIsSecret => _pendingInput?.Secret == true;

    private PendingInput? _pendingInput;

    private sealed record PendingInput(string Label, bool Secret, Action<string, CommandOutput> OnInput);

    internal void RequestInput(string label, bool secret, Action<string, CommandOutput> onInput) =>
        _pendingInput = new PendingInput(label, secret, onInput);

    /// <summary>The prompt, e.g. <c>user@dotos:~/Documents$</c>, optionally followed by a typed command.</summary>
    public OutputLine Prompt(string? input = null)
    {
        List<OutputSegment> segments =
        [
            // Root's prompt is red: a classic reminder that you can break things now.
            new($"{Session.User.Name}@{Session.FileSystem.Hostname}", Session.User.IsRoot ? OutputStyle.Error : OutputStyle.Success),
            new(":"),
            new(Session.DisplayDirectory, OutputStyle.Directory),
            new(Session.User.IsRoot ? "# " : "$ "),
        ];

        if (!string.IsNullOrEmpty(input))
        {
            segments.Add(new OutputSegment(input));
        }

        return new OutputLine(segments);
    }

    public IReadOnlyList<OutputLine> Welcome() =>
    [
        OutputLine.Plain(Text["Welcome.Title"], OutputStyle.Accent),
        OutputLine.Plain(Text["Welcome.Hint"], OutputStyle.Muted),
        OutputLine.Plain(""),
    ];

    public CommandResult Execute(string input)
    {
        if (_pendingInput is { } pending)
        {
            _pendingInput = null;
            var output = new CommandOutput();

            try
            {
                pending.OnInput(input, output);
            }
            catch (Exception)
            {
                output.Error(Text["Error.Unexpected", "?"]);
            }

            CommandRan?.Invoke(new Missions.CommandRun([], Session.User.IsRoot, false, TimeSpan.Zero));
            return new CommandResult(output.Lines, clearScreen: false);
        }

        if (string.IsNullOrWhiteSpace(input))
        {
            return CommandResult.Empty;
        }

        // Spaces at the end (Tab completion leaves one) don't change the command, so they aren't remembered –
        // unless the last one is escaped, like in 'cat my\ '.
        var remembered = input.TrimEnd();
        if (remembered.EndsWith('\\'))
        {
            remembered = input;
        }

        // Like bash with 'ignoredups': running the same command twice in a row is remembered once.
        if (_history.Count == 0 || _history[^1] != remembered)
        {
            _history.Add(remembered);
        }

        IReadOnlyList<ParsedCommand> pipeline;

        try
        {
            pipeline = CommandLineParser.ParseLine(input, Session.GetVariable);
        }
        catch (CommandSyntaxException ex)
        {
            return new CommandResult([OutputLine.Error(Text[ex.ResourceKey])], clearScreen: false);
        }

        // The machine the command started on: after 'exit' the terminal may be somewhere else.
        var machine = Session.FileSystem;
        var startTime = machine.Now;
        var lines = new List<OutputLine>();
        string? standardInput = null;
        var clearScreen = false;
        var ranAsRoot = false;

        for (var i = 0; i < pipeline.Count; i++)
        {
            var isLast = i == pipeline.Count - 1;
            var stage = RunStage(pipeline[i], standardInput, !isLast);
            ranAsRoot |= stage.RanAsRoot;
            var kept = Redirect(pipeline[i].Redirections, stage.Output, out var stdoutRedirected);

            if (isLast)
            {
                lines.AddRange(kept);
                clearScreen = stage.ClearRequested;
            }
            else
            {
                lines.AddRange(kept.Where(line => line.IsError));
                standardInput = stdoutRedirected ? "" : TextOf(kept.Where(line => !line.IsError).ToList(), stage.OmitFinalNewline);
            }
        }

        if (RunsScheduledJobs)
        {
            PassTime(machine, startTime);

            var wroteFile = pipeline.SelectMany(command => command.Redirections)
                .Any(redirection => redirection.Target is not (Redirection.Nowhere or Redirection.ToOutput));
            CommandRan?.Invoke(new Missions.CommandRun(
                [.. pipeline.Select(command => command.Words)], ranAsRoot || Session.User.IsRoot, wroteFile, machine.Now - startTime));
        }

        return clearScreen ? new CommandResult([], clearScreen: true) : new CommandResult(lines, clearScreen: false);
    }

    private sealed record StageResult(IReadOnlyList<OutputLine> Output, bool OmitFinalNewline, bool ClearRequested, bool RanAsRoot = false);

    private StageResult RunStage(ParsedCommand stage, string? standardInput, bool outputIsPiped)
    {
        // Wildcards become file names first – the command sees "a.jpg b.jpg", never "*.jpg" (unless nothing matched).
        IReadOnlyList<string> words = stage.Wildcards is { Count: > 0 } wildcards
            ? [.. stage.Words.SelectMany((word, index) => wildcards.Contains(index) ? WildcardExpander.Expand(Session, word) : [word])]
            : stage.Words;
        var output = new CommandOutput();

        // A line with only a redirection, like '> notes.txt', just creates (or empties) the file.
        if (words.Count == 0)
        {
            return new StageResult([], false, false);
        }

        // 'NAME=value' sets a variable; in front of a command it only counts for that command.
        if (ExportCommand.TryParse(words[0], out var name, out var value))
        {
            var variables = Session.Variables;
            var before = variables.GetValueOrDefault(name);
            variables[name] = value;

            if (words.Count == 1)
            {
                return new StageResult([], false, false);
            }

            var result = RunStage(new ParsedCommand([.. words.Skip(1)], []), standardInput, outputIsPiped);

            if (before is null)
            {
                variables.Remove(name);
            }
            else
            {
                variables[name] = before;
            }

            return result;
        }

        if (ResolveCommand(words[0], out var program) is not { } command)
        {
            if ((program ?? (words[0].Contains('/') ? Session.GetNode(words[0]) : null)) is VirtualFile script)
            {
                return new StageResult(output.Lines, false, false, RunScript(words[0], script, output));
            }
            else
            {
                output.Error(Text["Error.CommandNotFound", words[0]]);
            }

            return new StageResult(output.Lines, false, false);
        }

        // A set-user-ID program runs as its owner – the session of the logged-in user stays as it is.
        var session = SetUidPrograms.EffectiveUser(Session, command.Name, program) is { } owner
            ? Session.RunningAs(owner)
            : Session;

        var context = new CommandContext(command.Name, [.. words.Skip(1)], standardInput, session, Text, this)
        {
            OutputIsPiped = outputIsPiped,
            IsSetUserId = session != Session,
        };

        try
        {
            command.Execute(context);
        }
        catch (Exception)
        {
            // A bug in one command should never take down the whole terminal.
            context.Output.Error(Text["Error.Unexpected", command.Name]);
        }

        return new StageResult(
            context.Output.Lines, context.Output.OmitFinalNewline, context.ClearRequested, context.RanAsRoot || (session != Session && session.User.IsRoot));
    }

    /// <summary>
    /// Applies <c>&gt;</c>, <c>&gt;&gt;</c>, <c>2&gt;</c> and <c>2&gt;&amp;1</c>, and returns the lines that are left for the
    /// screen (or the next command). The shell opens the files as the logged-in user – not as a set-user-ID owner.
    /// </summary>
    private List<OutputLine> Redirect(IReadOnlyList<Redirection> redirections, IReadOnlyList<OutputLine> output, out bool stdoutRedirected)
    {
        var lines = output.ToList();
        var problems = new List<OutputLine>();
        var errorRedirect = redirections.LastOrDefault(redirection => redirection.Stream == 2);
        var outputRedirect = redirections.LastOrDefault(redirection => redirection.Stream == 1);
        stdoutRedirected = outputRedirect is not null;

        // 2>&1: error messages become normal output, so they follow it into a file or a pipe.
        if (errorRedirect?.Target == Redirection.ToOutput)
        {
            lines = [.. lines.Select(line => line.IsError ? OutputLine.Plain(line.Text) : line)];
            errorRedirect = null;
        }

        // Every redirection opens (and creates) its file – even an earlier one that the last one overrides.
        foreach (var redirection in redirections.Where(redirection => redirection.Target != Redirection.ToOutput))
        {
            var content = redirection == errorRedirect ? lines.Where(line => line.IsError).ToList()
                : redirection == outputRedirect ? lines.Where(line => !line.IsError).ToList()
                : [];

            if (FileWriter.Write(Session, redirection.Target, TextOf(content, false), redirection.Append) is { } problem)
            {
                problems.Add(OutputLine.Error(Text[problem, redirection.Target]));
            }
        }

        if (errorRedirect is not null)
        {
            lines.RemoveAll(line => line.IsError);
        }

        if (outputRedirect is not null)
        {
            lines.RemoveAll(line => !line.IsError);
        }

        lines.AddRange(problems);
        return lines;
    }

    /// <summary>The lines as text, each ending in a line break – what a pipe or a file gets.</summary>
    private static string TextOf(IReadOnlyList<OutputLine> lines, bool omitFinalNewline)
    {
        var text = string.Join('\n', lines.Select(line => line.Text));
        return lines.Count == 0 || omitFinalNewline ? text : text + "\n";
    }

    /// <summary>Scripts can start scripts, but not forever.</summary>
    private const int MaxScriptDepth = 4;

    /// <summary>
    /// Runs a script or a compiled program (<see cref="VirtualFile.Runs"/>). Like Linux, only a compiled program respects
    /// set-user-ID: then its commands run as the owner – but with the <c>PATH</c> of whoever started it.
    /// </summary>
    /// <returns>True if it ran as root.</returns>
    private bool RunScript(string displayPath, VirtualFile script, CommandOutput output)
    {
        if (!Session.CanExecute(script))
        {
            output.Error(Text["Error.ScriptPermissionDenied", displayPath]);
            return false;
        }

        var user = script.Runs is not null && FilePermissions.HasSetUid(script.Mode) && Session.FileSystem.FindUser(script.Owner) is { } owner
            ? owner
            : Session.User;

        RunLines(Session.RunningAs(user), script.Runs ?? TextHelpers.SplitLines(script.Content), displayPath, output);
        return user.IsRoot;
    }

    /// <summary>
    /// Runs lines as <paramref name="session"/>, in a sub-shell (so a <c>cd</c> doesn't move the caller). Empty lines and
    /// <c># comments</c> are skipped.
    /// </summary>
    /// <param name="name">What is running, for error messages.</param>
    /// <returns>True if one of the lines gave the player a new shell.</returns>
    internal bool RunLines(ShellSession session, IEnumerable<string> lines, string name, CommandOutput output)
    {
        if (ScriptDepth >= MaxScriptDepth)
        {
            output.Error(Text["Error.ScriptTooDeep", name]);
            return false;
        }

        var shell = Subshell(session.RunningAs(session.User), _terminal);
        var shellsBefore = _terminal?._shellsOpened;

        foreach (var line in lines.Select(line => line.Trim()))
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            foreach (var result in shell.Execute(line).Lines)
            {
                if (result.IsError)
                {
                    output.Error(result.Text);
                }
                else
                {
                    output.WriteLine(result.Text);
                }
            }
        }

        return _terminal?._shellsOpened != shellsBefore;
    }

    /// <summary>The terminal the player types in, also seen from the scripts it runs. <c>null</c> in a cron job: nobody is there.</summary>
    private CommandInterpreter? _terminal;

    private int _shellsOpened;

    /// <summary>The player is typing here directly, so a command can ask for more input.</summary>
    internal bool IsInteractive => _terminal == this;

    /// <summary>
    /// A program started a shell as <paramref name="user"/>: the player's terminal becomes that user until <c>exit</c>.
    /// In a cron job the shell has nobody to talk to and ends at once.
    /// </summary>
    /// <param name="program">The program the shell came from.</param>
    internal void OpenShell(VirtualUser user, string program, CommandOutput output)
    {
        if (_terminal is not { } terminal)
        {
            return;
        }

        if (terminal.Session.User == user)
        {
            output.WriteLine(Text["Shell.Same", program, user.Name], OutputStyle.Muted);
            return;
        }

        terminal._shellsOpened++;
        terminal.Session.PushUser(user, goHome: false);
        output.WriteLine(Text["Shell.Opened", program, user.Name], OutputStyle.Muted);
    }

    private CommandInterpreter Subshell(ShellSession session, CommandInterpreter? terminal)
    {
        var shell = new CommandInterpreter(session, _text, Commands)
        {
            RunsScheduledJobs = false,
            ScriptDepth = ScriptDepth + 1,
            _terminal = terminal,
        };

        // A script can use the same secrets – and open apps – as the terminal it runs from.
        foreach (var hidden in _hiddenCommands)
        {
            shell._commandsByName.TryAdd(hidden.Name, hidden);
            shell._hiddenCommands.Add(hidden);
        }

        shell.AppRequested += RequestApp;
        return shell;
    }

    /// <summary>
    /// Time moves on a minute for every command (plus whatever <c>sleep</c> added). Cron jobs that were due in that
    /// time run now, in the background: their output goes nowhere, like on a real server.
    /// </summary>
    private void PassTime(VirtualFileSystem fileSystem, DateTime startTime)
    {
        fileSystem.Now = fileSystem.Now.AddMinutes(1);

        var minute = new DateTime(startTime.Year, startTime.Month, startTime.Day, startTime.Hour, startTime.Minute, 0).AddMinutes(1);

        // A day at most: enough for any sleep, and never a hang.
        for (var runs = 0; minute <= fileSystem.Now && runs < 24 * 60; runs++, minute = minute.AddMinutes(1))
        {
            foreach (var job in Cron.Jobs(fileSystem).Where(job => job.IsDue(minute)))
            {
                RunJob(fileSystem, job, minute);
            }
        }
    }

    private void RunJob(VirtualFileSystem fileSystem, CronJob job, DateTime time)
    {

        if (fileSystem.FindUser(job.User) is not { } user)
        {
            return;
        }

        Subshell(new ShellSession(fileSystem, user.Name), terminal: null).Execute(job.Command);
        Cron.Log(fileSystem, job, time);
    }
}
