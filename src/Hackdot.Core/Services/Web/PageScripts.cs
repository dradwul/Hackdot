using System.Text;
using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Web;

public enum ScriptEventKind
{
    /// <summary><c>alert("hi")</c>: a box pops up.</summary>
    Alert,

    /// <summary>The page asks for an address: an image, <c>fetch</c> or a changed <c>location</c>.</summary>
    Request,

    /// <summary><c>console.log</c>.</summary>
    Log,

    /// <summary>The script stopped, e.g. <c>ReferenceError: x is not defined</c>. Never translated.</summary>
    Error,
}

public sealed record ScriptEvent(ScriptEventKind Kind, string Text);

/// <summary>
/// Finds the scripts in what a visitor wrote on a pretend page, and <em>acts out</em> the few things they are allowed
/// to do. Nothing is ever given to the real browser: a tiny reader of its own understands strings, <c>+</c>, variables,
/// <c>document.cookie</c> and a handful of calls, and the answer is only a list of events. That way any correct
/// cross-site scripting works, and no incorrect one can do harm.
/// </summary>
public static class PageScripts
{
    /// <summary>Plenty for any mission, and never a hang in the browser.</summary>
    private const int MaxEvents = 20;

    private const int MaxDepth = 3;

    /// <param name="html">What somebody wrote, as it ended up in the page.</param>
    /// <param name="cookie">What <c>document.cookie</c> says for whoever is looking.</param>
    /// <param name="address">The page's own address.</param>
    public static IReadOnlyList<ScriptEvent> Run(string html, string cookie, string address)
    {
        var events = new List<ScriptEvent>();
        Run(html, cookie, address, events, depth: 0);
        return [.. events.Take(MaxEvents)];
    }

