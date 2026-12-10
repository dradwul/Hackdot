using System.Globalization;

namespace Hackdot.Core.Services.Terminal.Commands;

/// <summary>
/// <c>ps</c>: the programs running right now. Plain <c>ps</c> shows your own; <c>ps aux</c> (or <c>ps -ef</c>)
/// shows everyone's, with the full command line – which sometimes says more than it should.
/// </summary>
public sealed class PsCommand : ICommand
{
    private static readonly HashSet<string> EveryoneOptions = new(StringComparer.Ordinal) { "aux", "-aux", "ax", "-ax", "-e", "-ef", "-A" };

    public string Name => "ps";

    public string Usage => "ps [aux]";

    public IReadOnlyList<string> Examples { get; } = ["ps", "ps aux", "ps aux | grep root"];

    public void Execute(CommandContext context)
    {
        if (context.Arguments.FirstOrDefault(argument => !EveryoneOptions.Contains(argument)) is { } unknown)
        {
            context.Error("Error.InvalidOption", Name, unknown.TrimStart('-'));
            return;
        }

        var processes = context.Session.FileSystem.Processes;

        // Linux-style output: never translated, invariant number format.
        if (context.Arguments.Count == 0)
        {
            context.Output.WriteLine("    PID CMD");
            foreach (var process in processes.Where(process => process.User == context.Session.User.Name))
            {
                var program = process.Command.Split(' ')[0];
                context.Output.WriteLine($"{process.Pid,7} {program[(program.LastIndexOf('/') + 1)..].TrimStart('-')}");
            }

            return;
        }

        context.Output.WriteLine("USER          PID %CPU %MEM COMMAND");
        foreach (var process in processes)
        {
            context.Output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{process.User,-10} {process.Pid,6} {process.Cpu,4:0.0} {process.Memory,4:0.0} {process.Command}"));
        }
    }
}
