using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.Core;

/// <summary>The fragments Module.Site puts in a page, as golden strings (the contract's classes, encoding, no script).</summary>
public class WidgetHtmlTests
{
    private static Widget Of(string type, params (string Language, string Title)[] titles) => new()
    {
        Id = "w1", Type = type, Title = titles.ToDictionary(t => t.Language, t => t.Title)
    };

    [Fact]
    public void ALatestListInEnglish()
    {
        var html = WidgetHtml.Links(Of("latest", ("en", "Latest news")), "en",
            [new("First post", "/en/news/first"), new("Second post", "https://example.com/second")]);

        html.ShouldBe("<section class=\"mud-widget mud-widget-latest\" data-widget=\"latest\">"
                      + "<h2 class=\"mud-widget-title\">Latest news</h2>"
                      + "<ul><li><a href=\"/en/news/first\">First post</a></li><li><a href=\"https://example.com/second\">Second post</a></li></ul>"
                      + "</section>");
    }

    [Fact]
    public void ARelatedListInArabic()
    {
        var html = WidgetHtml.Links(Of("related", ("ar", "اقرأ أيضًا"), ("en", "Read also")), "ar",
            [new("عاجل: قرار جديد", "/ar/news/2026/12/15/قرار-جديد")]);

        html.ShouldBe("<section class=\"mud-widget mud-widget-related\" data-widget=\"related\">"
                      + "<h2 class=\"mud-widget-title\">اقرأ أيضًا</h2>"
                      + "<ul><li><a href=\"/ar/news/2026/12/15/قرار-جديد\">عاجل: قرار جديد</a></li></ul>"
                      + "</section>");
    }

    [Fact]
    public void EveryValueIsEncodedAndNothingActive()
    {
        var html = WidgetHtml.Links(Of("latest", ("en", "<script>alert(1)</script> & \"co\"")), "en",
            [new("<img src=x onerror=alert(1)> Tom & 'Jerry'", "/en/a?x=1&y=2")])!;

        html.ShouldBe("<section class=\"mud-widget mud-widget-latest\" data-widget=\"latest\">"
                      + "<h2 class=\"mud-widget-title\">&lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;co&quot;</h2>"
                      + "<ul><li><a href=\"/en/a?x=1&amp;y=2\">&lt;img src=x onerror=alert(1)&gt; Tom &amp; &#39;Jerry&#39;</a></li></ul>"
                      + "</section>");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("<img");
        html.ShouldNotContain(" style=");
    }

    [Theory]
    [InlineData("/ar/news/x", true)]
    [InlineData("https://example.com/a", true)]
    [InlineData("http://example.com/a", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("//evil.example/x", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("/", false)]
    [InlineData("/a b", false)]
    [InlineData("/a\"onclick=\"x", false)]
    [InlineData("/a\nb", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void OnlySitePathsAndHttpsLinksAreKept(string? href, bool safe) => WidgetHtml.IsSafeHref(href).ShouldBe(safe);

    [Fact]
    public void AnUnsafeLinkOrAnEmptyTitleIsDropped_AndNothingLeftMeansNoWidget()
    {
        var kept = WidgetHtml.Links(Of("latest"), "en", [new("Bad", "javascript:alert(1)"), new("   ", "/en/x"), new("Good", "/en/good")]);

        kept.ShouldBe("<section class=\"mud-widget mud-widget-latest\" data-widget=\"latest\"><ul><li><a href=\"/en/good\">Good</a></li></ul></section>");
        WidgetHtml.Links(Of("latest"), "en", [new("Bad", "javascript:alert(1)")]).ShouldBeNull();
        WidgetHtml.Links(Of("latest"), "en", []).ShouldBeNull();
    }

    [Fact]
    public void ATitleIsOneLine_AndALongOneIsCut()
    {
        var html = WidgetHtml.Links(Of("latest"), "en", [new("A  two\nline\ttitle", "/en/x"), new(new string('x', 300), "/en/y")])!;

        html.ShouldContain(">A two line title</a>");
        html.ShouldContain(new string('x', 199) + "…</a>");
    }

    [Fact]
    public void ATextWidgetIsOneParagraphPerLine()
    {
        var widget = Of("text", ("ar", "عن الموقع")) with
        {
            Options = new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "الفقرة الأولى\n\n  الفقرة <الثانية> & الأخيرة  \r\n" } }
        };

        WidgetHtml.Text(widget, "ar").ShouldBe("<section class=\"mud-widget mud-widget-text\" data-widget=\"text\">"
                                                + "<h2 class=\"mud-widget-title\">عن الموقع</h2>"
                                                + "<p>الفقرة الأولى</p><p>الفقرة &lt;الثانية&gt; &amp; الأخيرة</p></section>");
    }

    [Fact]
    public void ATextWidgetWithoutTextOrTitleHasNothingToShow()
    {
        var noText = Of("text", ("ar", "عنوان"));
        var onlyTitle = noText with { Options = new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "  " } } };

        WidgetHtml.Text(noText, "ar").ShouldBeNull();
        WidgetHtml.Text(onlyTitle, "ar").ShouldBeNull();
        WidgetHtml.Text(noText with { Options = new WidgetOptions { Text = new Dictionary<string, string> { ["en"] = "Hello" } } }, "ar")
            .ShouldBe("<section class=\"mud-widget mud-widget-text\" data-widget=\"text\"><h2 class=\"mud-widget-title\">عنوان</h2><p>Hello</p></section>");
    }
}
