using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// The admin pages of Widgets (phase W2): the editor of the widgets in each area of the public site, and the history of
// its versions with restore. Open to every signed-in user: the API decides (widgets.read to look, widgets.manage to
// change) and the pages show its answer.
[assembly: ClientModule(Name = "Widgets", Layout = "default", RoutePrefixes = new[] { "widgets" },
    Dependencies = new[] { "WebApi.Modules.Widgets.Client" }, Styles = new[] { "widgets.css" })]

// One entry in the main menu (a Lucide icon); the pages link to each other with a tab bar. i18n/ar.json translates it.
[assembly: MenuLink("widgets", "Widgets", "widgets", Icon = "layout-panel-left", Order = 55)]
