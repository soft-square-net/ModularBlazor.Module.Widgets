using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The property widget types (Module.RealEstate): their options are checked, and their fragment goes into the widget's box.</summary>
public class PropertyWidgetTests
{
    private static WidgetSettings In(params Widget[] widgets) =>
        new() { Areas = new Dictionary<string, IReadOnlyList<Widget>> { [WidgetAreas.HomeSidebar] = widgets } };

    private static Widget Pw(string type, WidgetOptions? options = null, string id = "p1") =>
        new() { Id = id, Type = type, Options = options };

    [Theory]
    [InlineData("featured-properties")]
    [InlineData("latest-properties")]
    public void A_property_widget_is_valid_with_no_options_or_with_checked_ones(string type)
    {
        In(Pw(type)).Validate().ShouldBeEmpty();
        In(Pw(type, new WidgetOptions { Purpose = "rent", City = "القاهرة", PropertyType = "Residential", Base = "/ar/properties", Limit = 6 })).Validate().ShouldBeEmpty();
    }

    [Fact]
    public void The_purpose_is_sale_or_rent() =>
        In(Pw("latest-properties", new WidgetOptions { Purpose = "lease" })).Validate().Single().ShouldContain("sale or rent");

    [Theory]
    [InlineData("//evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("/a\"b")]
    [InlineData("/a b")]
    [InlineData("properties")]
    public void The_base_is_only_ever_an_address_of_the_site(string folder) =>
        In(Pw("latest-properties", new WidgetOptions { Base = folder })).Validate().Single().ShouldContain("address of the site");

    [Fact]
    public void Text_options_are_plain_and_short()
    {
        In(Pw("latest-properties", new WidgetOptions { City = "<b>x</b>" })).Validate().Single().ShouldContain("plain text");
        In(Pw("latest-properties", new WidgetOptions { PropertyType = new string('a', 101) })).Validate().Single().ShouldContain("plain text");
    }

    [Fact]
    public void A_property_widget_takes_no_section_term_and_other_types_no_property_options()
    {
        In(Pw("featured-properties", new WidgetOptions { TermId = "x" })).Validate().Single().ShouldContain("no section term");
        var latest = new Widget { Id = "l1", Type = WidgetTypes.Latest, Options = new WidgetOptions { City = "Cairo" } };
        In(latest).Validate().Single().ShouldContain("only a property widget");
    }

    [Fact]
    public void The_limit_still_applies() =>
        In(Pw("featured-properties", new WidgetOptions { Limit = 99 })).Validate().Single().ShouldContain("limit");

    [Fact]
    public void The_cards_go_into_the_widgets_box_with_its_heading()
    {
        var widget = Pw("featured-properties") with { Title = new Dictionary<string, string> { ["ar"] = "عقارات مميزة" } };

        var html = WidgetHtml.Fragment(widget, "ar", "<ul class=\"re-list\"><li><a href=\"/ar/properties/1\">شقة</a></li></ul>")!;

        html.ShouldStartWith("<section class=\"mud-widget mud-widget-featured-properties\" data-widget=\"featured-properties\"><h2 class=\"mud-widget-title\">عقارات مميزة</h2>");
        html.ShouldContain("/ar/properties/1");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=\"x()\">")]
    public void An_empty_or_unsafe_fragment_is_not_used(string? fragment) =>
        WidgetHtml.Fragment(Pw("latest-properties"), "ar", fragment).ShouldBeNull();
}
