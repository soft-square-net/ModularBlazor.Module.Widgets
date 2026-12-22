namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// The closed list of widget types (W1): <c>latest</c> (newest posts, all or of one section term), <c>section</c> (the
/// newest of a section term), <c>related</c> (posts related to the page's post) <c>text</c> (plain text per language) <c>slider</c> (the newest posts as a slideshow), and the tournament types <c>standings</c> and <c>next-matches</c>.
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

    public static IReadOnlyList<string> All { get; } = [Latest, Section, Related, Text, Slider, Standings, NextMatches];

    /// <summary>The types that show a Module.Tournament fragment.</summary>
    public static bool IsTournament(string? type) => type is Standings or NextMatches;

    public static bool IsKnown(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
}
