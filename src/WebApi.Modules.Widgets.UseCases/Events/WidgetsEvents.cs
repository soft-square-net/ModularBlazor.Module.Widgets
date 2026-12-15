namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Events;

/// <summary>
/// <c>widgets.changed.v1</c>: a tenant's widgets were saved (or an earlier version restored), or one post's overrides changed
/// (then <c>PostPublicId</c> names the post and <c>Version</c> is the settings version). Module.Site renews its cache
/// stamp for the tenant. Sent through the outbox once the save commits.
/// </summary>
public static class WidgetsEventTypes
{
    public const string Changed = "widgets.changed.v1";

    public const string Subject = "widgets:settings";
}

/// <summary>The data of <see cref="WidgetsEventTypes.Changed"/>.</summary>
public sealed record WidgetsChanged(string Tenant, int Version, string? PostPublicId = null);
