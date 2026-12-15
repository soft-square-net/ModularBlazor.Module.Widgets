using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.Core;

/// <summary>What a post can switch off: the rules, the cleaning, and the version check.</summary>
public class PostOverrideTests
{
    private readonly TestClock _clock = new();

    [Fact]
    public void OnlyPostAreasCanBeHidden()
    {
        new PostChoices([WidgetAreas.PostSidebar, WidgetAreas.PostAfterBody], []).Validate().ShouldBeEmpty();

        var problems = new PostChoices([WidgetAreas.HomeSidebar, "nowhere"], []).Validate();

        problems.Count.ShouldBe(2);
    }

    [Fact]
    public void ATooLongListOrABlankIdIsRefused()
    {
        var many = Enumerable.Range(0, PostOverride.MaxHiddenWidgets + 1).Select(i => $"w{i}").ToList();

        new PostChoices([], many).Validate().ShouldNotBeEmpty();
        new PostChoices([], [" "]).Validate().ShouldNotBeEmpty();
        new PostChoices([], [new string('x', PostOverride.WidgetIdMaxLength + 1)]).Validate().ShouldNotBeEmpty();
    }

    [Fact]
    public void CleaningDropsUnknownIdsAndRepeatsAndOrdersAreasLikeAPage()
    {
        var cleaned = new PostChoices([WidgetAreas.PostAfterBody, WidgetAreas.PostSidebar, WidgetAreas.PostSidebar], [" w1 ", "gone", "w1", "w2"])
            .Normalised(new HashSet<string> { "w1", "w2" });

        cleaned.HideAreas.ShouldBe([WidgetAreas.PostSidebar, WidgetAreas.PostAfterBody]);
        cleaned.HideWidgets.ShouldBe(["w1", "w2"]);
    }

    [Fact]
    public void ARowRoundTripsItsChoicesAndCountsVersions()
    {
        var row = PostOverride.Create("p1", new PostChoices([WidgetAreas.PostSidebar], ["w1"]), "user-1", _clock.Now);

        row.Version.ShouldBe(1);
        row.Read().HideAreas.ShouldBe([WidgetAreas.PostSidebar]);
        row.Read().HideWidgets.ShouldBe(["w1"]);

        row.Save(1, new PostChoices([], ["w2"]), "user-2", _clock.Now);

        row.Version.ShouldBe(2);
        row.UpdatedBy.ShouldBe("user-2");
        row.Read().HideAreas.ShouldBeEmpty();
    }

    [Fact]
    public void ASaveBasedOnAnOldVersionIsRefused()
    {
        var row = PostOverride.Create("p1", new PostChoices([WidgetAreas.PostSidebar], []), "user-1", _clock.Now);
        row.Save(1, new PostChoices([], ["w1"]), "user-1", _clock.Now);

        Should.Throw<DomainException>(() => row.Save(1, PostChoices.None, "user-1", _clock.Now));
    }
}
