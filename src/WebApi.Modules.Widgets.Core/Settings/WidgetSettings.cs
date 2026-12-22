using System.Text.RegularExpressions;

namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>
/// A tenant's widgets: for each area, the ordered widgets placed in it. One document, saved as a whole and versioned by
/// <see cref="WidgetsPolicy"/>. Plain data with its own validation; no persistence concerns.
/// </summary>
public sealed partial record WidgetSettings
{
    public const int MaxWidgetsPerArea = 20;
    public const int MaxWidgetsInAll = 100;
    public const int MaxLanguages = 12;
    public const int IdMaxLength = 40;
    public const int TitleMaxLength = 100;
    public const int TextMaxLength = 1000;
    public const int TermIdMaxLength = 100;
    /// <summary>The most characters of a property widget's city, property type or base address.</summary>
    public const int PropertyOptionMaxLength = 100;
    public const int MinLimit = 1;
    public const int MaxLimit = 20;
    /// <summary>The number of posts a list widget shows when its limit is not set.</summary>
    public const int DefaultLimit = 5;
    /// <summary>A slider: seconds between slides (0 = the reader moves it), and the default.</summary>
    public const int MaxHold = 60;
    public const int DefaultHold = 6;
    /// <summary>An address of the site: starts with one <c>/</c>, no host, no spaces, quotes, angle brackets, backslashes, queries or fragments; at most 200 characters.</summary>
    public static bool IsSiteFolder(string? folder) =>
        folder is { Length: > 1 and <= 200 } && folder[0] == '/' && folder[1] != '/' && folder.All(c => c > ' ' && c is not ('"' or '\'' or '<' or '>' or '\\' or '?' or '#'));

    public static IReadOnlyList<string> SliderDirections { get; } = ["auto", "ltr", "rtl"];

    /// <summary>The widgets of each area, in the order they are shown. An area that is not listed has none.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Widget>> Areas { get; init; } =
        new Dictionary<string, IReadOnlyList<Widget>>();

    /// <summary>
    /// The settings of a tenant that never saved (version 0): the newest posts in the sidebars of the home page and of
    /// a post, and a related list after every post.
    /// </summary>
    public static WidgetSettings Starter() => new()
    {
        Areas = new Dictionary<string, IReadOnlyList<Widget>>
        {
            [WidgetAreas.HomeSidebar] = [Latest("latest-home")],
            [WidgetAreas.PostSidebar] = [Latest("latest-post")],
            [WidgetAreas.PostAfterBody] =
            [
                new Widget
                {
                    Id = "related-post",
                    Type = WidgetTypes.Related,
                    Title = new Dictionary<string, string> { ["ar"] = "اقرأ أيضًا", ["en"] = "Read also" },
                    Options = new WidgetOptions { Limit = DefaultLimit }
                }
            ]
        }
    };

    private static Widget Latest(string id) => new()
    {
        Id = id,
        Type = WidgetTypes.Latest,
        Title = new Dictionary<string, string> { ["ar"] = "آخر الأخبار", ["en"] = "Latest news" },
        Options = new WidgetOptions { Limit = DefaultLimit }
    };

    /// <summary>What is wrong with the settings, one message each; empty when they can be saved.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var total = 0;

        foreach (var (area, listed) in Areas ?? new Dictionary<string, IReadOnlyList<Widget>>())
        {
            if (!WidgetAreas.IsKnown(area))
            {
                problems.Add($"Unknown area '{Clip(area)}'. The areas are: {string.Join(", ", WidgetAreas.All)}.");
                continue;
            }
            var widgets = listed ?? [];
            total += widgets.Count;
            if (widgets.Count > MaxWidgetsPerArea) problems.Add($"Area '{area}' has more than {MaxWidgetsPerArea} widgets.");

            foreach (var widget in widgets)
            {
                if (widget is null) { problems.Add($"Area '{area}' holds an empty widget."); continue; }
                if (!widget.IsValidId()) problems.Add($"Area '{area}': a widget id is letters, digits, '-' or '_', at most {IdMaxLength} characters ('{Clip(widget.Id)}').");
                else if (!ids.Add(widget.Id)) problems.Add($"The widget id '{widget.Id}' is used twice; ids are unique in the whole settings.");
                widget.Validate(area, problems);
            }
        }
        if (total > MaxWidgetsInAll) problems.Add($"There are more than {MaxWidgetsInAll} widgets in all.");
        return problems;
    }

    private static string Clip(string? text) => text is null ? "" : text.Length <= 40 ? text : text[..40] + "…";

    /// <summary>A language code: two or three letters, optionally with a region or script (ar, en-GB).</summary>
    public static bool IsLanguage(string? tag) => tag is not null && Language().IsMatch(tag);

    [GeneratedRegex("^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8}){0,3}\\z")]
    private static partial Regex Language();
}

