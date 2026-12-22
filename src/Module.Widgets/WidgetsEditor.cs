using soft.square.net.WebApi.Modules.Widgets.Client;

namespace soft.square.net.Module.Widgets;

/// <summary>One widget as the editor shows it: flat fields for Arabic and English; other languages ride along untouched.</summary>
public sealed class WidgetRow
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = EditorLists.Latest;
    public bool Enabled { get; set; } = true;
    public string? TitleAr { get; set; }
    public string? TitleEn { get; set; }
    public int? Limit { get; set; }
    public string? TermId { get; set; }
    public int? TournamentId { get; set; }
    public int? TeamId { get; set; }
    public string? Purpose { get; set; }
    public string? City { get; set; }
    public string? PropertyType { get; set; }
    public string? Base { get; set; }
    public int? Hold { get; set; }
    public string? Direction { get; set; }
    public string? TextAr { get; set; }
    public string? TextEn { get; set; }

    // Languages the form has no field for: kept so a save never drops them.
    internal Dictionary<string, string> OtherTitles { get; set; } = [];
    internal Dictionary<string, string> OtherTexts { get; set; } = [];

    public bool UsesTerm => Type is EditorLists.Latest or EditorLists.Section or EditorLists.Slider;
    public bool IsSlider => Type == EditorLists.Slider;
    public bool IsTournament => Type is EditorLists.Standings or EditorLists.NextMatches;
    public bool IsProperty => Type is EditorLists.FeaturedProperties or EditorLists.LatestProperties;
    public bool UsesLimit => Type != EditorLists.Text;
}

/// <summary>The closed lists the server validates against (a test keeps them equal to Core's).</summary>
public static class EditorLists
{
    public const string Latest = "latest", Section = "section", Related = "related", Text = "text", Slider = "slider", Standings = "standings", NextMatches = "next-matches", FeaturedProperties = "featured-properties", LatestProperties = "latest-properties";
    public static readonly IReadOnlyList<string> Types = [Latest, Section, Related, Text, Slider, Standings, NextMatches, FeaturedProperties, LatestProperties];
    public static readonly IReadOnlyList<string> Directions = ["auto", "ltr", "rtl"];
    public static readonly IReadOnlyList<string> Areas =
        ["home.after-list", "home.sidebar", "section.sidebar", "tag.sidebar", "post.sidebar", "post.after-body"];
    public const int MaxPerArea = 20, MaxLimit = 20, MaxTitle = 100, MaxText = 1000, MaxHold = 60, DefaultHold = 6;
}

/// <summary>
/// The widgets editor's state, with no Blazor in it: load a settings document, add / move / remove / change widgets per
/// area, then build the save request. The server stays the judge of validity; <see cref="Check"/> only catches the
/// mistakes that are obvious before the round trip.
/// </summary>
public sealed class WidgetsEditor
{
    private static readonly string[] Own = ["ar", "en"];

    public int Version { get; private set; }
    public Dictionary<string, List<WidgetRow>> Areas { get; } = EditorLists.Areas.ToDictionary(a => a, _ => new List<WidgetRow>());

    public void Load(WidgetsSettingsDto dto)
    {
        Version = dto.Version;
        foreach (var area in Areas.Values) area.Clear();
        foreach (var (name, widgets) in dto.Areas)
            if (Areas.TryGetValue(name, out var rows))
                rows.AddRange(widgets.Select(ToRow));
    }

    public WidgetRow Add(string area, string type)
    {
        var rows = Areas[area];
        var row = new WidgetRow { Type = type, Id = NewId(type), Limit = type == EditorLists.Text ? null : 5, Hold = type == EditorLists.Slider ? EditorLists.DefaultHold : null, Direction = type == EditorLists.Slider ? "auto" : null };
        rows.Add(row);
        return row;
    }

    public void Remove(string area, WidgetRow row) => Areas[area].Remove(row);

    public void Move(string area, WidgetRow row, int by)
    {
        var rows = Areas[area];
        var from = rows.IndexOf(row);
        var to = from + by;
        if (from < 0 || to < 0 || to >= rows.Count) return;
        rows.RemoveAt(from);
        rows.Insert(to, row);
    }

    /// <summary>A free id like "latest-2": unique across every area, as the server requires.</summary>
    public string NewId(string type)
    {
        var taken = Areas.Values.SelectMany(r => r).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        for (var n = 1; ; n++)
            if (!taken.Contains($"{type}-{n}")) return $"{type}-{n}";
    }

