namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// The closed list of widget types (W1): <c>latest</c> (newest posts, all or of one section term), <c>section</c> (the
/// newest of a section term), <c>related</c> (posts related to the page's post) and <c>text</c> (plain text per language).
/// </summary>
public static class WidgetTypes
{
    public const string Latest = "latest";
    public const string Section = "section";
    public const string Related = "related";
    public const string Text = "text";

    public static IReadOnlyList<string> All { get; } = [Latest, Section, Related, Text];

    public static bool IsKnown(string? type) => type is not null && All.Contains(type, StringComparer.Ordinal);
}
