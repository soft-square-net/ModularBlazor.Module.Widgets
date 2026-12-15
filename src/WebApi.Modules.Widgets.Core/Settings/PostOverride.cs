using System.Text.Json;

namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// One post's "no widgets here" choices: areas switched off and single widgets (by id) switched off. Only the post areas
/// can be hidden. One row per tenant and post; a post with nothing hidden has no row. <see cref="Version"/> is a
/// concurrency token, so two saves based on the same version cannot both win.
/// </summary>
public sealed class PostOverride : AggregateRoot<int>, ITenantOwned
{
    public const int PostIdMaxLength = 64;
    public const int WidgetIdMaxLength = 64;
    public const int MaxHiddenWidgets = 50;

    private PostOverride() { } // EF Core

    public string TenantId { get; set; } = "";

    /// <summary>The post's public id (the same text Module.Site sends as <c>post</c>).</summary>
    public string PostPublicId { get; private set; } = "";

    /// <summary>1 for the first save, one more for each save after it.</summary>
    public int Version { get; private set; }

    /// <summary>The choices as JSON: <c>{"areas":[...],"widgets":[...]}</c>.</summary>
    public string Document { get; private set; } = "";

    public string UpdatedBy { get; private set; } = "";
    public DateTimeOffset UpdatedAt { get; private set; }

    public static PostOverride Create(string postPublicId, PostChoices choices, string by, DateTimeOffset now)
    {
        var created = new PostOverride { PostPublicId = postPublicId };
        created.Save(0, choices, by, now);
        return created;
    }

    /// <summary>Saves the choices as the next version; refused when another save came first.</summary>
    public void Save(int basedOn, PostChoices choices, string by, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(by)) throw new DomainException("A post override needs who saved it.");
        if (basedOn != Version)
            throw new DomainException($"The post's widgets changed since you opened them (you had version {basedOn}, they are now {Version}). Reload and make your change again.");
        var problems = choices.Validate();
        if (problems.Count > 0) throw new DomainException(string.Join(" ", problems));
        Version++;
        Document = JsonSerializer.Serialize(new Stored(choices.HideAreas, choices.HideWidgets));
        UpdatedBy = by;
        UpdatedAt = now;
    }

    public PostChoices Read()
    {
        var stored = JsonSerializer.Deserialize<Stored>(Document, Options) ?? new Stored([], []);
        return new PostChoices(stored.Areas ?? [], stored.Widgets ?? []);
    }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private sealed record Stored(IReadOnlyList<string> Areas, IReadOnlyList<string> Widgets);
}

/// <summary>What is switched off on a post: <see cref="HideAreas"/> (post areas) and <see cref="HideWidgets"/> (widget ids).</summary>
public sealed record PostChoices(IReadOnlyList<string> HideAreas, IReadOnlyList<string> HideWidgets)
{
    public static PostChoices None { get; } = new([], []);

    public bool IsEmpty => HideAreas.Count == 0 && HideWidgets.Count == 0;

    /// <summary>The problems with the choices; empty when they can be saved.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        foreach (var area in HideAreas ?? [])
            if (!WidgetAreas.IsKnown(area) || WidgetAreas.KindOf(area) != WidgetAreas.KindPost)
                problems.Add($"\"{area}\" is not an area of a post. Use {WidgetAreas.PostSidebar} or {WidgetAreas.PostAfterBody}.");
        if ((HideWidgets?.Count ?? 0) > PostOverride.MaxHiddenWidgets)
            problems.Add($"At most {PostOverride.MaxHiddenWidgets} widgets can be hidden on one post.");
        foreach (var id in HideWidgets ?? [])
            if (string.IsNullOrWhiteSpace(id) || id.Length > PostOverride.WidgetIdMaxLength)
                problems.Add($"A widget id is 1 to {PostOverride.WidgetIdMaxLength} characters.");
        return problems;
    }

    /// <summary>The choices cleaned: ids trimmed, no repeats, and only ids in <paramref name="knownWidgetIds"/> kept.</summary>
    public PostChoices Normalised(ISet<string> knownWidgetIds) => new(
        [.. (HideAreas ?? []).Distinct(StringComparer.Ordinal).OrderBy(a => WidgetAreas.All.ToList().IndexOf(a))],
        [.. (HideWidgets ?? []).Select(w => w?.Trim() ?? "").Where(w => w.Length > 0 && knownWidgetIds.Contains(w)).Distinct(StringComparer.Ordinal)]);
}

public sealed class PostOverrideSpec : SingleResultSpecification<PostOverride>
{
    public PostOverrideSpec(string postPublicId, bool tracked)
    {
        Query.Where(o => o.PostPublicId == postPublicId);
        if (!tracked) Query.AsNoTracking();
    }
}
