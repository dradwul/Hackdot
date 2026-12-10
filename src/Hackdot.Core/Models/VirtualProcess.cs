namespace Hackdot.Core.Models;

/// <summary>
/// A program running on the simulated computer, as <c>ps</c> shows it. Nothing really runs: missions list the
/// processes that tell their story (a miner from <c>/tmp</c>, a forgotten script with a password on its command line).
/// </summary>
public sealed record VirtualProcess(int Pid, string User, string Command, double Cpu = 0.0, double Memory = 0.1);
