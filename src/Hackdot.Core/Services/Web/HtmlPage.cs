using System.Net;
using System.Text;

namespace Hackdot.Core.Services.Web;

public abstract record HtmlNode;

public sealed record HtmlText(string Text) : HtmlNode;

public sealed record HtmlElement(string Tag, IReadOnlyDictionary<string, string> Attributes, IReadOnlyList<HtmlNode> Children) : HtmlNode
{
    public string? this[string name] => Attributes.GetValueOrDefault(name);
}

/// <summary>
/// A small, forgiving HTML reader for the pretend Browser. Only known, harmless elements and attributes come out:
/// scripts, styles, comments and everything else are dropped, so a page can never do anything in the real browser.
/// </summary>
public sealed record HtmlPage(string? Title, IReadOnlyList<HtmlNode> Body)
{
    private static readonly HashSet<string> Elements = new(StringComparer.Ordinal)
    {
        "h1", "h2", "h3", "h4", "p", "div", "span", "section", "header", "footer", "nav", "main", "ul", "ol", "li", "a", "b",
        "strong", "i", "em", "small", "code", "pre", "br", "hr", "table", "thead", "tbody", "tr", "th", "td", "form", "label",
        "input", "button", "center",
    };

    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal)
    {
        "class", "href", "action", "method", "name", "type", "value", "placeholder",
    };

    private static readonly HashSet<string> Empty = new(StringComparer.Ordinal) { "br", "hr", "input", "img", "meta", "link" };

    private sealed record Open(string Tag, Dictionary<string, string> Attributes, List<HtmlNode> Children);

    public static HtmlPage Parse(string html)
    {
        string? title = null;
        var root = new Open("", [], []);
        var open = new Stack<Open>([root]);
        var position = 0;

        while (position < html.Length)
        {
            var tagStart = html.IndexOf('<', position);

            if (tagStart != position)
            {
                var text = html[position..(tagStart < 0 ? html.Length : tagStart)];
                open.Peek().Children.Add(new HtmlText(WebUtility.HtmlDecode(text)));
                position = tagStart < 0 ? html.Length : tagStart;
                continue;
            }

            if (html.AsSpan(position).StartsWith("<!--"))
            {
                position = After(html, "-->", position + 4);
                continue;
            }

            var next = position + 1 < html.Length ? html[position + 1] : ' ';

            if (!char.IsAsciiLetter(next) && next is not ('/' or '!' or '?'))
            {
                // A lone '<' is just text.
                open.Peek().Children.Add(new HtmlText("<"));
                position++;
                continue;
            }

            var end = TagEnd(html, position);
            var inside = html[(position + 1)..end].TrimEnd('/');
            position = Math.Min(end + 1, html.Length);

            if (next is '!' or '?')
            {
                continue;
            }

            if (next == '/')
            {
                var closing = inside[1..].Trim().ToLowerInvariant();

                if (open.Any(element => element.Tag == closing))
                {
                    while (Close(open) != closing)
                    {
                    }
                }

                continue;
            }

            var (tag, attributes) = ReadTag(inside);

            if (tag is "script" or "style" or "title")
            {
                var close = html.IndexOf("</" + tag, position, StringComparison.OrdinalIgnoreCase);
                var content = html[position..(close < 0 ? html.Length : close)];
                title = tag == "title" ? WebUtility.HtmlDecode(content).Trim() : title;
                position = close < 0 ? html.Length : After(html, ">", close);
            }
            else if (!Elements.Contains(tag))
            {
                // <html>, <body> and anything unknown: skip the tag, keep what's inside.
            }
            else if (Empty.Contains(tag))
            {
                open.Peek().Children.Add(new HtmlElement(tag, attributes, []));
            }
            else
            {
                open.Push(new Open(tag, attributes, []));
            }
        }

        while (open.Count > 1)
        {
            Close(open);
        }

        return new HtmlPage(title, root.Children);
    }

    /// <summary>
    /// Every tag as it was written, harmful ones included, with all its attributes – and the text inside a script. For
    /// <see cref="PageScripts"/>; nothing from here is ever drawn.
    /// </summary>
    internal static IEnumerable<(string Tag, IReadOnlyDictionary<string, string> Attributes, string Content)> Tags(string html)
    {
        var position = 0;

        while (html.IndexOf('<', position) is var start and >= 0)
        {
            if (html.AsSpan(start).StartsWith("<!--"))
            {
                position = After(html, "-->", start + 4);
                continue;
            }

            if (start + 1 >= html.Length || !char.IsAsciiLetter(html[start + 1]))
            {
                position = start + 1;
                continue;
            }

            var end = TagEnd(html, start);
            var (tag, attributes) = ReadTag(html[(start + 1)..end], all: true);
            var content = "";
            position = Math.Min(end + 1, html.Length);

            if (tag == "script")
            {
                var close = html.IndexOf("</script", position, StringComparison.OrdinalIgnoreCase);
                content = html[position..(close < 0 ? html.Length : close)];
                position = close < 0 ? html.Length : After(html, ">", close);
            }

            yield return (tag, attributes, content);
        }
    }

    private static string Close(Stack<Open> open)
    {
        var element = open.Pop();
        open.Peek().Children.Add(new HtmlElement(element.Tag, element.Attributes, element.Children));
        return element.Tag;
    }

    private static int After(string html, string text, int from) =>
        html.IndexOf(text, from, StringComparison.Ordinal) is var found and >= 0 ? found + text.Length : html.Length;

    /// <summary>The <c>&gt;</c> that ends a tag – not one inside a quoted attribute.</summary>
    private static int TagEnd(string html, int start)
    {
        char? quote = null;

        for (var i = start; i < html.Length; i++)
        {
            if (quote is not null)
            {
                quote = html[i] == quote ? null : quote;
            }
            else if (html[i] is '"' or '\'')
            {
                quote = html[i];
            }
            else if (html[i] == '>')
            {
                return i;
            }
        }

        return html.Length;
    }

    private static (string Tag, Dictionary<string, string> Attributes) ReadTag(string inside, bool all = false)
    {
        var i = 0;
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
        var tag = Word().ToLowerInvariant();

        while (true)
        {
            while (i < inside.Length && (char.IsWhiteSpace(inside[i]) || inside[i] == '/'))
            {
                i++;
            }

            if (i >= inside.Length)
            {
                return (tag, attributes);
            }

            var name = Word().ToLowerInvariant();

            if (name.Length == 0)
            {
                i++;
                continue;
            }

            var value = "";

            if (i < inside.Length && inside[i] == '=')
            {
                i++;
                value = Value();
            }

            if (all || Attributes.Contains(name))
            {
                attributes.TryAdd(name, WebUtility.HtmlDecode(value));
            }
        }

        string Word()
        {
            var start = i;
            while (i < inside.Length && !char.IsWhiteSpace(inside[i]) && inside[i] is not ('=' or '"' or '\''))
            {
                i++;
            }

            return inside[start..i];
        }

        string Value()
        {
            if (i < inside.Length && inside[i] is '"' or '\'')
            {
                var quote = inside[i++];
                var close = inside.IndexOf(quote, i);
                close = close < 0 ? inside.Length : close;
                var quoted = inside[i..close];
                i = Math.Min(close + 1, inside.Length);
                return quoted;
            }

            var value = new StringBuilder();
            while (i < inside.Length && !char.IsWhiteSpace(inside[i]))
            {
                value.Append(inside[i++]);
            }

            return value.ToString();
        }
    }
}
