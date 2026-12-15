using Shouldly;
using soft.square.net.Module.Widgets;
using soft.square.net.WebApi.Modules.Widgets.Client;
using Widget = soft.square.net.WebApi.Modules.Widgets.Client.Widget;
using WidgetOptions = soft.square.net.WebApi.Modules.Widgets.Client.WidgetOptions;
using CoreWidget = soft.square.net.WebApi.Modules.Widgets.Core.Settings.Widget;
using CoreOptions = soft.square.net.WebApi.Modules.Widgets.Core.Settings.WidgetOptions;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using Xunit;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.Client;

public class WidgetsEditorTests
{
    private static WidgetsSettingsDto Dto(int version = 3) => new()
    {
        Version = version,
        Areas = new Dictionary<string, IReadOnlyList<Widget>>
        {
            ["home.sidebar"] = new List<Widget>
            {
                new() { Id = "latest-home", Type = "latest", Enabled = true,
                        Title = new Dictionary<string, string> { ["ar"] = "آخر الأخبار", ["en"] = "Latest news", ["fr"] = "Dernières" },
                        Options = new WidgetOptions { Limit = 7 } },
                new() { Id = "note", Type = "text", Enabled = false,
                        Options = new WidgetOptions { Text = new Dictionary<string, string> { ["en"] = "Hi", ["tr"] = "Selam" } } },
            },
        },
    };

    [Fact]
    public void Editor_lists_match_the_servers_closed_lists()
    {
        EditorLists.Areas.ShouldBe(WidgetAreas.All);
        EditorLists.Types.ShouldBe(WidgetTypes.All);
        EditorLists.MaxPerArea.ShouldBe(WidgetSettings.MaxWidgetsPerArea);
        EditorLists.MaxLimit.ShouldBe(WidgetSettings.MaxLimit);
    }

    [Fact]
    public void Load_then_save_keeps_widgets_order_and_languages_the_form_has_no_field_for()
    {
        var editor = new WidgetsEditor();
        editor.Load(Dto());

        var save = editor.ToSave("  note  ");

        save.Version.ShouldBe(3);
        save.Comment.ShouldBe("note");
        var widgets = save.Areas!["home.sidebar"];
        widgets.Select(w => w.Id).ShouldBe(["latest-home", "note"]);
        widgets[0].Title!["fr"].ShouldBe("Dernières");
        widgets[0].Title!["ar"].ShouldBe("آخر الأخبار");
        widgets[0].Options!.Limit.ShouldBe(7);
        widgets[1].Enabled.ShouldBe(false);
        widgets[1].Options!.Text!["tr"].ShouldBe("Selam");
        save.Areas.ContainsKey("post.sidebar").ShouldBeFalse(); // empty areas are not sent
    }

    [Fact]
    public void Add_picks_free_ids_across_all_areas_and_move_reorders()
    {
        var editor = new WidgetsEditor();
        editor.Load(Dto());
        editor.Add("post.sidebar", "latest").Id.ShouldBe("latest-1");
        editor.Add("home.sidebar", "latest").Id.ShouldBe("latest-2");
        var text = editor.Add("home.sidebar", "text");

        editor.Move("home.sidebar", text, -3);
        editor.Areas["home.sidebar"].Select(w => w.Id).ShouldBe(["text-1", "latest-home", "note", "latest-2"]);
        editor.Move("home.sidebar", text, -1); // already first: nothing happens
        editor.Areas["home.sidebar"][0].ShouldBe(text);
    }

    [Fact]
    public void Type_specific_options_are_only_sent_for_the_type()
    {
        var editor = new WidgetsEditor();
        editor.Load(new WidgetsSettingsDto());
        var row = editor.Add("post.sidebar", "text");
        row.TextAr = "نص";
        row.TermId = "ignored";
        row.Limit = 9;

        var options = editor.ToSave(null).Areas!["post.sidebar"][0].Options!;

        options.Text!["ar"].ShouldBe("نص");
        options.TermId.ShouldBeNull();
        options.Limit.ShouldBeNull();
    }

    [Fact]
    public void Check_catches_the_obvious_mistakes()
    {
        var editor = new WidgetsEditor();
        editor.Load(new WidgetsSettingsDto());
        editor.Add("home.sidebar", "section");                 // no term
        editor.Add("home.sidebar", "related");                 // not in a home area
        var bad = editor.Add("post.sidebar", "text");
        bad.TitleEn = "<b>";
        bad.Id = "latest-1";
        editor.Add("post.sidebar", "latest").Id = "latest-1";  // duplicate id

        var problems = editor.Check();

        problems.ShouldContain(p => p.Contains("needs a section term"));
        problems.ShouldContain(p => p.Contains("only fit the post areas"));
        problems.ShouldContain(p => p.Contains("no < or >"));
        problems.ShouldContain(p => p.Contains("used twice"));
        new WidgetsEditor().Check().ShouldBeEmpty();
    }

    [Fact]
    public void What_the_editor_builds_passes_the_servers_own_validation()
    {
        var editor = new WidgetsEditor();
        editor.Load(new WidgetsSettingsDto());
        editor.Add("post.sidebar", "latest").TitleAr = "آخر";
        editor.Add("post.after-body", "related");
        editor.Add("home.sidebar", "section").TermId = "sports";
        editor.Add("tag.sidebar", "text").TextEn = "line one\nline two";

        var save = editor.ToSave(null);
        var settings = new WidgetSettings
        {
            Areas = save.Areas!.ToDictionary(a => a.Key,
                a => (IReadOnlyList<CoreWidget>)a.Value.Select(w => new CoreWidget
                {
                    Id = w.Id!, Type = w.Type!, Enabled = w.Enabled ?? true,
                    Title = w.Title is null ? new Dictionary<string, string>() : new Dictionary<string, string>(w.Title),
                    Options = new CoreOptions { Limit = w.Options?.Limit, TermId = w.Options?.TermId,
                        Text = w.Options?.Text is null ? null : new Dictionary<string, string>(w.Options.Text) },
                }).ToList()),
        };

        settings.Validate().ShouldBeEmpty();
    }
}
