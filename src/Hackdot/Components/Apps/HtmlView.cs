using Hackdot.Core.Services.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Hackdot.Components.Apps;

/// <summary>
/// Draws a pretend web page. Only the elements <see cref="HtmlPage"/> lets through are created; links and forms go to
/// the pretend browser, never to the real one.
/// </summary>
public sealed class HtmlView : ComponentBase
{
    private readonly Dictionary<string, string> _fields = new(StringComparer.Ordinal);
    private HtmlPage? _shown;

    [Parameter, EditorRequired] public HtmlPage Page { get; set; } = default!;

    [Parameter] public EventCallback<string> OnFollow { get; set; }

    [Parameter] public EventCallback<HtmlForm> OnSubmit { get; set; }

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_shown, Page))
        {
            _shown = Page;
            _fields.Clear();
        }
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // A new page is a new element, so nothing typed on the last one stays in its fields.
        builder.OpenElement(0, "div");
        builder.SetKey(Page);
        builder.AddAttribute(1, "class", "web-body");
        AddNodes(builder, Page.Body);
        builder.CloseElement();
    }

    private void AddNodes(RenderTreeBuilder builder, IReadOnlyList<HtmlNode> nodes)
    {
        foreach (var node in nodes)
        {
            builder.OpenRegion(2);

            if (node is HtmlText text)
            {
                builder.AddContent(0, text.Text);
            }
            else if (node is HtmlElement element)
            {
                AddElement(builder, element);
            }

            builder.CloseRegion();
        }
    }

    private void AddElement(RenderTreeBuilder builder, HtmlElement element)
    {
        builder.OpenElement(0, element.Tag);

        // Prefixed, so a page's class names never pick up the game's own styles.
        if (element["class"] is { } names)
        {
            builder.AddAttribute(1, "class", string.Join(' ', names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(name => "web-" + name)));
        }

        switch (element.Tag)
        {
            case "a" when element["href"] is { } link:
                builder.AddAttribute(2, "href", "#");
                builder.AddAttribute(3, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => OnFollow.InvokeAsync(link)));
                builder.AddEventPreventDefaultAttribute(4, "onclick", true);
                break;

            case "form":
                builder.AddAttribute(2, "onsubmit", EventCallback.Factory.Create<EventArgs>(
                    this, () => OnSubmit.InvokeAsync(new HtmlForm(element["action"], element["method"], new Dictionary<string, string>(_fields)))));
                builder.AddEventPreventDefaultAttribute(3, "onsubmit", true);
                break;

            case "input":
                AddInput(builder, element);
                break;

            case "button":
                builder.AddAttribute(2, "type", "submit");
                break;
        }

        AddNodes(builder, element.Children);
        builder.CloseElement();
    }

    private void AddInput(RenderTreeBuilder builder, HtmlElement element)
    {
        var name = element["name"] ?? "";
        var type = element["type"] is "password" or "number" or "submit" or "hidden" ? element["type"]! : "text";

        if (element["value"] is { } value && name.Length > 0)
        {
            _fields.TryAdd(name, value);
        }

        builder.AddAttribute(2, "type", type);
        builder.AddAttribute(3, "value", _fields.GetValueOrDefault(name) ?? element["value"]);
        builder.AddAttribute(4, "placeholder", element["placeholder"]);
        builder.AddAttribute(5, "aria-label", element["placeholder"] ?? name);

        // It's a game: the real browser shouldn't offer to fill in or save anything.
        builder.AddAttribute(6, "autocomplete", type == "password" ? "new-password" : "off");
        builder.AddAttribute(7, "autocapitalize", "off");
        builder.AddAttribute(8, "spellcheck", "false");

        if (name.Length > 0)
        {
            builder.AddAttribute(9, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, args => _fields[name] = args.Value?.ToString() ?? ""));
        }
    }
}

/// <summary>A form the player sent on a pretend page.</summary>
public sealed record HtmlForm(string? Action, string? Method, IReadOnlyDictionary<string, string> Fields);
