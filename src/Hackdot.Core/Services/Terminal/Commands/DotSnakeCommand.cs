namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>dotsnake</c>: a secret. Not in <c>help</c>, not in Tab completion and not in the Guide – the only clue is
/// <c>/usr/games</c>. It opens the dotSnake game (the terminal tells the UI through <see cref="CommandInterpreter.AppRequested"/>).
/// </summary>
public sealed class DotSnakeCommand : ICommand
{
    public const string AppName = "Snake";

    public string Name => "dotsnake";

    public string Usage => "dotsnake";

    public IReadOnlyList<string> Examples { get; } = ["dotsnake"];

    public void Execute(CommandContext context)
    {
        context.Output.WriteLine(context.Localize("DotSnake.Starting"), OutputStyle.Success);
        context.Interpreter.RequestApp(AppName);
    }
}