    private static void Run(string html, string cookie, string address, List<ScriptEvent> events, int depth)
    {
        if (depth >= MaxDepth)
        {
            return;
        }

        foreach (var (tag, attributes, content) in HtmlPage.Tags(html))
        {
            if (events.Count >= MaxEvents)
            {
                return;
            }

            // Pictures and scripts are fetched whether or not there is any code around.
            if (tag is "img" or "script" or "iframe" && attributes.GetValueOrDefault("src") is { Length: > 1 } source && source.Contains('/'))
            {
                events.Add(new ScriptEvent(ScriptEventKind.Request, source));
            }

            var code = tag switch
            {
                "script" when !attributes.ContainsKey("src") => content,
                // No picture in these pages can be found, so onerror always happens – if there is an address to fail on.
                "img" or "video" or "audio" when attributes.ContainsKey("src") => attributes.GetValueOrDefault("onerror"),
                "svg" or "body" or "iframe" => attributes.GetValueOrDefault("onload"),
                "input" or "textarea" or "select" or "button" when attributes.ContainsKey("autofocus") => attributes.GetValueOrDefault("onfocus"),
                "details" when attributes.ContainsKey("open") => attributes.GetValueOrDefault("ontoggle"),
                _ => null,
            };

            if (string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            try
            {
                new Script(code, cookie, address, events, written => Run(written, cookie, address, events, depth + 1)).Run();
            }
            catch (ScriptException ex)
            {
                events.Add(new ScriptEvent(ScriptEventKind.Error, ex.Message));
            }
        }
    }

    private sealed class ScriptException(string message) : Exception(message);

    private enum Kind { Name, Text, Number, Symbol, End }

    private readonly record struct Token(Kind Kind, string Value, bool NewLine);

    private sealed class Script(string code, string cookie, string address, List<ScriptEvent> events, Action<string> write)
    {
        private const int MaxNesting = 40;

        private const string Undefined = "undefined";

        private readonly Dictionary<string, string> _variables = new(StringComparer.Ordinal);
        private List<Token> _tokens = [];
        private int _position;
        private int _nesting;

        private Token Next => _tokens[_position];

        public void Run()
        {
            _tokens = Tokenize();

            while (Next.Kind != Kind.End)
            {
                if (Take(";"))
                {
                    continue;
                }

                if (Next is { Kind: Kind.Name, Value: "var" or "let" or "const" })
                {
                    _position++;
                }

                Expression();

                // A new line ends a statement, like in real JavaScript.
                if (Next.Kind != Kind.End && !Is(";") && !Next.NewLine)
                {
                    throw Unexpected();
                }
            }
        }

        private string Expression()
        {
            if (++_nesting > MaxNesting)
            {
                throw new ScriptException("RangeError: Maximum call stack size exceeded");
            }

            // name = value, document.location = value, picture.src = value
            if (Next.Kind == Kind.Name)
            {
                var start = _position;
                var path = Path();

                if (Take("="))
                {
                    var value = Expression();
                    Assign(path, value);
                    _nesting--;
                    return value;
                }

                _position = start;
            }

            var left = Value();

            while (Take("+"))
            {
                left += Value();
            }

            _nesting--;
            return left;
        }

        private void Assign(string path, string value)
        {
            if (Location(path) || path.EndsWith(".src", StringComparison.Ordinal))
            {
                Request(value);
            }
            else if (path.EndsWith(".innerHTML", StringComparison.Ordinal))
            {
                write(value);
            }
            else if (!path.Contains('.'))
            {
                _variables[path] = value;
            }
        }

        private string Value()
        {
            var token = Next;

            if (token.Kind is Kind.Text or Kind.Number)
            {
                _position++;
                return token.Value;
            }

            if (Take("("))
            {
                var inside = Expression();
                Expect(")");
                return inside;
            }

            if (Is("{") || Is("["))
            {
                SkipBrackets();
                return "[object Object]";
            }

            if (token.Kind != Kind.Name)
            {
                throw Unexpected();
            }

            // new Image().src = "…"
            if (token.Value == "new")
            {
                _position++;
                var type = Path();
                _ = Is("(") ? Arguments() : [];

                if (Take("."))
                {
                    var member = Path();
                    Expect("=");
                    var value = Expression();
                    Assign(type + "." + member, value);
                    return value;
                }

                return $"[object {type}]";
            }

            var path = Path();
            return Is("(") ? Call(path, Arguments()) : Read(path);
        }

        private string Call(string path, List<string> arguments)
        {
            var first = arguments.FirstOrDefault() ?? "";
            var result = Undefined;

            switch (WithoutWindow(path))
            {
                case "alert" or "confirm" or "prompt" or "print":
                    events.Add(new ScriptEvent(ScriptEventKind.Alert, first));
                    break;
                case "console.log" or "console.error" or "console.info":
                    events.Add(new ScriptEvent(ScriptEventKind.Log, string.Join(' ', arguments)));
                    break;
                case "fetch" or "navigator.sendBeacon" or "open" or "location.assign" or "location.replace" or "document.location.assign" or "document.location.replace":
                    Request(first);
                    break;
                case "document.write" or "document.writeln":
                    write(first);
                    break;
                case "encodeURIComponent" or "encodeURI" or "escape":
                    result = Uri.EscapeDataString(first);
                    break;
                case "btoa":
                    result = Convert.ToBase64String(Encoding.UTF8.GetBytes(first));
                    break;
                case "String" or "document.cookie.toString":
                    result = path == "String" ? first : cookie;
                    break;
                default:
                    throw new ScriptException(path.Contains('.') ? $"TypeError: {path} is not a function" : $"ReferenceError: {path} is not defined");
            }

            // fetch(…).then(…): what happens with the answer doesn't matter here.
            while (Take("."))
            {
                Path();

                if (Is("("))
                {
                    SkipBrackets();
                }
            }

            return result;
        }

        private string Read(string path) => WithoutWindow(path) switch
        {
            "document.cookie" => cookie,
            "location" or "location.href" or "document.location" or "document.location.href" or "document.URL" => address,
            "location.origin" or "origin" => WebAddress.Parse(address, out _)?.Origin ?? address,
            "location.host" or "location.hostname" or "document.domain" => WebAddress.Parse(address, out _)?.Host ?? "",
            "true" or "false" or "null" or "undefined" or "this" => path,
            var name when _variables.TryGetValue(name, out var value) => value,
            var name when name.Contains('.') => Undefined,
            _ => throw new ScriptException($"ReferenceError: {path} is not defined"),
        };

        private void Request(string target) => events.Add(new ScriptEvent(ScriptEventKind.Request, target));

        private static bool Location(string path) =>
            WithoutWindow(path) is "location" or "location.href" or "document.location" or "document.location.href";

        private static string WithoutWindow(string path)
        {
            foreach (var prefix in (string[])["window.", "self.", "top.", "parent.", "globalThis."])
            {
                if (path.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return path[prefix.Length..];
                }
            }

            return path;
        }

        /// <summary>A name with its members: <c>document.location.href</c>.</summary>
        private string Path()
        {
            var path = Next.Kind == Kind.Name ? _tokens[_position++].Value : throw Unexpected();

            while (Is(".") && _tokens[_position + 1].Kind == Kind.Name)
            {
                path += "." + _tokens[_position + 1].Value;
                _position += 2;
            }

            return path;
        }

        private List<string> Arguments()
        {
            var arguments = new List<string>();
            Expect("(");

            if (Take(")"))
            {
                return arguments;
            }

            do
            {
                arguments.Add(Expression());
            }
            while (Take(","));

            if (!Take(")"))
            {
                throw Next.Kind == Kind.End ? new ScriptException("SyntaxError: missing ) after argument list") : Unexpected();
            }

            return arguments;
        }

        /// <summary>Skips <c>{ method: "POST" }</c> or <c>(answer => …)</c>.</summary>
        private void SkipBrackets()
        {
            var depth = 0;

            do
            {
                if (Next.Kind == Kind.End)
                {
                    throw Unexpected();
                }

                depth += Next.Kind != Kind.Symbol ? 0 : Next.Value is "(" or "{" or "[" ? 1 : Next.Value is ")" or "}" or "]" ? -1 : 0;
                _position++;
            }
            while (depth > 0);
        }

        private bool Is(string symbol) => Next.Kind == Kind.Symbol && Next.Value == symbol;

        private bool Take(string symbol)
        {
            if (!Is(symbol))
            {
                return false;
            }

            _position++;
            return true;
        }

        private void Expect(string symbol)
        {
            if (!Take(symbol))
            {
                throw Unexpected();
            }
        }

        private ScriptException Unexpected() =>
            new(Next.Kind == Kind.End ? "SyntaxError: Unexpected end of input" : $"SyntaxError: Unexpected token '{Next.Value}'");

        private List<Token> Tokenize()
        {
            var tokens = new List<Token>();
            var newLine = false;
            var i = 0;

            while (i < code.Length)
            {
                var c = code[i];
                var start = i;

                if (char.IsWhiteSpace(c))
                {
                    newLine |= c == '\n';
                    i++;
                    continue;
                }

                if (c == '/' && i + 1 < code.Length && code[i + 1] is '/' or '*')
                {
                    var end = code[i + 1] == '/' ? code.IndexOf('\n', i) : code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? code.Length : code[i + 1] == '/' ? end : end + 2;
                    continue;
                }

                if (c is '"' or '\'' or '`')
                {
                    ReadText(tokens, ref i, newLine);
                }
                else if (char.IsLetter(c) || c is '_' or '$')
                {
                    while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] is '_' or '$'))
                    {
                        i++;
                    }

                    tokens.Add(new Token(Kind.Name, code[start..i], newLine));
                }
                else if (char.IsAsciiDigit(c))
                {
                    while (i < code.Length && (char.IsAsciiDigit(code[i]) || code[i] == '.'))
                    {
                        i++;
                    }

                    tokens.Add(new Token(Kind.Number, code[start..i], newLine));
                }
                else
                {
                    i++;
                    tokens.Add(new Token(Kind.Symbol, c.ToString(), newLine));
                }

                newLine = false;
            }