/// <summary>One widget placed in an area. <see cref="Title"/> is the heading per language; empty: no heading.</summary>
public sealed record Widget
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";
    public bool Enabled { get; init; } = true;
    public IReadOnlyDictionary<string, string> Title { get; init; } = new Dictionary<string, string>();
    public WidgetOptions Options { get; init; } = new();

    internal bool IsValidId() =>
        Id is { Length: > 0 and <= WidgetSettings.IdMaxLength } && Id.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_');

    internal void Validate(string area, List<string> problems)
    {
        var label = $"Widget '{Id}' in '{area}'";
        if (!WidgetTypes.IsKnown(Type))
        {
            problems.Add($"{label}: unknown type '{(Type?.Length > 40 ? Type[..40] : Type)}'. The types are: {string.Join(", ", WidgetTypes.All)}.");
            return;
        }
        ValidateTexts(Title, "title", WidgetSettings.TitleMaxLength, label, problems, singleLine: true);

        var options = Options ?? new WidgetOptions();
        var listing = Type is WidgetTypes.Latest or WidgetTypes.Section or WidgetTypes.Related or WidgetTypes.Slider || WidgetTypes.IsTournament(Type) || WidgetTypes.IsProperty(Type);
        if (Type == WidgetTypes.Related && WidgetAreas.KindOf(area) != WidgetAreas.KindPost)
            problems.Add($"{label}: a related list needs a post, so it belongs in a post area.");

        if (listing)
        {
            if (options.Limit is { } limit && (limit < WidgetSettings.MinLimit || limit > WidgetSettings.MaxLimit))
                problems.Add($"{label}: the limit is {WidgetSettings.MinLimit} to {WidgetSettings.MaxLimit}.");
            if (options.Text is { Count: > 0 }) problems.Add($"{label}: a {Type} widget has no text.");
        }
        else if (options.Limit is not null || options.TermId is not null)
            problems.Add($"{label}: a text widget has only text.");

        if (Type == WidgetTypes.Slider)
        {
            if (options.Hold is { } hold && (hold < 0 || hold > WidgetSettings.MaxHold))
                problems.Add($"{label}: the time between slides is 0 to {WidgetSettings.MaxHold} seconds (0: the reader moves it).");
            if (options.Direction is { } direction && !WidgetSettings.SliderDirections.Contains(direction, StringComparer.Ordinal))
                problems.Add($"{label}: the direction is one of: {string.Join(", ", WidgetSettings.SliderDirections)}.");
        }
        else if (options.Hold is not null || options.Direction is not null)
            problems.Add($"{label}: only a slider has a time between slides or a direction.");

        if (WidgetTypes.IsTournament(Type))
        {
            if (options.TournamentId is not { } tournament || tournament < 1) problems.Add($"{label}: a {Type} widget needs the tournament (tournamentId, a positive number).");
            if (options.TeamId is { } team && team < 1) problems.Add($"{label}: the team (teamId) is a positive number.");
            if (options.TermId is not null) problems.Add($"{label}: a {Type} widget takes no section term.");
        }
        else if (options.TournamentId is not null || options.TeamId is not null)
            problems.Add($"{label}: only a tournament widget has a tournament or a team.");

        if (WidgetTypes.IsProperty(Type))
        {
            if (options.Purpose is { } purpose && purpose is not ("sale" or "rent")) problems.Add($"{label}: the purpose is sale or rent.");
            foreach (var (name, value) in new[] { ("city", options.City), ("propertyType", options.PropertyType) })
                if (value is not null && (value.Length is 0 or > WidgetSettings.PropertyOptionMaxLength || value.Any(char.IsControl) || value.Contains('<') || value.Contains('>')))
                    problems.Add($"{label}: the {name} is plain text of at most {WidgetSettings.PropertyOptionMaxLength} characters.");
            if (options.Base is { } folder && !WidgetSettings.IsSiteFolder(folder)) problems.Add($"{label}: the base is an address of the site, like /ar/properties (no host, no spaces or quotes).");
            if (options.TermId is not null) problems.Add($"{label}: a {Type} widget takes no section term.");
        }
        else if (options.Purpose is not null || options.City is not null || options.PropertyType is not null || options.Base is not null)
            problems.Add($"{label}: only a property widget has a purpose, city, property type or base.");

        if (Type == WidgetTypes.Related && options.TermId is not null) problems.Add($"{label}: a related list takes no section term.");
        if (Type == WidgetTypes.Section && string.IsNullOrWhiteSpace(options.TermId)) problems.Add($"{label}: a section widget needs the section term (termId).");
        if (options.TermId is { } term && (term.Length > WidgetSettings.TermIdMaxLength || term.Any(char.IsControl) || term.Any(char.IsWhiteSpace)))
            problems.Add($"{label}: the section term is an id or slug without spaces, at most {WidgetSettings.TermIdMaxLength} characters.");

        if (Type == WidgetTypes.Text)
        {
            ValidateTexts(options.Text, "text", WidgetSettings.TextMaxLength, label, problems, singleLine: false);
            if (options.Text is null || !options.Text.Values.Any(t => !string.IsNullOrWhiteSpace(t)))
                problems.Add($"{label}: a text widget needs its text in at least one language.");
        }
    }

    private static void ValidateTexts(IReadOnlyDictionary<string, string>? texts, string what, int max, string label, List<string> problems, bool singleLine)
    {
        if (texts is null) return;
        if (texts.Count > WidgetSettings.MaxLanguages) problems.Add($"{label}: the {what} is in at most {WidgetSettings.MaxLanguages} languages.");
        foreach (var (language, text) in texts)
        {
            if (!WidgetSettings.IsLanguage(language)) problems.Add($"{label}: '{(language.Length > 20 ? language[..20] : language)}' is not a language code (like ar or en-GB).");
            if (text is null) continue;
            if (text.Length > max) problems.Add($"{label}: the {what} ({language}) is at most {max} characters.");
            if (text.Contains('<') || text.Contains('>')) problems.Add($"{label}: the {what} ({language}) is plain text: no '<' or '>'.");
            if (text.Any(c => char.IsControl(c) && !(c is '\n' or '\r' && !singleLine)))
                problems.Add($"{label}: the {what} ({language}) has a control character{(singleLine ? " or a line break" : "")}.");
        }
    }

    /// <summary>The heading for a language, or null.</summary>
    public string? TitleFor(string language) => WidgetText.Pick(Title, language);
}

