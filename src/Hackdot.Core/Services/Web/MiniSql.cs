using System.Globalization;
using System.Text;
using Hackdot.Core.Models.Definitions;

namespace Hackdot.Core.Services.Web;

/// <summary>What went wrong, worded like SQLite does. Never translated: it is output from a pretend program.</summary>
public sealed class SqlException(string message) : Exception(message);

public sealed record SqlResult(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string?>> Rows);

/// <summary>
/// A tiny SQL database for the pretend web sites. It reads one <c>SELECT</c> – with <c>WHERE</c>, <c>UNION</c>,
/// <c>ORDER BY</c>, <c>LIMIT</c> and comments – so an injection is really parsed and run, and any correct one works.
/// Nothing can be changed: there is no INSERT, UPDATE or DROP. The table names are in <c>sqlite_master</c>.
/// </summary>
public static class MiniSql
{
    /// <summary>Plenty for any mission, and never a hang in the browser.</summary>
    private const int MaxLength = 2000;

    private const int MaxDepth = 50;

    public static SqlResult Run(IReadOnlyList<SqlTableDefinition> tables, string sql)
    {
        if (sql.Length > MaxLength)
        {
            throw new SqlException("query is too long");
        }

        return new Parser(Tokenize(sql), tables).Query();
    }

    private enum Kind { Word, Quoted, Text, Number, Symbol, End }

    private readonly record struct Token(Kind Kind, string Value);

