using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.Core;

/// <summary>The rules of the settings document: the closed lists of areas and types, limits, and text.</summary>
public class WidgetSettingsTests
{
    private static Widget Latest(string id = "w1", int? limit = 5, string? term = null) => new()
    {
        Id = id, Type = WidgetTypes.Latest, Options = new WidgetOptions { Limit = limit, TermId = term }
    };

    private static WidgetSettings In(string area, params Widget[] widgets) =>
        new() { Areas = new Dictionary<string, IReadOnlyList<Widget>> { [area] = widgets } };

    [Fact]
    public void TheStarterIsValidAndHasTheDecidedWidgets()
    {
        var starter = WidgetSettings.Starter();

        starter.Validate().ShouldBeEmpty();
        starter.Areas.Keys.ShouldBe([WidgetAreas.HomeSidebar, WidgetAreas.PostSidebar, WidgetAreas.PostAfterBody], ignoreOrder: true);
        starter.Areas[WidgetAreas.PostAfterBody].Single().Type.ShouldBe(WidgetTypes.Related);
        starter.Areas[WidgetAreas.HomeSidebar].Single().Type.ShouldBe(WidgetTypes.Latest);
        starter.Areas[WidgetAreas.PostSidebar].Single().Type.ShouldBe(WidgetTypes.Latest);
        starter.Areas[WidgetAreas.PostAfterBody].Single().Title["ar"].ShouldBe("اقرأ أيضًا");
    }

    [Fact]
    public void TheAreasAreAClosedListOfSixWithTheirPageKind()
    {
        WidgetAreas.All.ShouldBe(["home.after-list", "home.sidebar", "section.sidebar", "tag.sidebar", "post.sidebar", "post.after-body"]);
        WidgetAreas.KindOf("post.after-body").ShouldBe("post");
        WidgetAreas.ForKind("home").ShouldBe(["home.after-list", "home.sidebar"]);
        WidgetAreas.ForKind("tag").ShouldBe(["tag.sidebar"]);
        WidgetAreas.IsKnown("home.footer").ShouldBeFalse();
        WidgetTypes.All.ShouldBe(["latest", "section", "related", "text", "slider", "standings", "next-matches", "featured-properties", "latest-properties"]);
    }

    [Fact]
    public void AnUnknownAreaIsRefused()
    {
        var problems = In("home.footer", Latest()).Validate();

        problems.Single().ShouldContain("Unknown area 'home.footer'");
    }

