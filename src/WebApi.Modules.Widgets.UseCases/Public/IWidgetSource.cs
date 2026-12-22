using soft.square.net.WebApi.Modules.Widgets.Core.Rendering;

namespace soft.square.net.WebApi.Modules.Widgets.UseCases.Public;

/// <summary>
/// Where the list widgets get their posts: Content's public lists and Module.Seo's related posts, through the gateway
/// (Infrastructure). A source that cannot answer (not installed, down, slow, an answer that is not understood) returns
/// null, never throws: its widget is left out and the page is not affected. The links are site paths in the asked
/// language.
/// </summary>
public interface IWidgetSource
{
    /// <summary>The newest posts of a language, all or of a section term; null when Content did not answer.</summary>
    Task<IReadOnlyList<WidgetLink>?> LatestAsync(string language, string? termId, int limit, string? exceptPost, CancellationToken ct);

    /// <summary>The newest posts as slides (with summary and lead image), all or of a section term; null when Content did not answer.</summary>
    Task<IReadOnlyList<WidgetSlide>?> LatestSlidesAsync(string language, string? termId, int limit, string? exceptPost, CancellationToken ct);

    /// <summary>
    /// The posts related to <paramref name="post"/>: Module.Seo's list when it answers with posts; otherwise the newest of
    /// the post's section (<paramref name="section"/>, or of all when it is not given), never the post itself. Null when
    /// neither answered.
    /// </summary>
    Task<IReadOnlyList<WidgetLink>?> RelatedAsync(string language, string? post, string? section, int limit, CancellationToken ct);

    /// <summary>
    /// A fragment of Module.Tournament for a <c>standings</c> or <c>next-matches</c> widget (finished HTML), or null when the
    /// module is not installed, the tournament is not published or has nothing to show.
    /// </summary>
    Task<string?> TournamentAsync(string kind, string language, int tournamentId, int? teamId, int limit, CancellationToken ct);

    /// <summary>
    /// A fragment of Module.RealEstate for a <c>featured-properties</c> or <c>latest-properties</c> widget (finished HTML cards), or null when
    /// the module is not installed or has no listing to show. <paramref name="kind"/> is <c>featured</c> or <c>latest</c>.
    /// </summary>
    Task<string?> PropertiesAsync(string kind, string language, string folder, string? purpose, string? city, string? propertyType, int limit, CancellationToken ct);
}
