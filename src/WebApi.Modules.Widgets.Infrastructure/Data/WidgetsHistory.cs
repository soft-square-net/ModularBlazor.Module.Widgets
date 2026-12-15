using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data;

/// <summary><see cref="IWidgetsHistory"/> over <c>policy_versions</c>; a list reads only the summary columns.</summary>
public sealed class WidgetsHistory(WidgetsDbContext db) : IWidgetsHistory
{
    public async Task<WidgetsVersionPage> ListAsync(int page, int pageSize, CancellationToken ct)
    {
        var versions = db.PolicyVersions.AsNoTracking();
        var total = await versions.CountAsync(ct);
        var items = await versions.OrderByDescending(v => v.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(v => new WidgetsVersionSummary(v.Number, v.SavedBy, v.SavedAt, v.Comment))
            .ToListAsync(ct);
        return new WidgetsVersionPage(items, page, pageSize, total);
    }

    public async Task<WidgetsSettingsDto?> GetAsync(int version, CancellationToken ct)
    {
        var found = await db.PolicyVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Number == version, ct);
        return found is null ? null : WidgetsSettingsDto.Of(found.Number, found.Read(), found.SavedAt, found.SavedBy);
    }
}