    [Fact]
    public void AnUnknownTypeIsRefused()
    {
        var widget = Latest() with { Type = "carousel" };

        In(WidgetAreas.HomeSidebar, widget).Validate().Single().ShouldContain("unknown type 'carousel'");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void TheLimitIsOneToTwenty(int limit, bool valid) =>
        In(WidgetAreas.HomeSidebar, Latest(limit: limit)).Validate().Count.ShouldBe(valid ? 0 : 1);

    [Fact]
    public void ASectionWidgetNeedsItsTerm()
    {
        var widget = new Widget { Id = "s1", Type = WidgetTypes.Section, Options = new WidgetOptions { Limit = 3 } };

        In(WidgetAreas.HomeSidebar, widget).Validate().Single().ShouldContain("needs the section term");
        In(WidgetAreas.HomeSidebar, widget with { Options = new WidgetOptions { TermId = "politics", Limit = 3 } }).Validate().ShouldBeEmpty();
    }

    [Fact]
    public void ARelatedListBelongsInAPostArea()
    {
        var related = new Widget { Id = "r1", Type = WidgetTypes.Related };

        In(WidgetAreas.PostSidebar, related).Validate().ShouldBeEmpty();
        In(WidgetAreas.PostAfterBody, related).Validate().ShouldBeEmpty();
        In(WidgetAreas.HomeSidebar, related).Validate().Single().ShouldContain("post area");
    }

    [Fact]
    public void ATextWidgetNeedsPlainTextInSomeLanguage()
    {
        var empty = new Widget { Id = "t1", Type = WidgetTypes.Text };
        var arabic = empty with { Options = new WidgetOptions { Text = new Dictionary<string, string> { ["ar"] = "نص عربي\nسطر ثان" } } };
        var markup = empty with { Options = new WidgetOptions { Text = new Dictionary<string, string> { ["en"] = "<b>bold</b>" } } };
        var tooLong = empty with { Options = new WidgetOptions { Text = new Dictionary<string, string> { ["en"] = new string('x', 1001) } } };

        In(WidgetAreas.HomeSidebar, empty).Validate().Single().ShouldContain("needs its text");
        In(WidgetAreas.HomeSidebar, arabic).Validate().ShouldBeEmpty();
        In(WidgetAreas.HomeSidebar, markup).Validate().Single().ShouldContain("plain text");
        In(WidgetAreas.HomeSidebar, tooLong).Validate().Single().ShouldContain("at most 1000");
    }

    [Fact]
    public void ATitleIsOneShortLineWithALanguageCode()
    {
        var bad = Latest() with { Title = new Dictionary<string, string> { ["arabic!"] = "x", ["en"] = new string('x', 101), ["fr"] = "a\nb" } };

        var problems = In(WidgetAreas.HomeSidebar, bad).Validate();

        problems.Count.ShouldBe(3);
        problems.ShouldContain(p => p.Contains("not a language code"));
        problems.ShouldContain(p => p.Contains("at most 100"));
        problems.ShouldContain(p => p.Contains("line break"));
    }

    [Fact]
    public void IdsAreUniqueAcrossTheWholeSettingsAndPlain()
    {
        var settings = new WidgetSettings
        {
            Areas = new Dictionary<string, IReadOnlyList<Widget>>
            {
                [WidgetAreas.HomeSidebar] = [Latest("a")],
                [WidgetAreas.PostSidebar] = [Latest("a"), Latest("bad id!")]
            }
        };

        var problems = settings.Validate();

        problems.ShouldContain(p => p.Contains("'a' is used twice"));
        problems.ShouldContain(p => p.Contains("a widget id is letters"));
    }

    [Fact]
    public void AnAreaHoldsAtMostTwentyWidgets()
    {
        var widgets = Enumerable.Range(1, 21).Select(i => Latest($"w{i}")).ToArray();

        In(WidgetAreas.HomeSidebar, widgets).Validate().Single().ShouldContain("more than 20");
    }

    [Fact]
    public void ATextWidgetTakesNoLimit_AndAListTakesNoText()
    {
        var text = new Widget { Id = "t", Type = WidgetTypes.Text, Options = new WidgetOptions { Limit = 3, Text = new Dictionary<string, string> { ["ar"] = "x" } } };
        var list = Latest() with { Options = new WidgetOptions { Limit = 3, Text = new Dictionary<string, string> { ["ar"] = "x" } } };

        In(WidgetAreas.HomeSidebar, text).Validate().Single().ShouldContain("only text");
        In(WidgetAreas.HomeSidebar, list).Validate().Single().ShouldContain("has no text");
    }

    [Theory]
    [InlineData("ar", "العنوان")]
    [InlineData("ar-EG", "العنوان")]   // the base language
    [InlineData("AR", "العنوان")]       // case does not matter
    [InlineData("en", "Title")]
    [InlineData("fr", "العنوان")]       // none for it: the first by language code ("ar" before "en"), so the widget still shows
    public void ATitleIsPickedForTheLanguage(string language, string expected)
    {
        var widget = Latest() with { Title = new Dictionary<string, string> { ["ar"] = "العنوان", ["en"] = "Title" } };

        widget.TitleFor(language).ShouldBe(expected);
    }

    [Fact]
    public void TheDocumentRoundTripsThroughItsJson()
    {
        var settings = WidgetSettings.Starter();

        var json = WidgetSettingsJson.Write(settings);
        var back = WidgetSettingsJson.Read(json);

        json.ShouldContain("\"areas\"");
        json.ShouldContain("اقرأ أيضًا"); // stored as is, not \uXXXX
        WidgetSettingsJson.Write(back).ShouldBe(json);
        back.Areas[WidgetAreas.PostAfterBody].Single().Options.Limit.ShouldBe(5);
    }
}
