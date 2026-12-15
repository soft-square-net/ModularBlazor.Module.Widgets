namespace soft.square.net.WebApi.Modules.Widgets.UseCases;

/// <summary>
/// The module's permissions, named <c>&lt;module&gt;.&lt;action&gt;</c>. Declare every permission the module uses (the
/// manifest lists <see cref="All"/>); activation fails on an undeclared one. Admins grant them per tenant.
/// </summary>
public static class WidgetsPermissions
{
    public const string Read = "widgets.read";
    public const string Manage = "widgets.manage";
    public const string Place = "widgets.place";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "See the widget settings of the public site."),
        new(Manage, "Change the widgets of the public site, see their history and restore an earlier version."),
        new(Place, "Place the widget-area block in a designed post and switch widgets off on a single post. Not included in widgets.manage.")
    ];
}
