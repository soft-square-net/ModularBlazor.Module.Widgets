namespace soft.square.net.WebApi.Modules.Widgets.UseCases;

/// <summary>Module settings (section <c>Widgets</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class WidgetsOptions
{
    /// <summary>The largest page a list or search returns.</summary>
    public int MaxPageSize { get; set; } = 100;
}
