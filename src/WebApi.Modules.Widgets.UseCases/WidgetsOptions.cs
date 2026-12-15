namespace soft.square.net.WebApi.Modules.Widgets.UseCases;

/// <summary>Module settings (section <c>Widgets</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class WidgetsOptions
{
    /// <summary>The largest page the history returns.</summary>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>
    /// The gateway's address (like <c>Site:ApiBaseUrl</c>): the public page reads Content's lists and Module.Seo's related
    /// posts through it, with the tenant in <c>X-Tenant</c>. Empty: no list widget can be filled (text widgets still show).
    /// </summary>
    public string ApiBaseUrl { get; set; } = "";

    /// <summary>How long one call to Content or Seo may take, in seconds, before its widget is left out.</summary>
    public int RequestTimeoutSeconds { get; set; } = 5;
}
