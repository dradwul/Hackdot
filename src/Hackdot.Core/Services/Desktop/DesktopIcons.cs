using System.Text.Json;

namespace Hackdot.Core.Services.Desktop;

/// <summary>
/// The desktop icons' places – one layout for phones and one for larger screens, so arranging the icons on one
/// never moves them on the other.
/// </summary>
public sealed class DesktopIcons
{
    /// <summary>A phone shows at most three icons per row.</summary>
    public const int PhoneColumns = 3;

    private DesktopIcons(IconLayout phone, IconLayout wide)
    {
        Phone = phone;
        Wide = wide;
    }

    public IconLayout Phone { get; }

    /// <summary>Tablets and computers: icons down the left side by default.</summary>
    public IconLayout Wide { get; }

    public IconLayout For(bool wide) => wide ? Wide : Phone;

    public static DesktopIcons Default(IReadOnlyList<string> ids) => Load(ids, json: null);

    /// <summary>Reads what <see cref="Serialize"/> wrote. Anything broken or missing falls back to the defaults.</summary>
    public static DesktopIcons Load(IReadOnlyList<string> ids, string? json)
    {
        DesktopIconsSnapshot? snapshot = null;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                snapshot = JsonSerializer.Deserialize(json, CoreJsonContext.Default.DesktopIconsSnapshot);
            }
            catch (JsonException)
            {
            }
        }

        return new DesktopIcons(
            IconLayout.Restore(ids, PhoneColumns, columnFirst: false, ToCells(snapshot?.Phone)),
            IconLayout.Restore(ids, maxColumns: null, columnFirst: true, ToCells(snapshot?.Wide)));
    }

    public string Serialize() => JsonSerializer.Serialize(
        new DesktopIconsSnapshot(FromCells(Phone), FromCells(Wide)),
        CoreJsonContext.Default.DesktopIconsSnapshot);

    private static Dictionary<string, GridCell>? ToCells(Dictionary<string, int[]>? saved) =>
        saved?.Where(pair => pair.Value is { Length: 2 })
            .ToDictionary(pair => pair.Key, pair => new GridCell(pair.Value[0], pair.Value[1]), StringComparer.Ordinal);

    private static Dictionary<string, int[]> FromCells(IconLayout layout) =>
        layout.Cells.ToDictionary(pair => pair.Key, pair => new[] { pair.Value.Column, pair.Value.Row });
}

/// <summary>Saved as <c>{ "phone": { "Files": [0, 0], … }, "wide": { … } }</c>.</summary>
public sealed record DesktopIconsSnapshot(Dictionary<string, int[]>? Phone, Dictionary<string, int[]>? Wide);
