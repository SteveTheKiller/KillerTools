using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace KillerTools.Engine.Text;

public static class MarkdownHtml
{
    // Raw HTML is escaped, and links or images keep their target only for absolute http, https and mailto URLs.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables().UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough).Build();

    public static string Convert(string markdown)
    {
        if (markdown.Length > 4096) throw new ArgumentOutOfRangeException(nameof(markdown));
        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (IsAllowed(link.Url)) continue;
            Unwrap(link);
        }
        foreach (var autolink in document.Descendants<AutolinkInline>().ToList())
        {
            var url = autolink.IsEmail ? $"mailto:{autolink.Url}" : autolink.Url;
            if (!IsAllowed(url)) autolink.ReplaceBy(new LiteralInline(autolink.Url ?? string.Empty));
        }
        var html = document.ToHtml(Pipeline);
        if (html.Length > 16_384) throw new InvalidDataException("Output is too large.");
        return html;
    }

    private static bool IsAllowed(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);

    private static void Unwrap(LinkInline link)
    {
        if (link.FirstChild is null)
        {
            link.ReplaceBy(new LiteralInline(link.Url ?? string.Empty));
            return;
        }
        while (link.FirstChild is { } child)
        {
            child.Remove();
            link.InsertBefore(child);
        }
        link.Remove();
    }
}
