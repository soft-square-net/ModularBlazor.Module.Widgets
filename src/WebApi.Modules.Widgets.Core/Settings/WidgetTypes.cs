namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// The closed list of widget types (W1): <c>latest</c> (newest posts, all or of one section term), <c>section</c> (the
/// newest of a section term), <c>related</c> (posts related to the page's post) <c>text</c> (plain text per language) <c>slider</c> (the newest posts as a slideshow), the tournament types <c>standings</c> and <c>next-matches</c>, and the property types <c>featured-properties</c> and <c>latest-properties</c>.
/// </summary>
public static class WidgetTypes
{
    public const string Latest = "latest";
    public const string Section = "section";
    public const string Related = "related";
    public const string Text = "text";
    /// <summary>A slideshow of the newest posts (all or of one section term): heading, summary, lead image and link each.</summary>
    public const string Slider = "slider";

    /// <summary>The top rows of a published tournament's table (Module.Tournament); needs the tournament's id.</summary>
    public const string Standings = "standings";
    /// <summary>The next matches of a published tournament, or of one team in it (Module.Tournament).</summary>
    public const string NextMatches = "next-matches";

    /// <summary>Promoted property listings of Module.RealEstate (cards of the listings on the market that are featured).</summary>
    public const string FeaturedProperties = "featured-properties";
    /// <summary>The newest property listings on the market of Module.RealEstate.</summary>
    public const string LatestProperties = "latest-properties";

    public static IReadOnlyList<string> All { get; } = [Latest, Section, Related, Text, Slider, Standings, NextMatches, FeaturedProperties, LatestProperties];

    /// <summary>The types that show a Module.RealEstate fragment.</summary>
    public static bool IsProperty(string? type) => type is FeaturedProperties or LatestProperties;

    /// <summary>The types that show a Module.Tournament fragment.</summary>
    public static bool IsTournament(string? type) => type is Standings or NextMatches;

    public static bool IsKnown(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
}
