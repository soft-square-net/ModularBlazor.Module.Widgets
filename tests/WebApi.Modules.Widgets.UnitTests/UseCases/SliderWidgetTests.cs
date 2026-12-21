using Ardalis.Specification;
using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Public;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The <c>slider</c> widget: its options, the HTML MudTail turns into a slideshow, and what a failing source does.</summary>
public class SliderWidgetTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Widget Slider(WidgetOptions? options = null, string title = "أهم الأخبار") => new()
    {
        Id = "s1", Type = WidgetTypes.Slider, Title = new Dictionary<string, string> { ["ar"] = title }, Options = options ?? new WidgetOptions()
    };

    private static WidgetSettings In(string area, Widget widget) =>
        new() { Areas = new Dictionary<string, IReadOnlyList<Widget>> { [area] = [widget] } };

    [Fact]
    public void ASliderIsValidInAnyAreaWithDefaults() =>
        In(WidgetAreas.HomeAfterList, Slider()).Validate().ShouldBeEmpty();

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public void TheTimeBetweenSlidesIsZeroToSixty(int hold) =>
        In(WidgetAreas.HomeAfterList, Slider(new WidgetOptions { Hold = hold })).Validate().ShouldHaveSingleItem().ShouldContain("seconds");

    [Fact]
    public void TheDirectionIsAutoLtrOrRtl()
    {
        In(WidgetAreas.HomeAfterList, Slider(new WidgetOptions { Direction = "rtl", Hold = 0 })).Validate().ShouldBeEmpty();
        In(WidgetAreas.HomeAfterList, Slider(new WidgetOptions { Direction = "sideways" })).Validate().ShouldHaveSingleItem().ShouldContain("direction");
    }

    [Fact]
    public void OnlyASliderHasHoldOrDirection()
    {
        var latest = new Widget { Id = "l1", Type = WidgetTypes.Latest, Options = new WidgetOptions { Hold = 5 } };
        In(WidgetAreas.HomeSidebar, latest).Validate().ShouldHaveSingleItem().ShouldContain("only a slider");
    }

    [Fact]
    public void ASliderTakesNoText()
    {
        var withText = Slider(new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "x" } });
        In(WidgetAreas.HomeSidebar, withText).Validate().ShouldHaveSingleItem().ShouldContain("no text");
    }

    [Fact]
    public void TheHtmlIsAListMarkedForThePageSliderBehaviourWithNoScriptOrStyle()
    {
        var html = WidgetHtml.Slider(Slider(new WidgetOptions { Hold = 8, Direction = "rtl" }), "ar", [
            new WidgetSlide("خبر <أول>", "/ar/news/a", "ملخص & تفاصيل", "https://cdn.example.com/a.jpg", "صورة"),
            new WidgetSlide("خبر ثان", "/ar/news/b"),
            new WidgetSlide("Bad link", "javascript:alert(1)"),
        ])!;

        html.ShouldStartWith("<section class=\"mud-widget mud-widget-slider\" data-widget=\"slider\" data-mud=\"page-slider\" data-hold=\"8\" data-direction=\"rtl\"");
        html.ShouldContain("<ol class=\"mud-anim-fallback\"");
        html.ShouldContain("<h3>خبر &lt;أول&gt;</h3>");
        html.ShouldContain("<p>ملخص &amp; تفاصيل</p>");
        html.ShouldContain("<a href=\"/ar/news/a\">");
        html.ShouldContain("<img src=\"https://cdn.example.com/a.jpg\" alt=\"صورة\" loading=\"eager\"");
        html.ShouldContain("خبر ثان");
        html.ShouldNotContain("javascript:");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("style=");
        html.Split("<li>").Length.ShouldBe(3); // two good slides
    }

    [Fact]
    public void WithoutSafeSlidesThereIsNothingToShow() =>
        WidgetHtml.Slider(Slider(), "ar", [new WidgetSlide("x", "//evil.example.com/")]).ShouldBeNull();

    [Fact]
    public void TheDefaultsAreSixSecondsAndAutoDirection()
    {
        var html = WidgetHtml.Slider(Slider(), "ar", [new WidgetSlide("خبر", "/ar/a")])!;
        html.ShouldContain("data-hold=\"6\" data-direction=\"auto\"");
    }

    [Fact]
    public async Task ThePublicPageFillsTheSliderFromTheSourceAndDropsItWhenTheSourceFails()
    {
        var reader = Substitute.For<IReadRepository<WidgetsPolicy>>();
        var overrides = Substitute.For<IReadRepository<PostOverride>>();
        var source = Substitute.For<IWidgetSource>();
        reader.FirstOrDefaultAsync(Arg.Any<ISpecification<WidgetsPolicy>>(), Arg.Any<CancellationToken>())
            .Returns(WidgetsPolicy.Create(In(WidgetAreas.HomeAfterList, Slider(new WidgetOptions { Limit = 3, TermId = "politics" })), "user-1", DateTimeOffset.UtcNow, null));
        var handler = new PublicHandlers(new WidgetsSettingsReader(reader), source, overrides);

        source.LatestSlidesAsync("ar", "politics", 3, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetSlide>?>([new WidgetSlide("خبر", "/ar/a", "ملخص")]));
        var ok = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);
        ok.Value.Areas[WidgetAreas.HomeAfterList].Single().Html.ShouldContain("data-mud=\"page-slider\"");

        source.LatestSlidesAsync("ar", "politics", 3, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetSlide>?>(null));
        var failed = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);
        failed.IsSuccess.ShouldBeFalse(); // the only widget had nothing to show: the "No widgets" answer, not an error
    }
}
