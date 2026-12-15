using System.Net;
using System.Text;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Core.Rendering;

/// <summary>A post a list widget links to: its headline and where its page is (a site path or an https address).</summary>
public sealed record WidgetLink(string Title, string Href);

/// <summary>
/// Turns a widget into the finished HTML fragment Module.Site puts in a page. Every value is HTML-encoded; there is no
/// script, no <c>style</c> attribute and no event handler; a link is a site path (<c>/ar/...</c>) or an https address,
/// anything else is dropped. The classes are <c>mud-widget</c>, <c>mud-widget-{type}</c> and <c>mud-widget-title</c>;
/// <c>data-widget="{type}"</c> marks the box (Site skips its own related list when the page holds
/// <c>data-widget="related"</c>). Null: the widget has nothing to show, so it is left out.
/// </summary>
public static class WidgetHtml
{
    /// <summary>The longest headline or title shown; longer ones are cut with an ellipsis.</summary>
    public const int MaxTitleLength = 200;

    /// <summary>A <c>latest</c>, <c>section</c> or <c>related</c> widget: its heading and a list of links.</summary>
    public static string? Links(Widget widget, string language, IEnumerable<WidgetLink> links)
    {
        var items = new StringBuilder();
        foreach (var link in links)
        {
            if (!IsSafeHref(link.Href)) continue;
            var title = Clean(link.Title);
            if (title.Length == 0) continue;
            items.Append("<li><a href=\"").Append(Encode(link.Href)).Append("\">").Append(Encode(title)).Append("</a></li>");
        }
        if (items.Length == 0) return null;
        return Box(widget, language, $"<ul>{items}</ul>");
    }

    /// <summary>A <c>text</c> widget: its heading and one paragraph for each line of the text.</summary>
    public static string? Text(Widget widget, string language)
    {
        var text = WidgetText.Pick(widget.Options?.Text, language);
        if (text is null) return null;
        var paragraphs = new StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            var clean = Clean(line, max: WidgetSettings.TextMaxLength);
            if (clean.Length > 0) paragraphs.Append("<p>").Append(Encode(clean)).Append("</p>");
        }
        return paragraphs.Length == 0 ? null : Box(widget, language, paragraphs.ToString());
    }

    /// <summary>A site path (<c>/…</c>, never <c>//host</c>) or an https address, with no control character, quote or space.</summary>
    public static bool IsSafeHref(string? href)
    {
        if (string.IsNullOrEmpty(href) || href.Length > 2000) return false;
        if (href.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c is '"' or '\'' or '<' or '>' or '\\')) return false;
        if (href[0] == '/') return href.Length > 1 && href[1] != '/';
        return Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0;
    }

    public static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string Box(Widget widget, string language, string body)
    {
        var heading = widget.TitleFor(language) is { } title && Clean(title) is { Length: > 0 } clean
            ? $"<h2 class=\"mud-widget-title\">{Encode(clean)}</h2>"
            : "";
        return $"<section class=\"mud-widget mud-widget-{widget.Type}\" data-widget=\"{widget.Type}\">{heading}{body}</section>";
    }

    /// <summary>Single line, whitespace collapsed, cut at <paramref name="max"/>.</summary>
    private static string Clean(string? text, int max = MaxTitleLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        var space = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c)) { space = sb.Length > 0; continue; }
            if (space) { sb.Append(' '); space = false; }
            sb.Append(c);
        }
        return sb.Length <= max ? sb.ToString() : sb.ToString(0, max - 1).TrimEnd() + "…";
    }
}
