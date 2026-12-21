namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// The closed list of widget types (W1): <c>latest</c> (newest posts, all or of one section term), <c>section</c> (the
/// newest of a section term), <c>related</c> (posts related to the page's post) <c>text</c> (plain text per language) and <c>slider</c> (the newest posts as a slideshow).
/// </summary>
public static class WidgetTypes
{
    public const string Latest = "latest";
    public const string Section = "section";
    public const string Related = "related";
    public const string Text = "text";
    /// <summary>A slideshow of the newest posts (all or of one section term): heading, summary, lead image and link each.</summary>
    public const string Slider = "slider";

    public static IReadOnlyList<string> All { get; } = [Latest, Section, Related, Text, Slider];

    public static bool IsKnown(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
}
