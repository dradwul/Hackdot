namespace Hackdot.Core.Services.Desktop;

/// <summary>A cell in the desktop's icon grid, counted from 0 at the top left.</summary>
public readonly record struct GridCell(int Column, int Row);

/// <summary>
/// Where each desktop icon sits on the grid. Every icon has its own cell; dropping an icon on another one swaps
/// them. <see cref="MaxColumns"/> limits the width (a phone has three columns).
/// </summary>
public sealed class IconLayout
{
    private readonly Dictionary<string, GridCell> _cells;

    private IconLayout(IReadOnlyList<string> ids, int? maxColumns, bool columnFirst, Dictionary<string, GridCell> cells)
    {
        Ids = ids;
        MaxColumns = maxColumns;
        ColumnFirst = columnFirst;
        _cells = cells;
    }

    public IReadOnlyList<string> Ids { get; }

    public int? MaxColumns { get; }

    /// <summary>Default icons go down a column first (desktop) instead of along a row (phone).</summary>
    public bool ColumnFirst { get; }

    public GridCell this[string id] => _cells[id];

    public IReadOnlyDictionary<string, GridCell> Cells => _cells;

    /// <summary>The default layout: the icons in order, along rows of <paramref name="maxColumns"/> or down one column.</summary>
    public static IconLayout Default(IReadOnlyList<string> ids, int? maxColumns, bool columnFirst) =>
        Restore(ids, maxColumns, columnFirst, saved: null);

    /// <summary>
    /// A saved layout, checked: unknown icons, cells outside the grid and doubles are dropped, and icons without a
    /// (valid) cell get their default cell – or the first free one in default order.
    /// </summary>
    public static IconLayout Restore(IReadOnlyList<string> ids, int? maxColumns, bool columnFirst, IReadOnlyDictionary<string, GridCell>? saved)
    {
        var cells = new Dictionary<string, GridCell>(StringComparer.Ordinal);
        var taken = new HashSet<GridCell>();
        var layout = new IconLayout(ids, maxColumns, columnFirst, cells);

        foreach (var id in ids)
        {
            if (saved is not null && saved.TryGetValue(id, out var cell) && layout.Fits(cell) && taken.Add(cell))
            {
                cells[id] = cell;
            }
        }

        var index = 0;
        foreach (var id in ids)
        {
            if (cells.ContainsKey(id))
            {
                index++;
                continue;
            }

            var candidate = index;
            while (!taken.Add(layout.DefaultCell(candidate)))
            {
                candidate++;
            }

            cells[id] = layout.DefaultCell(candidate);
            index++;
        }

        return layout;
    }

    /// <summary>
    /// Moves an icon to <paramref name="target"/> (kept inside the grid). An icon already there takes the moved
    /// icon's old cell. Returns false when nothing changed.
    /// </summary>
    public bool Move(string id, GridCell target)
    {
        if (!_cells.TryGetValue(id, out var from))
        {
            return false;
        }

        target = new GridCell(
            Math.Clamp(target.Column, 0, MaxColumns is { } max ? max - 1 : int.MaxValue),
            Math.Max(0, target.Row));

        if (target == from)
        {
            return false;
        }

        if (_cells.FirstOrDefault(pair => pair.Value == target).Key is { } other)
        {
            _cells[other] = from;
        }

        _cells[id] = target;
        return true;
    }

    private bool Fits(GridCell cell) =>
        cell.Column >= 0 && cell.Row >= 0 && (MaxColumns is not { } max || cell.Column < max);

    private GridCell DefaultCell(int index)
    {
        if (ColumnFirst || MaxColumns is not { } columns)
        {
            return new GridCell(0, index);
        }

        return new GridCell(index % columns, index / columns);
    }
}
