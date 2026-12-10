namespace Hackdot.Core.Services.Games;

public enum SnakeDirection
{
    Up,
    Down,
    Left,
    Right,
}

public enum SnakeState
{
    /// <summary>Waiting for the first move.</summary>
    Ready,
    Running,
    Paused,
    Over,
}

public readonly record struct SnakeCell(int X, int Y);

/// <summary>
/// dotSnake, the hidden game in DotOS: the snake starts as the four letters of <c>hack</c> and grows by one dot for
/// every dot it eats. Hitting a wall or itself ends the game. The UI only draws this state and calls <see cref="Step"/>
/// every <see cref="TickMilliseconds"/>.
/// </summary>
public sealed class SnakeGame
{
    /// <summary>h, a, c, k.</summary>
    public const int StartLength = 4;

    private readonly LinkedList<SnakeCell> _segments = new();
    private readonly Queue<SnakeDirection> _turns = new();
    private readonly Random _random;

    public SnakeGame(int width = 16, int height = 16, int? seed = null)
    {
        if (width < StartLength + 2 || height < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "The board is too small for the snake.");
        }

        Width = width;
        Height = height;
        _random = seed is { } value ? new Random(value) : new Random();
        Reset();
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The snake from its front (the head) to its tail.</summary>
    public IReadOnlyCollection<SnakeCell> Segments => _segments;

    public SnakeCell Head => _segments.First!.Value;

    public SnakeDirection Direction { get; private set; }

    public SnakeCell Food { get; private set; }

    /// <summary>Dots eaten this game.</summary>
    public int Score { get; private set; }

    public SnakeState State { get; private set; }

    /// <summary>A bit faster for every few dots eaten.</summary>
    public int TickMilliseconds => Math.Max(75, 160 - Score / 3 * 10);

    /// <summary>Starts a new game (from Ready or Over) or carries on after a pause.</summary>
    public void Start()
    {
        if (State == SnakeState.Over)
        {
            Reset();
        }

        State = SnakeState.Running;
    }

    public void Pause()
    {
        if (State == SnakeState.Running)
        {
            State = SnakeState.Paused;
        }
    }

    /// <summary>
    /// Asks the snake to turn at its next step. A U-turn into itself is ignored; up to two turns are remembered, so a
    /// quick "up, left" works within one step.
    /// </summary>
    public void Turn(SnakeDirection direction)
    {
        var last = _turns.Count > 0 ? _turns.Last() : Direction;
        if (direction == last || direction == Opposite(last) || _turns.Count >= 2)
        {
            return;
        }

        _turns.Enqueue(direction);

        if (State is SnakeState.Ready or SnakeState.Paused)
        {
            State = SnakeState.Running;
        }
    }

    /// <summary>Moves the snake one cell. Returns true if something changed.</summary>
    public bool Step()
    {
        if (State != SnakeState.Running)
        {
            return false;
        }

        if (_turns.TryDequeue(out var turn))
        {
            Direction = turn;
        }

        var head = Move(Head, Direction);
        var eats = head == Food;

        // The tail moves out of the way this step – unless the snake grows.
        var body = eats ? _segments : _segments.Take(_segments.Count - 1);
        if (head.X < 0 || head.Y < 0 || head.X >= Width || head.Y >= Height || body.Contains(head))
        {
            State = SnakeState.Over;
            return true;
        }

        _segments.AddFirst(head);

        if (eats)
        {
            Score++;
            if (!PlaceFood())
            {
                // The whole board is snake: nothing left to eat.
                State = SnakeState.Over;
            }
        }
        else
        {
            _segments.RemoveLast();
        }

        return true;
    }

    /// <summary>Puts the dot on a given cell (tests only – in the game it lands on a random free cell).</summary>
    internal void PutFood(SnakeCell cell) => Food = cell;

    private void Reset()
    {
        _segments.Clear();
        _turns.Clear();
        Score = 0;
        Direction = SnakeDirection.Right;
        State = SnakeState.Ready;

        var y = Height / 2;
        var front = Width / 2 + 1;
        for (var i = 0; i < StartLength; i++)
        {
            _segments.AddLast(new SnakeCell(front - i, y));
        }

        PlaceFood();
    }

    private bool PlaceFood()
    {
        var free = new List<SnakeCell>();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var cell = new SnakeCell(x, y);
                if (!_segments.Contains(cell))
                {
                    free.Add(cell);
                }
            }
        }

        if (free.Count == 0)
        {
            return false;
        }

        Food = free[_random.Next(free.Count)];
        return true;
    }

    private static SnakeCell Move(SnakeCell cell, SnakeDirection direction) => direction switch
    {
        SnakeDirection.Up => cell with { Y = cell.Y - 1 },
        SnakeDirection.Down => cell with { Y = cell.Y + 1 },
        SnakeDirection.Left => cell with { X = cell.X - 1 },
        _ => cell with { X = cell.X + 1 },
    };

    private static SnakeDirection Opposite(SnakeDirection direction) => direction switch
    {
        SnakeDirection.Up => SnakeDirection.Down,
        SnakeDirection.Down => SnakeDirection.Up,
        SnakeDirection.Left => SnakeDirection.Right,
        _ => SnakeDirection.Left,
    };
}