/// <summary>
/// What a widget needs beyond its type. <see cref="Limit"/> and <see cref="TermId"/> are for the list types; <see cref="Text"/>
/// (per language) for <c>text</c>.
/// </summary>
public sealed record WidgetOptions
{
    /// <summary>How many posts the list shows (1 to 20; 5 when not set).</summary>
    public int? Limit { get; init; }

    /// <summary>The section term (id or slug) of a <c>section</c> widget, or of a <c>latest</c> one that is narrowed to it.</summary>
    public string? TermId { get; init; }

    /// <summary>The text of a <c>text</c> widget, per language; plain text, a line each paragraph.</summary>
    public IReadOnlyDictionary<string, string>? Text { get; init; }

    /// <summary>A <c>standings</c> or <c>next-matches</c> widget: the tournament's id in Module.Tournament.</summary>
    public int? TournamentId { get; init; }

    /// <summary>A property widget: <c>sale</c> or <c>rent</c>; not set: both.</summary>
    public string? Purpose { get; init; }

    /// <summary>A property widget narrowed to one city (as the listings spell it); plain text.</summary>
    public string? City { get; init; }

    /// <summary>A property widget narrowed to one property type (like Residential); plain text.</summary>
    public string? PropertyType { get; init; }

    /// <summary>A property widget's links go to this address of the site (default <c>/{language}/properties</c>); set it when Site's module-pages prefix differs.</summary>
    public string? Base { get; init; }

    /// <summary>A tournament widget narrowed to one team (its id in Module.Tournament); not set: all teams.</summary>
    public int? TeamId { get; init; }

    /// <summary>A <c>slider</c>: seconds between slides, 0 to 60; 0 means the reader moves it (6 when not set).</summary>
    public int? Hold { get; init; }

    /// <summary>A <c>slider</c>: <c>auto</c> (follows the page), <c>ltr</c> or <c>rtl</c> (auto when not set).</summary>
    public string? Direction { get; init; }
}

/// <summary>Picks a language's text from a per-language map.</summary>
public static class WidgetText
{
    /// <summary>
    /// The exact language, else its base language (<c>ar</c> for <c>ar-EG</c>), else the first language by code (so a
    /// widget written in one language still shows); null when there is no non-empty text.
    /// </summary>
    public static string? Pick(IReadOnlyDictionary<string, string>? texts, string language)
    {
        if (texts is null or { Count: 0 }) return null;
        string? Find(string code) => texts.FirstOrDefault(t => string.Equals(t.Key, code, StringComparison.OrdinalIgnoreCase)).Value is { } v
            && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        var baseLanguage = language.Contains('-') ? language[..language.IndexOf('-')] : language;
        return Find(language) ?? Find(baseLanguage)
            ?? texts.OrderBy(t => t.Key, StringComparer.OrdinalIgnoreCase).Select(t => t.Value).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
    }
}
