using Hackdot.Core.Services.Games;

namespace Hackdot.Core.Tests;

public class SnakeGameTests
{
    private static SnakeGame Create()
    {
        var game = new SnakeGame(10, 10, seed: 1);
        game.PutFood(new SnakeCell(0, 0)); // out of the way unless a test moves it
        return game;
    }

    [Fact]
    public void StartsAsFourSegments_HackMovingRight()
    {
        var game = Create();

        Assert.Equal(SnakeState.Ready, game.State);
        Assert.Equal([new(6, 5), new(5, 5), new(4, 5), new(3, 5)], game.Segments);
        Assert.Equal(SnakeDirection.Right, game.Direction);
        Assert.DoesNotContain(new SnakeGame(10, 10, seed: 7).Food, new SnakeGame(10, 10, seed: 7).Segments);
    }

    [Fact]
    public void Step_DoesNothingUntilStarted()
    {
        var game = Create();

        Assert.False(game.Step());
        game.Start();
        Assert.True(game.Step());
        Assert.Equal(new SnakeCell(7, 5), game.Head);
        Assert.Equal(SnakeGame.StartLength, game.Segments.Count);
    }

    [Fact]
    public void Turning_StartsTheGame_AndUTurnsAreIgnored()
    {
        var game = Create();

        game.Turn(SnakeDirection.Left); // straight back into itself: ignored
        Assert.Equal(SnakeState.Ready, game.State);

        game.Turn(SnakeDirection.Up);
        Assert.Equal(SnakeState.Running, game.State);
        game.Step();
        Assert.Equal(new SnakeCell(6, 4), game.Head);
    }

    [Fact]
    public void TwoQuickTurns_AreBothRemembered()
    {
        var game = Create();
        game.Start();

        game.Turn(SnakeDirection.Up);
        game.Turn(SnakeDirection.Left);
        game.Step();
        game.Step();

        Assert.Equal(new SnakeCell(5, 4), game.Head);
        Assert.Equal(SnakeDirection.Left, game.Direction);
    }

    [Fact]
    public void EatingADot_GrowsTheSnake_AndScores()
    {
        var game = Create();
        game.PutFood(new SnakeCell(7, 5));
        game.Start();

        game.Step();

        Assert.Equal(1, game.Score);
        Assert.Equal(SnakeGame.StartLength + 1, game.Segments.Count);
        Assert.DoesNotContain(game.Food, game.Segments);
    }

    [Fact]
    public void HittingAWall_EndsTheGame()
    {
        var game = Create();
        game.Start();

        for (var i = 0; i < 10 && game.State == SnakeState.Running; i++)
        {
            game.Step();
        }

        Assert.Equal(SnakeState.Over, game.State);
        Assert.Equal(new SnakeCell(9, 5), game.Head);
    }

    [Fact]
    public void HittingItself_EndsTheGame()
    {
        var game = Create();
        game.PutFood(new SnakeCell(7, 5));
        game.Start();
        game.Step(); // eats: five long

        game.Turn(SnakeDirection.Up);
        game.Step();
        game.Turn(SnakeDirection.Left);
        game.Step();
        game.Turn(SnakeDirection.Down);
        game.Step();

        Assert.Equal(SnakeState.Over, game.State);
    }

    [Fact]
    public void FollowingItsOwnTail_IsAllowed()
    {
        // A square of four: the head moves into the cell the tail is just leaving.
        var game = Create();
        game.Start();
        game.Turn(SnakeDirection.Up);
        game.Step();
        game.Turn(SnakeDirection.Left);
        game.Step();
        game.Turn(SnakeDirection.Down);
        game.Step();

        Assert.Equal(SnakeState.Running, game.State);
    }

    [Fact]
    public void StartAfterGameOver_BeginsAgain()
    {
        var game = Create();
        game.Start();
        while (game.State == SnakeState.Running)
        {
            game.Step();
        }

        game.Start();

        Assert.Equal(SnakeState.Running, game.State);
        Assert.Equal(0, game.Score);
        Assert.Equal(SnakeGame.StartLength, game.Segments.Count);
    }

    [Fact]
    public void Pause_StopsTheSnake_UntilStartOrATurn()
    {
        var game = Create();
        game.Start();
        game.Pause();

        Assert.False(game.Step());
        game.Turn(SnakeDirection.Down);
        Assert.True(game.Step());
    }

    [Fact]
    public void GetsFaster_WithMoreDots()
    {
        var game = Create();
        var slow = game.TickMilliseconds;
        game.Start();
        for (var i = 0; i < 6; i++)
        {
            game.PutFood(game.Head with { X = game.Head.X + (game.Direction == SnakeDirection.Right ? 1 : 0), Y = game.Head.Y + (game.Direction == SnakeDirection.Down ? 1 : 0) });
            if (game.Head.X == game.Width - 2)
            {
                game.Turn(SnakeDirection.Down);
            }

            game.Step();
        }

        Assert.True(game.TickMilliseconds < slow);
    }
}
