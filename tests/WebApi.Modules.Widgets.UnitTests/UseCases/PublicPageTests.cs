using Ardalis.Specification;
using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Public;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The anonymous public page: which areas a page kind gets, what a failing source drops, and the 404 contract.</summary>
public class PublicPageTests
{
    private readonly IReadRepository<WidgetsPolicy> _reader = Substitute.For<IReadRepository<WidgetsPolicy>>();
    private readonly IReadRepository<PostOverride> _overrides = Substitute.For<IReadRepository<PostOverride>>();
    private readonly IWidgetSource _source = Substitute.For<IWidgetSource>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PublicHandlers Handler(WidgetSettings? saved = null)
    {
        if (saved is not null)
            _reader.FirstOrDefaultAsync(Arg.Any<ISpecification<WidgetsPolicy>>(), Arg.Any<CancellationToken>())
                .Returns(WidgetsPolicy.Create(saved, "user-1", _clock.Now, null));
        return new PublicHandlers(new WidgetsSettingsReader(_reader), _source, _overrides);
    }

    private static Widget Latest(string id, bool enabled = true, int? limit = null, string title = "آخر الأخبار") => new()
    {
        Id = id, Type = WidgetTypes.Latest, Enabled = enabled, Title = new Dictionary<string, string> { ["ar"] = title }, Options = new WidgetOptions { Limit = limit }
    };

    private static WidgetSettings Of(params (string Area, Widget[] Widgets)[] areas) =>
        new() { Areas = areas.ToDictionary(a => a.Area, a => (IReadOnlyList<Widget>)a.Widgets) };

