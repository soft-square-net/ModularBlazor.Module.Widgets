namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// The closed list of areas a widget can be placed in (W1). An area belongs to one page kind, the part of its name
/// before the first dot: <c>home</c>, <c>section</c>, <c>tag</c> or <c>post</c>. A new area is a code change here, in
/// Module.Site (which draws it) and in the contract.
/// </summary>
public static class WidgetAreas
{
    public const string HomeAfterList = "home.after-list";
    public const string HomeSidebar = "home.sidebar";
    public const string SectionSidebar = "section.sidebar";
    public const string TagSidebar = "tag.sidebar";
    public const string PostSidebar = "post.sidebar";
    public const string PostAfterBody = "post.after-body";

    public const string KindHome = "home";
    public const string KindSection = "section";
    public const string KindTag = "tag";
    public const string KindPost = "post";

    /// <summary>Every area, in the order a page shows them.</summary>
    public static IReadOnlyList<string> All { get; } =
        [HomeAfterList, HomeSidebar, SectionSidebar, TagSidebar, PostSidebar, PostAfterBody];

    public static IReadOnlyList<string> Kinds { get; } = [KindHome, KindSection, KindTag, KindPost];

    public static bool IsKnown(string? area) => area is not null && All.Contains(area, StringComparer.Ordinal);

    public static bool IsKnownKind(string? kind) => kind is not null && Kinds.Contains(kind, StringComparer.Ordinal);

    /// <summary>The page kind of an area (<c>post</c> for <c>post.sidebar</c>).</summary>
    public static string KindOf(string area) => area[..area.IndexOf('.')];

    /// <summary>The areas of a page kind, in page order.</summary>
    public static IEnumerable<string> ForKind(string kind) => All.Where(a => KindOf(a) == kind);
}
