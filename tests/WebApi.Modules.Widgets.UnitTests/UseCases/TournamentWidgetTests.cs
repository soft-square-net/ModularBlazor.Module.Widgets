using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The tournament widget types: their options are checked, and their fragment goes into the widget's box.</summary>
public class TournamentWidgetTests
{
    private static WidgetSettings In(params Widget[] widgets) =>
        new() { Areas = new Dictionary<string, IReadOnlyList<Widget>> { [WidgetAreas.HomeSidebar] = widgets } };

    private static Widget Tw(string type, WidgetOptions? options = null, string id = "t1") =>
        new() { Id = id, Type = type, Options = options ?? new WidgetOptions { TournamentId = 3 } };

    [Theory]
    [InlineData("standings")]
    [InlineData("next-matches")]
    public void A_tournament_widget_with_its_tournament_is_valid(string type) =>
        In(Tw(type, new WidgetOptions { TournamentId = 3, TeamId = 7, Limit = 8 })).Validate().ShouldBeEmpty();

    [Theory]
    [InlineData("standings")]
    [InlineData("next-matches")]
    public void A_tournament_widget_needs_the_tournament(string type) =>
        In(Tw(type, new WidgetOptions())).Validate().Single().ShouldContain("needs the tournament");

    [Fact]
    public void A_tournament_widget_takes_no_section_term_and_a_positive_team()
    {
        In(Tw("standings", new WidgetOptions { TournamentId = 3, TermId = "x" })).Validate().Single().ShouldContain("no section term");
        In(Tw("standings", new WidgetOptions { TournamentId = 3, TeamId = 0 })).Validate().Single().ShouldContain("positive");
    }

    [Fact]
    public void Other_types_have_no_tournament_or_team()
    {
        var latest = new Widget { Id = "l1", Type = WidgetTypes.Latest, Options = new WidgetOptions { TournamentId = 3 } };

        In(latest).Validate().Single().ShouldContain("only a tournament widget");
    }

    [Fact]
    public void The_limit_still_applies()
    {
        In(Tw("next-matches", new WidgetOptions { TournamentId = 3, Limit = 99 })).Validate().Single().ShouldContain("limit");
    }

    [Fact]
    public void The_fragment_goes_into_the_widgets_box_with_its_heading()
    {
        var widget = Tw("standings") with { Title = new Dictionary<string, string> { ["ar"] = "الترتيب" } };

        var html = WidgetHtml.Tournament(widget, "ar", "<table></table>")!;

        html.ShouldStartWith("<section class=\"mud-widget mud-widget-standings\" data-widget=\"standings\"><h2 class=\"mud-widget-title\">الترتيب</h2>");
        html.ShouldContain("<table></table>");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<p onclick=\"x()\">")]
    [InlineData("<a href=\"javascript:x()\">")]
    public void An_empty_or_unsafe_fragment_is_not_used(string? fragment) =>
        WidgetHtml.Tournament(Tw("standings"), "ar", fragment).ShouldBeNull();

    [Fact]
    public void A_too_long_fragment_is_not_used() =>
        WidgetHtml.Tournament(Tw("standings"), "ar", new string('a', WidgetHtml.MaxFragment + 1)).ShouldBeNull();
}
