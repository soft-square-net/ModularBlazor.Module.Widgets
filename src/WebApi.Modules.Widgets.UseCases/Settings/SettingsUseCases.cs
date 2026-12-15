using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Events;

namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

public sealed record GetWidgetsSettingsQuery : IQuery<Result<WidgetsSettingsDto>>;

public sealed record ListWidgetsHistoryQuery(int Page, int PageSize) : IQuery<Result<WidgetsVersionPage>>;

public sealed record GetWidgetsVersionQuery(int Version) : IQuery<Result<WidgetsSettingsDto>>;

/// <summary>
/// Save the widgets as their next version. <paramref name="BasedOn"/> is the version the editor opened (0 for the
/// starter); when someone saved since, it is refused (409) so it cannot undo their change.
/// </summary>
public sealed record SaveWidgetsSettingsCommand(int BasedOn, WidgetSettings Settings, string? Comment) : ICommand<Result<WidgetsSettingsDto>>;

/// <summary>Save an earlier version again, as the newest one (the history only grows).</summary>
public sealed record RestoreWidgetsVersionCommand(int Version) : ICommand<Result<WidgetsSettingsDto>>;

public sealed class SettingsQueryHandlers(WidgetsSettingsReader reader, IWidgetsHistory history, IOptions<WidgetsOptions> options) :
    IQueryHandler<GetWidgetsSettingsQuery, Result<WidgetsSettingsDto>>,
    IQueryHandler<ListWidgetsHistoryQuery, Result<WidgetsVersionPage>>,
    IQueryHandler<GetWidgetsVersionQuery, Result<WidgetsSettingsDto>>
{
    public async ValueTask<Result<WidgetsSettingsDto>> Handle(GetWidgetsSettingsQuery query, CancellationToken ct) =>
        await reader.CurrentAsync(ct);

    public async ValueTask<Result<WidgetsVersionPage>> Handle(ListWidgetsHistoryQuery query, CancellationToken ct)
    {
        var size = Math.Clamp(query.PageSize, 1, Math.Max(1, options.Value.MaxPageSize));
        return await history.ListAsync(Math.Max(1, query.Page), size, ct);
    }

    public async ValueTask<Result<WidgetsSettingsDto>> Handle(GetWidgetsVersionQuery query, CancellationToken ct) =>
        await history.GetAsync(query.Version, ct) is { } found
            ? found
            : Result<WidgetsSettingsDto>.NotFound($"There is no widgets version {query.Version}.");
}

public sealed class SaveWidgetsSettingsHandler(IRepository<WidgetsPolicy> policies, IAccessScopes access, IIntegrationEvents events,
    ITenantContext tenant, TimeProvider clock) :
    ICommandHandler<SaveWidgetsSettingsCommand, Result<WidgetsSettingsDto>>
{
    public async ValueTask<Result<WidgetsSettingsDto>> Handle(SaveWidgetsSettingsCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<WidgetsSettingsDto>.Unauthorized("Sign in first.");
        if (command.Settings is null) return Result<WidgetsSettingsDto>.Invalid(new ValidationError("Send the areas."));
        var problems = command.Settings.Validate();
        if (problems.Count > 0) return Result<WidgetsSettingsDto>.Invalid([.. problems.Select(p => new ValidationError(p))]);
        if (command.Comment is { Length: > WidgetsPolicy.CommentMaxLength })
            return Result<WidgetsSettingsDto>.Invalid(new ValidationError($"The comment is at most {WidgetsPolicy.CommentMaxLength} characters."));

        var policy = await policies.FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), ct);
        return await SaveAsync(policies, events, tenant, policy, command.BasedOn, command.Settings, me, clock.GetUtcNow(), command.Comment, ct);
    }

    /// <summary>The save both commands share: the next version, the event in the same save as the settings.</summary>
    internal static async Task<Result<WidgetsSettingsDto>> SaveAsync(IRepository<WidgetsPolicy> policies, IIntegrationEvents events,
        ITenantContext tenant, WidgetsPolicy? policy, int basedOn, WidgetSettings settings, string by, DateTimeOffset now, string? comment,
        CancellationToken ct)
    {
        var current = policy?.Version ?? 0;
        if (basedOn != current)
            return Result<WidgetsSettingsDto>.Conflict(
                $"The widgets changed since you opened them (you had version {basedOn}, they are now {current}). Reload and make your change again.");

        WidgetsPolicyVersion saved;
        if (policy is null)
        {
            policy = WidgetsPolicy.Create(settings, by, now, comment);
            saved = policy.Versions.Single();
            events.Publish(WidgetsEventTypes.Changed, new WidgetsChanged(tenant.Required.Id, saved.Number), WidgetsEventTypes.Subject);
            await policies.AddAsync(policy, ct);
        }
        else
        {
            saved = policy.Save(basedOn, settings, by, now, comment);
            events.Publish(WidgetsEventTypes.Changed, new WidgetsChanged(tenant.Required.Id, saved.Number), WidgetsEventTypes.Subject);
            await policies.UpdateAsync(policy, ct);
        }
        return WidgetsSettingsDto.Of(saved.Number, saved.Read(), saved.SavedAt, saved.SavedBy);
    }
}

public sealed class RestoreWidgetsVersionHandler(IRepository<WidgetsPolicy> policies, IWidgetsHistory history, IAccessScopes access,
    IIntegrationEvents events, ITenantContext tenant, TimeProvider clock) :
    ICommandHandler<RestoreWidgetsVersionCommand, Result<WidgetsSettingsDto>>
{
    public async ValueTask<Result<WidgetsSettingsDto>> Handle(RestoreWidgetsVersionCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<WidgetsSettingsDto>.Unauthorized("Sign in first.");
        var old = await history.GetAsync(command.Version, ct);
        if (old is null) return Result<WidgetsSettingsDto>.NotFound($"There is no widgets version {command.Version}.");

        var policy = await policies.FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), ct);
        if (policy is null) return Result<WidgetsSettingsDto>.NotFound($"There is no widgets version {command.Version}.");

        var settings = new WidgetSettings { Areas = old.Areas };
        var problems = settings.Validate(); // an old version is checked against today's rules (a type or area may have gone)
        if (problems.Count > 0) return Result<WidgetsSettingsDto>.Invalid([.. problems.Select(p => new ValidationError(p))]);
        return await SaveWidgetsSettingsHandler.SaveAsync(policies, events, tenant, policy, policy.Version, settings, me, clock.GetUtcNow(),
            $"Restored from version {command.Version}.", ct);
    }
}
