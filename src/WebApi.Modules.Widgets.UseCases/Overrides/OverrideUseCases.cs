using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Events;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Overrides;

/// <summary>A post's overrides as the API shows them. <see cref="Version"/> 0 = nothing switched off (no row).</summary>
public sealed record PostOverrideDto(string PostPublicId, int Version, IReadOnlyList<string> HideAreas, IReadOnlyList<string> HideWidgets,
    DateTimeOffset? UpdatedAt, string? UpdatedBy)
{
    public static PostOverrideDto None(string post) => new(post, 0, [], [], null, null);

    public static PostOverrideDto Of(PostOverride row)
    {
        var choices = row.Read();
        return new(row.PostPublicId, row.Version, choices.HideAreas, choices.HideWidgets, row.UpdatedAt, row.UpdatedBy);
    }
}

public sealed record GetPostOverrideQuery(string PostPublicId) : IQuery<Result<PostOverrideDto>>;

/// <summary>
/// Save a post's overrides. <paramref name="BasedOn"/> is the version the editor read (0 when there was none); when
/// someone saved since, it is refused (409). Nothing hidden removes the row. Ids that are not widgets of the tenant's
/// current settings are dropped.
/// </summary>
public sealed record SavePostOverrideCommand(string PostPublicId, int BasedOn, IReadOnlyList<string>? HideAreas, IReadOnlyList<string>? HideWidgets)
    : ICommand<Result<PostOverrideDto>>;

public sealed record DeletePostOverrideCommand(string PostPublicId) : ICommand<Result>;

public static class PostIds
{
    /// <summary>The post id trimmed, or null when it is empty or too long.</summary>
    public static string? Clean(string? post) =>
        post?.Trim() is { Length: > 0 and <= PostOverride.PostIdMaxLength } id ? id : null;
}

public sealed class GetPostOverrideHandler(IReadRepository<PostOverride> overrides) : IQueryHandler<GetPostOverrideQuery, Result<PostOverrideDto>>
{
    public async ValueTask<Result<PostOverrideDto>> Handle(GetPostOverrideQuery query, CancellationToken ct)
    {
        if (PostIds.Clean(query.PostPublicId) is not { } post) return Invalid();
        var row = await overrides.FirstOrDefaultAsync(new PostOverrideSpec(post, tracked: false), ct);
        return row is null ? PostOverrideDto.None(post) : PostOverrideDto.Of(row);
    }

    internal static Result<PostOverrideDto> Invalid() =>
        Result<PostOverrideDto>.Invalid(new ValidationError($"The post id is 1 to {PostOverride.PostIdMaxLength} characters."));
}

public sealed class SavePostOverrideHandler(IRepository<PostOverride> overrides, WidgetsSettingsReader settings, IAccessScopes access,
    IIntegrationEvents events, ITenantContext tenant, TimeProvider clock) : ICommandHandler<SavePostOverrideCommand, Result<PostOverrideDto>>
{
    public async ValueTask<Result<PostOverrideDto>> Handle(SavePostOverrideCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<PostOverrideDto>.Unauthorized("Sign in first.");
        if (PostIds.Clean(command.PostPublicId) is not { } post) return GetPostOverrideHandler.Invalid();
        var asked = new PostChoices(command.HideAreas ?? [], command.HideWidgets ?? []);
        var problems = asked.Validate();
        if (problems.Count > 0) return Result<PostOverrideDto>.Invalid([.. problems.Select(p => new ValidationError(p))]);

        var current = await settings.CurrentAsync(ct);
        var known = current.Areas.Values.SelectMany(w => w ?? []).Select(w => w.Id).ToHashSet(StringComparer.Ordinal);
        var choices = asked.Normalised(known);

        var row = await overrides.FirstOrDefaultAsync(new PostOverrideSpec(post, tracked: true), ct);
        var version = row?.Version ?? 0;
        if (command.BasedOn != version)
            return Result<PostOverrideDto>.Conflict(
                $"The post's widgets changed since you opened them (you had version {command.BasedOn}, they are now {version}). Reload and make your change again.");

        if (choices.IsEmpty)
        {
            if (row is not null)
            {
                await overrides.DeleteAsync(row, ct);
                Publish(post, current.Version);
            }
            return PostOverrideDto.None(post);
        }

        if (row is null)
        {
            row = PostOverride.Create(post, choices, me, clock.GetUtcNow());
            Publish(post, current.Version);
            await overrides.AddAsync(row, ct);
        }
        else
        {
            row.Save(command.BasedOn, choices, me, clock.GetUtcNow());
            Publish(post, current.Version);
            await overrides.UpdateAsync(row, ct);
        }
        return PostOverrideDto.Of(row);
    }

    private void Publish(string post, int settingsVersion) =>
        events.Publish(WidgetsEventTypes.Changed, new WidgetsChanged(tenant.Required.Id, settingsVersion, post), WidgetsEventTypes.Subject);
}

public sealed class DeletePostOverrideHandler(IRepository<PostOverride> overrides, WidgetsSettingsReader settings, IIntegrationEvents events,
    ITenantContext tenant) : ICommandHandler<DeletePostOverrideCommand, Result>
{
    public async ValueTask<Result> Handle(DeletePostOverrideCommand command, CancellationToken ct)
    {
        if (PostIds.Clean(command.PostPublicId) is not { } post)
            return Result.Invalid(new ValidationError($"The post id is 1 to {PostOverride.PostIdMaxLength} characters."));
        var row = await overrides.FirstOrDefaultAsync(new PostOverrideSpec(post, tracked: true), ct);
        if (row is null) return Result.Success();
        var current = await settings.CurrentAsync(ct);
        events.Publish(WidgetsEventTypes.Changed, new WidgetsChanged(tenant.Required.Id, current.Version, post), WidgetsEventTypes.Subject);
        await overrides.DeleteAsync(row, ct);
        return Result.Success();
    }
}
