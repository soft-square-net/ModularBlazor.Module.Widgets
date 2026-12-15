using soft.square.net.WebApi.Modules.Widgets.Core.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.Core;

public class WidgetsPolicyTests
{
    private static readonly DateTimeOffset Now = TestClock.Start;

    [Fact]
    public void TheFirstSaveIsVersionOneAndKeepsItsHistory()
    {
        var policy = WidgetsPolicy.Create(WidgetSettings.Starter(), "user-1", Now, "  first  ");

        policy.Version.ShouldBe(1);
        policy.UpdatedBy.ShouldBe("user-1");
        var version = policy.Versions.Single();
        version.Number.ShouldBe(1);
        version.Comment.ShouldBe("first");
        version.Read().Areas.Count.ShouldBe(3);
    }

    [Fact]
    public void EachSaveIsTheNextVersion()
    {
        var policy = WidgetsPolicy.Create(WidgetSettings.Starter(), "user-1", Now, null);

        var second = policy.Save(1, new WidgetSettings(), "user-2", Now.AddMinutes(1), "emptied");

        second.Number.ShouldBe(2);
        policy.Version.ShouldBe(2);
        policy.UpdatedBy.ShouldBe("user-2");
        policy.Read().Areas.ShouldBeEmpty();
        policy.Versions.Select(v => v.Number).ShouldBe([1, 2]);
    }

    [Fact]
    public void ASaveBasedOnAnOldVersionIsRefused()
    {
        var policy = WidgetsPolicy.Create(WidgetSettings.Starter(), "user-1", Now, null);
        policy.Save(1, new WidgetSettings(), "user-2", Now, null);

        var error = Should.Throw<DomainException>(() => policy.Save(1, WidgetSettings.Starter(), "user-3", Now, null));

        error.Message.ShouldContain("you had version 1, they are now 2");
    }

    [Fact]
    public void InvalidSettingsAreNeverSaved()
    {
        var bad = new WidgetSettings { Areas = new Dictionary<string, IReadOnlyList<Widget>> { ["nowhere"] = [] } };

        Should.Throw<DomainException>(() => WidgetsPolicy.Create(bad, "user-1", Now, null)).Message.ShouldContain("Unknown area");
    }

    [Fact]
    public void ASaveNeedsItsAuthor() =>
        Should.Throw<DomainException>(() => WidgetsPolicy.Create(WidgetSettings.Starter(), " ", Now, null));
}
