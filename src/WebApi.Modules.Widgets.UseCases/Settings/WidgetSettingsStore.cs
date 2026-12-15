using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

/// <summary>
/// A settings version as the API shows it. <see cref="Version"/> 0 is the starter: never saved, no author or date.
/// <see cref="Areas"/> maps an area to its ordered widgets.
/// </summary>
public sealed record WidgetsSettingsDto(int Version, IReadOnlyDictionary<string, IReadOnlyList<Widget>> Areas, DateTimeOffset? UpdatedAt, string? UpdatedBy)
{
    public static WidgetsSettingsDto Of(int version, WidgetSettings settings, DateTimeOffset? at, string? by) =>
        new(version, settings.Areas, at, by);
}

public sealed record WidgetsVersionSummary(int Version, string SavedBy, DateTimeOffset SavedAt, string? Comment);

public sealed record WidgetsVersionPage(IReadOnlyList<WidgetsVersionSummary> Items, int Page, int PageSize, int Total);

/// <summary>The settings history, read without loading the aggregate (Infrastructure).</summary>
public interface IWidgetsHistory
{
    Task<WidgetsVersionPage> ListAsync(int page, int pageSize, CancellationToken ct);
    Task<WidgetsSettingsDto?> GetAsync(int version, CancellationToken ct);
}

/// <summary>The tenant's current settings; the starter (version 0) until the first save.</summary>
public sealed class WidgetsSettingsReader(IReadRepository<WidgetsPolicy> policies)
{
    public async Task<WidgetsSettingsDto> CurrentAsync(CancellationToken ct)
    {
        var policy = await policies.FirstOrDefaultAsync(new CurrentWidgetsPolicySpec(), ct);
        return policy is null
            ? WidgetsSettingsDto.Of(0, WidgetSettings.Starter(), null, null)
            : WidgetsSettingsDto.Of(policy.Version, policy.Read(), policy.UpdatedAt, policy.UpdatedBy);
    }
}
