using soft.square.net.ModularBlazor.Abstractions;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Phase W1 ships the server side only: this module has no pages and no menu entry yet (the admin pages are phase W2),
// so it is not listed in the navigation. Open to every signed-in user: what each one may do is decided by the API
// (widgets.* permissions in the user's tenant).
[assembly: ClientModule(Name = "Widgets", Layout = "default", RoutePrefixes = new[] { "widgets" },
    Dependencies = new[] { "WebApi.Modules.Widgets.Client" }, Styles = new[] { "widgets.css" })]