    private static List<Token> Tokenize(string sql)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < sql.Length)
        {
            var c = sql[i];
            var start = i;

            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (At("--"))
            {
                i = sql.IndexOf('\n', i) is var line and >= 0 ? line : sql.Length;
            }
            else if (At("/*"))
            {
                i = sql.IndexOf("*/", i + 2, StringComparison.Ordinal) is var close and >= 0 ? close + 2 : sql.Length;
            }
            else if (c is '\'' or '"')
            {
                // A doubled quote inside is one quote: 'it''s'.
                var text = new StringBuilder();

                for (i++; ; i++)
                {
                    if (i >= sql.Length)
                    {
                        throw new SqlException($"unrecognized token: \"{sql[start..]}\"");
                    }

                    if (sql[i] == c)
                    {
                        i++;

                        if (i >= sql.Length || sql[i] != c)
                        {
                            break;
                        }
                    }

                    text.Append(sql[i]);
                }

                tokens.Add(new Token(c == '"' ? Kind.Quoted : Kind.Text, text.ToString()));
            }
            else if (char.IsAsciiDigit(c))
            {
                while (i < sql.Length && (char.IsAsciiDigit(sql[i]) || sql[i] == '.'))
                {
                    i++;
                }

                tokens.Add(new Token(Kind.Number, sql[start..i]));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
                {
                    i++;
                }

                tokens.Add(new Token(Kind.Word, sql[start..i]));
            }
            else if (At("<>") || At("!=") || At("<=") || At(">=") || At("==") || At("||"))
            {
                tokens.Add(new Token(Kind.Symbol, sql[i..(i += 2)]));
            }
            else if ("=<>(),*+-.;".Contains(c))
            {
                tokens.Add(new Token(Kind.Symbol, sql[i..++i]));
            }
            else
            {
                throw new SqlException($"unrecognized token: \"{c}\"");
            }
        }

        tokens.Add(new Token(Kind.End, ""));
        return tokens;

        bool At(string text) => string.CompareOrdinal(sql, i, text, 0, text.Length) == 0;
    }

    /// <summary>One row while it is being looked at: the table it is from and its values (all null when only checking names).</summary>
    private sealed record Row(SqlTableDefinition? Table, string Alias, IReadOnlyList<string?>? Values);

    private delegate string? Expression(Row row);

    private sealed class Parser(List<Token> tokens, IReadOnlyList<SqlTableDefinition> tables)
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "DISTINCT", "ALL", "FROM", "WHERE", "AND", "OR", "NOT", "UNION", "ORDER", "BY", "LIMIT", "AS", "LIKE", "IS",
            "IN", "NULL", "ASC", "DESC", "GROUP", "HAVING", "INSERT", "UPDATE", "DELETE", "DROP", "CREATE", "SET", "INTO", "VALUES", "TABLE",
        };

        private int _position;
        private int _depth;

        private Token Next => tokens[_position];

        public SqlResult Query()
        {
            var (columns, rows) = Select();

            while (Take("UNION"))
            {
                var all = Take("ALL");
                var (moreColumns, more) = Select();

                if (moreColumns.Count != columns.Count)
                {
                    throw new SqlException($"SELECTs to the left and right of UNION{(all ? " ALL" : "")} do not have the same number of result columns");
                }

                rows.AddRange(more);
                rows = all ? rows : Distinct(rows);
            }

            if (Take("ORDER"))
            {
                Expect("BY");
                rows = Order(columns, rows);
            }

            if (Take("LIMIT"))
            {
                if (Next.Kind != Kind.Number || !int.TryParse(Next.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                {
                    throw Unexpected();
                }

                _position++;
                rows = [.. rows.Take(count)];
            }

            if (Take(";") && Next.Kind != Kind.End)
            {
                throw new SqlException("You can only execute one statement at a time.");
            }

            return Next.Kind == Kind.End ? new SqlResult(columns, rows) : throw Unexpected();
        }

        private (List<string> Columns, List<IReadOnlyList<string?>> Rows) Select()
        {
            Expect("SELECT");
            var distinct = Take("DISTINCT");
            var items = new List<(string Name, Expression? Value)>();   // no value: every column (*)

            do
            {
                if (Take("*"))
                {
                    items.Add(("*", null));
                    continue;
                }

                var from = _position;
                var value = Or();
                var name = string.Concat(tokens[from.._position].Select(token => token.Value));

                if (Take("AS") || Next.Kind == Kind.Quoted || (Next.Kind == Kind.Word && !Keywords.Contains(Next.Value)))
                {
                    name = Name();
                }

                items.Add((name, value));
            }
            while (Take(","));

            SqlTableDefinition? table = null;
            var alias = "";

            if (Take("FROM"))
            {
                table = Table(Name());
                alias = Take("AS") || (Next.Kind == Kind.Word && !Keywords.Contains(Next.Value)) ? Name() : table.Name;
            }

            var where = Take("WHERE") ? Or() : null;

            if (table is null && items.Any(item => item.Value is null))
            {
                throw new SqlException("no tables specified");
            }

            // Ask for everything once without a row, so a name that doesn't exist is an error even if nothing matches.
            var nothing = new Row(table, alias, null);
            where?.Invoke(nothing);
            items.ForEach(item => item.Value?.Invoke(nothing));

            var source = table is null ? [new Row(null, "", null)] : table.Rows.Select(values => new Row(table, alias, values));
            var rows = source
                .Where(row => where is null || IsTrue(where(row)))
                .Select(row => (IReadOnlyList<string?>)[.. items.SelectMany(item => item.Value is { } value ? [value(row)] : row.Values!)])
                .ToList();

            return ([.. items.SelectMany(item => item.Value is null ? table!.Columns : [item.Name])], distinct ? Distinct(rows) : rows);
        }

        private SqlTableDefinition Table(string name)
        {
            if (name.Equals("sqlite_master", StringComparison.OrdinalIgnoreCase) || name.Equals("sqlite_schema", StringComparison.OrdinalIgnoreCase))
            {
                return new SqlTableDefinition
                {
                    Name = name,
                    Columns = ["type", "name", "tbl_name", "sql"],
                    Rows = [.. tables.Select(table => new List<string?>
                    {
                        "table", table.Name, table.Name, $"CREATE TABLE {table.Name} ({string.Join(", ", table.Columns)})",
                    })],
                };
            }

            return tables.FirstOrDefault(table => table.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new SqlException($"no such table: {name}");
        }

        /// <summary>By column number or name. Numbers sort before text, like in SQLite.</summary>
        private List<IReadOnlyList<string?>> Order(List<string> columns, List<IReadOnlyList<string?>> rows)
        {
            var term = 1;
            IOrderedEnumerable<IReadOnlyList<string?>>? sorted = null;

            do
            {
                int index;

                if (Next.Kind == Kind.Number)
                {
                    if (!int.TryParse(Next.Value, NumberStyles.None, CultureInfo.InvariantCulture, out index) || index < 1 || index > columns.Count)
                    {
                        throw new SqlException($"{Ordinal(term)} ORDER BY term out of range - should be between 1 and {columns.Count}");
                    }

                    index--;
                    _position++;
                }
                else
                {
                    var name = Name();
                    index = columns.FindIndex(column => column.Equals(name, StringComparison.OrdinalIgnoreCase));

                    if (index < 0)
                    {
                        throw new SqlException($"no such column: {name}");
                    }
                }

                var comparer = Comparer<string?>.Create((left, right) => left is null || right is null ? (left is null ? 0 : 1) - (right is null ? 0 : 1) : Compare(left, right));
                var descending = Take("DESC") || (Take("ASC") && false);
                sorted = (sorted, descending) switch
                {
                    (null, false) => rows.OrderBy(row => row[index], comparer),
                    (null, true) => rows.OrderByDescending(row => row[index], comparer),
                    (_, false) => sorted.ThenBy(row => row[index], comparer),
                    (_, true) => sorted.ThenByDescending(row => row[index], comparer),
                };
                term++;
            }
            while (Take(","));

            return [.. sorted];
        }

        private static string Ordinal(int number) => number + (number switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

        private Expression Or()
        {
            if (++_depth > MaxDepth)
            {
                throw new SqlException("Expression tree is too large");
            }

            var left = And();

            while (Take("OR"))
            {
                var (a, b) = (left, And());
                left = row => (Truth(a(row)), Truth(b(row))) switch { (true, _) or (_, true) => "1", (null, _) or (_, null) => null, _ => "0" };
            }

            _depth--;
            return left;
        }

        private Expression And()
        {
            var left = Not();

            while (Take("AND"))
            {
                var (a, b) = (left, Not());
                left = row => (Truth(a(row)), Truth(b(row))) switch { (false, _) or (_, false) => "0", (null, _) or (_, null) => null, _ => "1" };
            }

            return left;
        }

        private Expression Not()
        {
            var turns = 0;

            while (Take("NOT"))
            {
                turns++;
            }

            var value = Comparison();
            return turns == 0 ? value : row => Truth(value(row)) is { } truth ? Bool(truth == (turns % 2 == 0)) : null;
        }

        private Expression Comparison()
        {
            var left = Sum();

            while (true)
            {
                var a = left;

                if (Next.Kind == Kind.Symbol && Next.Value is "=" or "==" or "<>" or "!=" or "<" or ">" or "<=" or ">=")
                {
                    var symbol = tokens[_position++].Value;
                    var b = Sum();
                    left = row => a(row) is { } x && b(row) is { } y
                        ? Bool(symbol switch
                        {
                            "=" or "==" => Compare(x, y) == 0,
                            "<>" or "!=" => Compare(x, y) != 0,
                            "<" => Compare(x, y) < 0,
                            ">" => Compare(x, y) > 0,
                            "<=" => Compare(x, y) <= 0,
                            _ => Compare(x, y) >= 0,
                        })
                        : null;
                }
                else if (Take("IS"))
                {
                    var not = Take("NOT");
                    Expect("NULL");
                    left = row => Bool(a(row) is null != not);
                }
                else if (Is("LIKE") || Is("IN") || (Is("NOT") && _position + 1 < tokens.Count && tokens[_position + 1].Value.ToUpperInvariant() is "LIKE" or "IN"))
                {
                    var not = Take("NOT");

                    if (Take("LIKE"))
                    {
                        var pattern = Sum();
                        left = row => a(row) is { } x && pattern(row) is { } y ? Bool(Like(x, y) != not) : null;
                        continue;
                    }

                    Expect("IN");
                    Expect("(");
                    var choices = new List<Expression>();

                    do
                    {
                        choices.Add(Or());
                    }
                    while (Take(","));

                    Expect(")");
                    left = row =>
                    {
                        // Every choice is asked for, so a wrong name is always noticed.
                        var values = choices.Select(choice => choice(row)).ToList();
                        return a(row) is { } x ? Bool(values.Any(value => value is not null && Compare(x, value) == 0) != not) : null;
                    };
                }
                else
                {
                    return left;
                }
            }
        }

        private Expression Sum()
        {
            var left = Value();

            while (Next.Kind == Kind.Symbol && Next.Value is "+" or "-" or "||")
            {
                var symbol = tokens[_position++].Value;
                var (a, b) = (left, Value());
                left = row => a(row) is { } x && b(row) is { } y
                    ? symbol switch
                    {
                        "+" => Format(Number(x) + Number(y)),
                        "-" => Format(Number(x) - Number(y)),
                        _ => x + y,
                    }
                    : null;
            }

            return left;
        }

        private Expression Value()
        {
            var token = Next;

            if (Take("("))
            {
                var inside = Or();
                Expect(")");
                return inside;
            }

            if (Take("-"))
            {
                if (Next.Kind != Kind.Number)
                {
                    throw Unexpected();
                }

                var negative = "-" + tokens[_position++].Value;
                return _ => negative;
            }

            switch (token.Kind)
            {
                case Kind.Text or Kind.Number:
                    _position++;
                    return _ => token.Value;

                case Kind.Word when Take("NULL"):
                    return _ => null;

                case Kind.Quoted:
                case Kind.Word when !Keywords.Contains(token.Value):
                    _position++;

                    if (Is("("))
                    {
                        throw new SqlException($"no such function: {token.Value}");
                    }

                    if (Take("."))
                    {
                        var column = Name();
                        return row => row.Alias.Equals(token.Value, StringComparison.OrdinalIgnoreCase) && Column(row, column) is { } index
                            ? row.Values?[index]
                            : throw new SqlException($"no such column: {token.Value}.{column}");
                    }

                    // SQLite reads "text" as a string when there is no such column.
                    return row => Column(row, token.Value) is { } index ? row.Values?[index]
                        : token.Kind == Kind.Quoted ? token.Value
                        : throw new SqlException($"no such column: {token.Value}");

                default:
                    throw Unexpected();
            }
        }

        private static int? Column(Row row, string name) =>
            row.Table?.Columns.FindIndex(column => column.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } index and >= 0 ? index : null;

        private string Name() =>
            Next.Kind == Kind.Quoted || (Next.Kind == Kind.Word && !Keywords.Contains(Next.Value)) ? tokens[_position++].Value : throw Unexpected();

        private bool Is(string word) => Next.Kind is Kind.Word or Kind.Symbol && Next.Value.Equals(word, StringComparison.OrdinalIgnoreCase);

        private bool Take(string word)
        {
            if (!Is(word))
            {
                return false;
            }

            _position++;
            return true;
        }

        private void Expect(string word)
        {
            if (!Take(word))
            {
                throw Unexpected();
            }
        }

        private SqlException Unexpected() =>
            new(Next.Kind == Kind.End ? "incomplete input" : $"near \"{Next.Value}\": syntax error");
    }

    private static List<IReadOnlyList<string?>> Distinct(IEnumerable<IReadOnlyList<string?>> rows)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return [.. rows.Where(row => seen.Add(string.Join('\u001f', row.Select(value => value ?? "\u001e"))))];
    }

    private static string Bool(bool value) => value ? "1" : "0";

    private static bool IsTrue(string? value) => Truth(value) == true;

    /// <summary>Text counts as the number it starts with, so 'abc' is false.</summary>
    private static bool? Truth(string? value) => value is null ? null : Number(value) != 0;

    private static decimal Number(string value)
    {
        var length = value.StartsWith('-') ? 1 : 0;

        while (length < value.Length && (char.IsAsciiDigit(value[length]) || value[length] == '.'))
        {
            length++;
        }

        return decimal.TryParse(value[..length], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    private static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static int Compare(string left, string right) =>
        decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? x.CompareTo(y)
            : string.CompareOrdinal(left, right);

    /// <summary><c>%</c> is any text and <c>_</c> any one character; upper and lower case are the same.</summary>
    private static bool Like(string text, string pattern)
    {
        // Row by row, so no pattern can make it slow.
        var matches = new bool[text.Length + 1];
        matches[0] = true;

        foreach (var c in pattern)
        {
            var next = new bool[text.Length + 1];
            next[0] = c == '%' && matches[0];

            for (var i = 1; i <= text.Length; i++)
            {
                next[i] = c == '%'
                    ? matches[i] || next[i - 1]
                    : matches[i - 1] && (c == '_' || char.ToUpperInvariant(c) == char.ToUpperInvariant(text[i - 1]));
            }

            matches = next;
        }

        return matches[^1];
    }
}