    /// <summary>Mistakes visible without the server; empty when the document looks saveable.</summary>
    public IReadOnlyList<string> Check()
    {
        var problems = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (area, rows) in Areas)
        {
            if (rows.Count > EditorLists.MaxPerArea) problems.Add($"{area}: at most {EditorLists.MaxPerArea} widgets.");
            foreach (var row in rows)
            {
                var label = $"{area} / {row.Id}";
                if (string.IsNullOrWhiteSpace(row.Id)) problems.Add($"{area}: a widget has no id.");
                else if (!ids.Add(row.Id.Trim())) problems.Add($"{label}: the id is used twice.");
                if (row.Type == EditorLists.Section && string.IsNullOrWhiteSpace(row.TermId)) problems.Add($"{label}: a section widget needs a section term.");
                if (row.Type == EditorLists.Related && !area.StartsWith("post.", StringComparison.Ordinal)) problems.Add($"{label}: related posts only fit the post areas.");
                if (row.UsesLimit && row.Limit is { } l && (l < 1 || l > EditorLists.MaxLimit)) problems.Add($"{label}: the limit is 1 to {EditorLists.MaxLimit}.");
                if (row.IsTournament && row.TournamentId is not > 0) problems.Add($"{label}: a tournament widget needs the tournament's id.");
                if (row.IsProperty && row.Purpose is { Length: > 0 } purpose && purpose is not ("sale" or "rent")) problems.Add($"{label}: the purpose is sale or rent.");
                if (row.IsSlider && row.Hold is { } h && (h < 0 || h > EditorLists.MaxHold)) problems.Add($"{label}: the time between slides is 0 to {EditorLists.MaxHold} seconds.");
                foreach (var t in new[] { row.TitleAr, row.TitleEn, row.TextAr, row.TextEn })
                    if (t is not null && (t.Contains('<') || t.Contains('>'))) { problems.Add($"{label}: no < or > in texts."); break; }
            }
        }
        return problems;
    }

    public SettingsSave ToSave(string? comment) => new()
    {
        Version = Version,
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
        Areas = Areas.Where(a => a.Value.Count > 0)
            .ToDictionary(a => a.Key, a => (IReadOnlyList<Widget>)a.Value.Select(ToWidget).ToList()),
    };

    private static WidgetRow ToRow(Widget w)
    {
        IDictionary<string, string> title = w.Title ?? new Dictionary<string, string>();
        IDictionary<string, string> text = w.Options?.Text ?? new Dictionary<string, string>();
        return new WidgetRow
        {
            Id = w.Id ?? "", Type = w.Type ?? EditorLists.Latest, Enabled = w.Enabled ?? true,
            TitleAr = Get(title, "ar"), TitleEn = Get(title, "en"),
            Limit = w.Options?.Limit, TermId = w.Options?.TermId, TournamentId = w.Options?.TournamentId, TeamId = w.Options?.TeamId, Purpose = w.Options?.Purpose, City = w.Options?.City, PropertyType = w.Options?.PropertyType, Base = w.Options?.Base, Hold = w.Options?.Hold, Direction = w.Options?.Direction,
            TextAr = Get(text, "ar"), TextEn = Get(text, "en"),
            OtherTitles = title.Where(p => !Own.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            OtherTexts = text.Where(p => !Own.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
        };
    }

    private static string? Get(IDictionary<string, string> map, string key) => map.TryGetValue(key, out var v) ? v : null;

    private static Widget ToWidget(WidgetRow r)
    {
        var options = new WidgetOptions();
        if (r.UsesLimit && r.Limit is { } limit) options.Limit = limit;
        if (r.UsesTerm && !string.IsNullOrWhiteSpace(r.TermId)) options.TermId = r.TermId.Trim();
        if (r.IsTournament)
        {
            if (r.TournamentId is { } tournament) options.TournamentId = tournament;
            if (r.TeamId is { } team) options.TeamId = team;
        }
        if (r.IsProperty)
        {
            if (!string.IsNullOrWhiteSpace(r.Purpose)) options.Purpose = r.Purpose.Trim();
            if (!string.IsNullOrWhiteSpace(r.City)) options.City = r.City.Trim();
            if (!string.IsNullOrWhiteSpace(r.PropertyType)) options.PropertyType = r.PropertyType.Trim();
            if (!string.IsNullOrWhiteSpace(r.Base)) options.Base = r.Base.Trim();
        }
        if (r.IsSlider)
        {
            if (r.Hold is { } hold) options.Hold = hold;
            if (!string.IsNullOrWhiteSpace(r.Direction) && r.Direction != "auto") options.Direction = r.Direction;
        }
        if (r.Type == EditorLists.Text)
        {
            var text = Texts(r.TextAr, r.TextEn, r.OtherTexts);
            if (text.Count > 0) options.Text = text;
        }
        var title = Texts(r.TitleAr, r.TitleEn, r.OtherTitles);
        return new Widget
        {
            Id = r.Id.Trim(), Type = r.Type, Enabled = r.Enabled,
            Title = title.Count > 0 ? title : null,
            Options = options,
        };
    }

    private static Dictionary<string, string> Texts(string? ar, string? en, Dictionary<string, string> others)
    {
        var all = new Dictionary<string, string>(others);
        if (!string.IsNullOrWhiteSpace(ar)) all["ar"] = ar.Trim();
        if (!string.IsNullOrWhiteSpace(en)) all["en"] = en.Trim();
        return all;
    }
}