            tokens.Add(new Token(Kind.End, "", newLine));
            return tokens;
        }

        /// <summary>A string. <c>`…${document.cookie}…`</c> becomes <c>("…" + document.cookie + "…")</c>.</summary>
        private void ReadText(List<Token> tokens, ref int i, bool newLine)
        {
            var quote = code[i++];
            var text = new StringBuilder();
            var isTemplate = quote == '`';

            if (isTemplate)
            {
                tokens.Add(new Token(Kind.Symbol, "(", newLine));
            }

            while (true)
            {
                if (i >= code.Length || (code[i] == '\n' && !isTemplate))
                {
                    throw new ScriptException(isTemplate ? "SyntaxError: Unterminated template literal" : "SyntaxError: Invalid or unexpected token");
                }

                if (code[i] == quote)
                {
                    i++;
                    break;
                }

                if (isTemplate && code[i] == '$' && i + 1 < code.Length && code[i + 1] == '{')
                {
                    var end = code.IndexOf('}', i);

                    if (end < 0)
                    {
                        throw new ScriptException("SyntaxError: Unterminated template literal");
                    }

                    tokens.Add(new Token(Kind.Text, text.ToString(), false));
                    tokens.Add(new Token(Kind.Symbol, "+", false));
                    var inside = new Script(code[(i + 2)..end], cookie, address, events, write).Tokenize();
                    tokens.AddRange(inside.Take(inside.Count - 1));
                    tokens.Add(new Token(Kind.Symbol, "+", false));
                    text.Clear();
                    i = end + 1;
                    continue;
                }

                if (code[i] == '\\' && i + 1 < code.Length)
                {
                    i++;
                    text.Append(code[i] == 'n' ? '\n' : code[i]);
                }
                else
                {
                    text.Append(code[i]);
                }

                i++;
            }

            tokens.Add(new Token(Kind.Text, text.ToString(), !isTemplate && newLine));

            if (isTemplate)
            {
                tokens.Add(new Token(Kind.Symbol, ")", false));
            }
        }
    }
}
