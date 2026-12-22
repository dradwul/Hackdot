using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Services;

/// <summary>A password hash found in a file, and the account it belongs to (<c>?</c> if the line doesn't say).</summary>
public sealed record HashEntry(string Account, string Hash);

/// <summary>
/// Real, unsalted SHA-256 – what careless apps store. The same password always gives the same hash, which is why a
/// list of common passwords is enough to crack it.
/// </summary>
public static partial class PasswordHash
{
    /// <summary>What people add to a word when a password "must contain a number and a symbol".</summary>
    private static readonly IReadOnlyList<string> Endings =
        ["", "1", "123", "!", .. Enumerable.Range(2018, 9).SelectMany(year => new[] { $"{year}", $"{year}!" })];

    public static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>Finds the hashes in lines like <c>kim:5e88…</c>, <c>kim,5e88…</c> or just <c>5e88…</c>.</summary>
    public static IReadOnlyList<HashEntry> Find(string text)
    {
        var entries = new List<HashEntry>();

        foreach (var line in TextHelpers.SplitLines(text))
        {
            if (HashPattern().Match(line) is { Success: true } match)
            {
                var account = line[..match.Index].Split([':', ',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                entries.Add(new HashEntry(account ?? "?", match.Value.ToLowerInvariant()));
            }
        }

        return entries;
    }

    /// <summary>
    /// The guesses for one word. With rules: also with a capital first letter, and with the usual endings
    /// (<c>1</c>, <c>123</c>, <c>!</c>, a year, a year and <c>!</c>).
    /// </summary>
    public static IEnumerable<string> Guesses(string word, bool rules)
    {
        if (!rules)
        {
            return [word];
        }

        var capitalized = word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
        return new[] { word, capitalized }.Distinct().SelectMany(form => Endings.Select(ending => form + ending));
    }

    /// <summary>Whether a wordlist made from the words in the text would crack the password.</summary>
    public static bool IsGuessableFrom(string text, string password) =>
        WordPattern().Matches(text)
            .Select(match => match.Value)
            .Where(word => password.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            .Any(word => Guesses(word, rules: true).Concat(Guesses(word.ToLowerInvariant(), rules: true)).Contains(password));

    [GeneratedRegex(@"\b[0-9a-fA-F]{64}\b")]
    private static partial Regex HashPattern();

    [GeneratedRegex(@"[A-Za-z0-9]+")]
    private static partial Regex WordPattern();
}