    private void LatestReturns(params WidgetLink[] links) =>
        _source.LatestAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>(links));

    [Fact]
    public async Task AHomePageGetsTheHomeAreasOnlyAndTheStampVersion()
    {
        LatestReturns(new WidgetLink("خبر", "/ar/news/a"));
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [Latest("w1")]), (WidgetAreas.PostSidebar, [Latest("w2")]), (WidgetAreas.TagSidebar, [Latest("w3")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(1);
        result.Value.Areas.Keys.ShouldBe([WidgetAreas.HomeSidebar]);
        var widget = result.Value.Areas[WidgetAreas.HomeSidebar].Single();
        widget.Id.ShouldBe("w1");
        widget.Type.ShouldBe("latest");
        widget.Html.ShouldBe("<section class=\"mud-widget mud-widget-latest\" data-widget=\"latest\"><h2 class=\"mud-widget-title\">آخر الأخبار</h2>"
                             + "<ul><li><a href=\"/ar/news/a\">خبر</a></li></ul></section>");
    }

    [Fact]
    public async Task TheStarterServesATenantThatNeverSaved()
    {
        LatestReturns(new WidgetLink("Post", "/en/p"));
        _source.RelatedAsync("en", "p1", "sec", 5, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([new WidgetLink("Related post", "/en/r")]));

        var result = await Handler().Handle(new GetPublicPageQuery("post", "p1", "sec", "en"), Ct);

        result.Value.Version.ShouldBe(0);
        result.Value.Areas.Keys.ShouldBe([WidgetAreas.PostSidebar, WidgetAreas.PostAfterBody]);
        result.Value.Areas[WidgetAreas.PostAfterBody].Single().Html.ShouldContain("Related post");
        await _source.Received(1).LatestAsync("en", null, 5, "p1", Ct); // the post itself is not listed as the latest
    }

    [Fact]
    public async Task AWidgetWhoseSourceFailsIsDroppedAndTheOthersStay()
    {
        _source.LatestAsync("ar", "politics", Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>(null));          // Content did not answer
        _source.LatestAsync("ar", Arg.Is<string?>(t => t == null), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([new WidgetLink("خبر", "/ar/a")]));
        var section = new Widget { Id = "s1", Type = WidgetTypes.Section, Options = new WidgetOptions { TermId = "politics" } };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [section, Latest("w1")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["w1"]);
    }

    [Fact]
    public async Task AWidgetWhoseSourceThrowsIsDroppedToo()
    {
        _source.LatestAsync(default!, default, default, default, default).ReturnsForAnyArgs<Task<IReadOnlyList<WidgetLink>?>>(_ => throw new InvalidOperationException("boom"));
        var text = new Widget { Id = "t1", Type = WidgetTypes.Text, Options = new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "نص" } } };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [Latest("w1"), text])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["t1"]);
    }

    [Fact]
    public async Task TheWidgetsOfAnAreaKeepTheirOrder_AndADisabledOneIsSkipped()
    {
        LatestReturns(new WidgetLink("خبر", "/ar/a"));
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [Latest("c"), Latest("off", enabled: false), Latest("a"), Latest("b")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["c", "a", "b"]);
    }

    [Fact]
    public async Task TheLimitReachesTheSource_AsConfiguredOrByDefault()
    {
        LatestReturns(new WidgetLink("خبر", "/ar/a"));
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [Latest("a", limit: 3), Latest("b")])));

        await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        await _source.Received(1).LatestAsync("ar", null, 3, null, Ct);
        await _source.Received(1).LatestAsync("ar", null, 5, null, Ct);
    }

    [Fact]
    public async Task NothingConfiguredForThePageKindIs404WithTheContractsPrefix()
    {
        var handler = Handler(Of((WidgetAreas.PostSidebar, [Latest("w1")])));

        var result = await handler.Handle(new GetPublicPageQuery("tag", null, null, "ar"), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
        result.Errors.Single().ShouldStartWith("No widgets: ");
    }

    [Fact]
    public async Task EveryWidgetEmptyIs404TooAndSoIsAnEmptySettings()
    {
        LatestReturns(); // Content answered with no posts
        var empty = await Handler(Of((WidgetAreas.HomeSidebar, [Latest("w1")]))).Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);
        empty.Status.ShouldBe(ResultStatus.NotFound);
        empty.Errors.Single().ShouldStartWith("No widgets: ");

        var none = await Handler(new WidgetSettings()).Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);
        none.Status.ShouldBe(ResultStatus.NotFound);
        none.Errors.Single().ShouldStartWith("No widgets: ");
    }

    [Theory]
    [InlineData(null, "ar")]
    [InlineData("blog", "ar")]
    [InlineData("home", null)]
    [InlineData("home", "arabic!")]
    public async Task AnUnknownKindOrMissingLanguageIsRefused(string? kind, string? lang)
    {
        var result = await Handler().Handle(new GetPublicPageQuery(kind, null, null, lang), Ct);

        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ATextWidgetNeedsNoSource()
    {
        var text = new Widget
        {
            Id = "t1", Type = WidgetTypes.Text, Title = new Dictionary<string, string> { ["ar"] = "عن الموقع" },
            Options = new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "نص" } }
        };
        var handler = Handler(Of((WidgetAreas.HomeAfterList, [text])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeAfterList].Single().Html.ShouldContain("<p>نص</p>");
        await _source.DidNotReceiveWithAnyArgs().LatestAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task AnAreaWithNothingToShowIsLeftOut_WhileAnotherAreaStays()
    {
        _source.LatestAsync("ar", "empty", Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([]));
        _source.LatestAsync("ar", Arg.Is<string?>(t => t == null), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([new WidgetLink("خبر", "/ar/a")]));
        var narrowed = Latest("n1") with { Options = new WidgetOptions { TermId = "empty" } };
        var handler = Handler(Of((WidgetAreas.HomeAfterList, [narrowed]), (WidgetAreas.HomeSidebar, [Latest("w1")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas.Keys.ShouldBe([WidgetAreas.HomeSidebar]);
    }

    private void PostHides(string post, params string[] areasThenWidgets)
    {
        var areas = areasThenWidgets.Where(WidgetAreas.IsKnown).ToList();
        var widgets = areasThenWidgets.Where(a => !WidgetAreas.IsKnown(a)).ToList();
        _overrides.FirstOrDefaultAsync(Arg.Any<ISpecification<PostOverride>>(), Arg.Any<CancellationToken>())
            .Returns(PostOverride.Create(post, new PostChoices(areas, widgets), "user-1", _clock.Now));
    }

    [Fact]
    public async Task AnAreaAPostSwitchedOffIsLeftOutOfItsPage()
    {
        LatestReturns(new WidgetLink("Post", "/en/p"));
        _source.RelatedAsync("en", "p1", "sec", 5, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([new WidgetLink("Related post", "/en/r")]));
        PostHides("p1", WidgetAreas.PostSidebar);

        var result = await Handler().Handle(new GetPublicPageQuery("post", "p1", "sec", "en"), Ct);

        result.Value.Areas.Keys.ShouldBe([WidgetAreas.PostAfterBody]);
    }

    [Fact]
    public async Task AWidgetAPostSwitchedOffIsSkippedAndThePageIs404WhenNothingIsLeft()
    {
        LatestReturns(new WidgetLink("Post", "/en/p"));
        _source.RelatedAsync("en", "p1", null, 5, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<WidgetLink>?>([new WidgetLink("Related post", "/en/r")]));
        PostHides("p1", "latest-post", "related-post");

        var result = await Handler().Handle(new GetPublicPageQuery("post", "p1", null, "en"), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
        result.Errors.Single().ShouldStartWith(PublicHandlers.NoWidgetsPrefix);
    }

    [Fact]
    public async Task APostsChoiceIsNotEvenReadForOtherPageKinds()
    {
        LatestReturns(new WidgetLink("Post", "/en/p"));
        PostHides("p1", WidgetAreas.PostSidebar);

        var home = await Handler().Handle(new GetPublicPageQuery("home", null, null, "en"), Ct);

        home.Value.Areas.Keys.ShouldBe([WidgetAreas.HomeSidebar]);
        await _overrides.DidNotReceiveWithAnyArgs().FirstOrDefaultAsync(default!, default);
    }

    [Fact]
    public async Task AnOverrideThatCannotBeReadShowsTheWidgets()
    {
        LatestReturns(new WidgetLink("Post", "/en/p"));
        _overrides.FirstOrDefaultAsync(Arg.Any<ISpecification<PostOverride>>(), Arg.Any<CancellationToken>())
            .Returns<PostOverride?>(_ => throw new InvalidOperationException("database is down"));

        var result = await Handler().Handle(new GetPublicPageQuery("post", "p1", null, "en"), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Areas.Keys.ShouldContain(WidgetAreas.PostSidebar);
    }

    [Fact]
    public async Task ATournamentWidgetAsksTheModuleForItsKindTournamentTeamAndLimit()
    {
        _source.TournamentAsync(default!, default!, default, default, default, default).ReturnsForAnyArgs(Task.FromResult<string?>("<table></table>"));
        var standings = new Widget { Id = "s1", Type = WidgetTypes.Standings, Options = new WidgetOptions { TournamentId = 3, Limit = 4 } };
        var next = new Widget { Id = "n1", Type = WidgetTypes.NextMatches, Options = new WidgetOptions { TournamentId = 3, TeamId = 7 } };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [standings, next])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["s1", "n1"]);
        await _source.Received(1).TournamentAsync("standings", "ar", 3, null, 4, Ct);
        await _source.Received(1).TournamentAsync("next", "ar", 3, 7, 5, Ct);
    }

    [Fact]
    public async Task ATournamentWidgetWithNothingToShowIsDroppedAndTheOthersStay()
    {
        _source.TournamentAsync(default!, default!, default, default, default, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
        LatestReturns(new WidgetLink("خبر", "/ar/a"));
        var standings = new Widget { Id = "s1", Type = WidgetTypes.Standings, Options = new WidgetOptions { TournamentId = 3 } };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [standings, Latest("w1")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["w1"]);
    }

    [Fact]
    public async Task APropertyWidgetAsksTheModuleForItsKindFilterBaseAndLimit()
    {
        _source.PropertiesAsync(default!, default!, default!, default, default, default, default, default).ReturnsForAnyArgs(Task.FromResult<string?>("<ul></ul>"));
        var featured = new Widget { Id = "f1", Type = WidgetTypes.FeaturedProperties, Options = new WidgetOptions { Purpose = "rent", City = "Cairo", PropertyType = "Residential", Base = "/ar/real", Limit = 20 } };
        var latest = new Widget { Id = "l1", Type = WidgetTypes.LatestProperties };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [featured, latest])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["f1", "l1"]);
        await _source.Received(1).PropertiesAsync("featured", "ar", "/ar/real", "rent", "Cairo", "Residential", 12, Ct); // never more than 12 cards
        await _source.Received(1).PropertiesAsync("latest", "ar", "/ar/properties", null, null, null, 5, Ct);
    }

    [Fact]
    public async Task APropertyWidgetWithNothingToShowIsDroppedAndTheOthersStay()
    {
        _source.PropertiesAsync(default!, default!, default!, default, default, default, default, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
        LatestReturns(new WidgetLink("خبر", "/ar/a"));
        var featured = new Widget { Id = "f1", Type = WidgetTypes.FeaturedProperties };
        var handler = Handler(Of((WidgetAreas.HomeSidebar, [featured, Latest("w1")])));

        var result = await handler.Handle(new GetPublicPageQuery("home", null, null, "ar"), Ct);

        result.Value.Areas[WidgetAreas.HomeSidebar].Select(w => w.Id).ShouldBe(["w1"]);
    }
}
