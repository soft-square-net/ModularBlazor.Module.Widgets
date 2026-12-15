namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Events;

/// <summary>
/// <c>widgets.changed.v1</c>: a tenant's widgets were saved (or an earlier version restored). Module.Site renews its cache
/// stamp for the tenant. Sent through the outbox once the save commits.
/// </summary>
public static class WidgetsEventTypes
{
    public const string Changed = "widgets.changed.v1";

    public const string Subject = "widgets:settings";
}

/// <summary>The data of <see cref="WidgetsEventTypes.Changed"/>.</summary>
public sealed record WidgetsChanged(string Tenant, int Version);
