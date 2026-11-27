using System.Text;

namespace Hackdot.Core.Services;

/// <summary>
/// The name the player types on the login screen. It is a display name only: in the terminal the player is still
/// the Linux user <c>player</c>, which the missions depend on.
/// </summary>
public static class PlayerName
{
    public const int MaxLength = 20;

    /// <summary>Written in mission mails (subject or body) where the player's name goes.</summary>
    public const string Placeholder = "{player}";

    /// <summary>
    /// A tidy version of what was typed: trimmed, spaces collapsed, no control characters or braces, at most
    /// <see cref="MaxLength"/> characters. <c>null</c> when nothing usable is left.
    /// </summary>
    public static string? Clean(string? input)
    {
        if (input is null)
        {
            return null;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (char.IsWhiteSpace(c))
            {
                if (builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }
            }
            else if (!char.IsControl(c) && c is not ('{' or '}' or '<' or '>'))
            {
                builder.Append(c);
            }
        }

        var name = builder.ToString().Trim();
        if (name.Length > MaxLength)
        {
            name = name[..MaxLength].TrimEnd();
        }

        return name.Length == 0 ? null : name;
    }

    /// <summary>The first word of the name – what colleagues call you in a mail ("Hi Ada").</summary>
    public static string FirstName(string name) => name.Split(' ', 2)[0];

    /// <summary>Puts the player's name where a text says <see cref="Placeholder"/>.</summary>
    public static string Personalize(string text, string name) =>
        text.Contains(Placeholder, StringComparison.Ordinal) ? text.Replace(Placeholder, name, StringComparison.Ordinal) : text;
}
