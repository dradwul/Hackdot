using Hackdot.Core.Models.Missions;
using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class StarTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    /// <summary>Played in the terminal: the third star counts commands (5 at most).</summary>
    private static readonly MissionDefinition Terminal = Catalog.Find("sloppy-intern")!;

    /// <summary>Played in the Browser: the third star is for no wrong flags.</summary>
    private static readonly MissionDefinition Web = Catalog.Find("any-password-will-do")!;

    private static GameState Playing(MissionDefinition mission)
    {
        var state = new GameState(Catalog, Solved(before: mission));
        state.Activate(Catalog.Find(mission.Id)!);
        return state;
    }

    private static GameProgressSnapshot Solved(MissionDefinition before) => new()
    {
        Missions = Catalog.Missions.TakeWhile(mission => mission.Id != before.Id)
            .ToDictionary(mission => mission.Id, mission => new MissionProgressSnapshot { Completed = true, PointsEarned = mission.Points }),
    };

    private static GameState Reload(GameState state) =>
        new(Catalog, GameState.DeserializeSnapshot(GameState.SerializeSnapshot(state.ToSnapshot())));

    private static void Run(GameState state, int commands, string command = "ls")
    {
        for (var i = 0; i < commands; i++)
        {
            state.RecordCommand(new CommandRun([[command]], false, false, TimeSpan.Zero));
        }
    }

    private static int Solve(GameState state)
    {
        state.RecordShown($"notes: {state.ActiveMission.Flag}\n");
        Assert.Equal(FlagCheckResult.Correct, state.SubmitFlag(state.ActiveMission.Flag));
        return state.Run.StarsEarned!.Value;
    }

    [Theory]
    [InlineData(5, 0, 3)]
    [InlineData(6, 0, 2)]
    [InlineData(1, 1, 1)]
    public void TerminalMission_CountsHintsAndCommands(int commands, int hints, int stars)
    {
        var state = Playing(Terminal);
        Run(state, commands);
        for (var i = 0; i < hints; i++)
        {
            state.UnlockNextHint();
        }

        Assert.Equal(stars, Solve(state));
        Assert.Equal(stars, state.ActiveProgress.Stars);
    }

    [Fact]
    public void HelpAndAnswersToPrompts_AreFree()
    {
        var state = Playing(Terminal);

        Run(state, 20, "help");
        Run(state, 20, "clear");
        Assert.False(state.RecordCommand(new CommandRun([], false, false, TimeSpan.Zero)));

        Assert.Equal(0, state.Run.Commands);
        Assert.True(state.RecordCommand(new CommandRun([["help"], ["grep", "ssh"]], false, false, TimeSpan.Zero)));
    }

    [Fact]
    public void WebMission_WantsTheFlagRightTheFirstTime()
    {
        var state = Playing(Web);
        Run(state, 50);
        Assert.Equal(3, Solve(state));

        state = Playing(Web);
        state.SubmitFlag("FLAG{guess}");

        // Reloading the page doesn't make the wrong flag go away.
        Assert.Equal(2, Solve(Reload(state)));
    }

    [Fact]
    public void AFlagFoundBeforeTheMachineRestarted_GivesNoThirdStar()
    {
        var state = Playing(Terminal);
        Run(state, 30);
        state.RecordShown(Terminal.Flag);
        state = Reload(state);

        Assert.Equal(FlagCheckResult.Correct, state.SubmitFlag(Terminal.Flag));
        Assert.Equal(2, state.ActiveProgress.Stars);
    }

    [Fact]
    public void Replay_StartsWithoutHints_AndCanOnlyMakeThingsBetter()
    {
        var state = Playing(Terminal);
        state.UnlockNextHint();
        Assert.Equal(1, Solve(state));
        var points = state.TotalScore;
        var completed = state.CompletedCount;

        state.Replay();
        Assert.True(state.IsPlaying);
        Assert.Equal(0, state.HintsShown);
        Assert.True(state.ActiveProgress.Completed);
        Assert.Equal(3, Solve(state));
        Assert.False(state.IsPlaying);
        Assert.Equal(3, state.ActiveProgress.Stars);

        // A worse run changes nothing.
        state.Replay();
        Assert.Equal(0, state.NextHintCost());
        state.UnlockNextHint();
        state.SubmitFlag("FLAG{guess}");
        Assert.Equal(1, Solve(state));
        Assert.Equal(3, state.ActiveProgress.Stars);
        Assert.Equal(0, state.ActiveProgress.FailedAttempts);
        Assert.Equal(1, state.ActiveProgress.HintsUnlocked);
        Assert.Equal(points, state.TotalScore);
        Assert.Equal(completed, state.CompletedCount);
    }

    [Fact]
    public void Replay_NeedsTheFlagToBeFoundAgain()
    {
        var state = Playing(Terminal);
        Assert.Throws<InvalidOperationException>(state.Replay);
        Solve(state);
        state.Replay();

        Assert.Equal(FlagCheckResult.NotFoundAgain, state.SubmitFlag(Terminal.Flag));
        Assert.True(state.IsPlaying);
        Assert.Equal(0, state.Run.FailedAttempts);
        Assert.Equal(3, Solve(state));
    }

    [Fact]
    public void StartingAnotherMission_EndsTheReplay()
    {
        var state = Playing(Terminal);
        Solve(state);
        state.Replay();

        state.Activate(state.NextMission!);
        state.Activate(Terminal);

        Assert.False(state.IsPlaying);
        Assert.False(state.RecordCommand(new CommandRun([["ls"]], false, false, TimeSpan.Zero)));
    }

    [Fact]
    public void Stars_AreSaved_AndOldSavesGetWhatTheyHaveEarned()
    {
        var state = Playing(Terminal);
        Solve(state);
        Assert.Equal(3, Reload(state).Progress(Terminal).Stars);

        var old = GameState.DeserializeSnapshot($$"""
            { "version": 1, "missions": {
                "first-steps": { "completed": true, "pointsEarned": 50 },
                "sloppy-intern": { "completed": true, "hintsUnlocked": 1, "pointsEarned": 90 },
                "hidden-in-the-shadows": { "completed": true, "pointsEarned": 200, "stars": 99 },
                "needle-in-the-log-stack": { "hintsUnlocked": 1, "stars": 3 } } }
            """);
        var restored = new GameState(Catalog, old);

        Assert.Equal([2, 1, 3, 0], Catalog.Missions.Take(4).Select(mission => restored.Progress(mission).Stars));
        Assert.Equal(6, restored.TotalStars);
    }

    [Fact]
    public void CommandsOnOtherMachinesCount_ButPasswordsDoNot()
    {
        var run = Play(Catalog.Find("door-number-22")!, "grep -ri lab-old ~/lab\nssh deploy@192.0.2.42\nD3ploy!2019\nls -a ~/app\ncat ~/app/.env").Run;

        Assert.Equal(4, run.Commands);
        Assert.Equal(3, run.StarsEarned);
    }

    /// <summary>Plays a solution (one input per line) as a real run, like the UI does.</summary>
    internal static GameState Play(MissionDefinition mission, string solution)
    {
        var state = Playing(mission);
        var terminal = new CommandInterpreter(new ShellSession(state.CreateFileSystem()), TestTerminal.Text);
        terminal.CommandRan += run => state.RecordCommand(run);

        foreach (var input in solution.Split('\n'))
        {
            state.RecordShown(terminal.Run(input));
        }

        state.SubmitFlag(mission.Flag);
        return state;
    }
}
