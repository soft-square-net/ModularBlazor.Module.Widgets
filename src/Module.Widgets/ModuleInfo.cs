using soft.square.net.ModularBlazor.Abstractions;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (widgets.* permissions in the user's
// tenant), and the page shows its answer. The API is tenant-bound, so sign in to a tenant to use it.
[assembly: ClientModule(Name = "Widgets", Layout = "default", RoutePrefixes = new[] { "widgets" },
    Dependencies = new[] { "WebApi.Modules.Widgets.Client" }, Styles = new[] { "widgets.css" },
    NavTitle = "Widgets", NavHref = "widgets", NavOrder = 50)]
