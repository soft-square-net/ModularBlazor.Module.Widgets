using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Events;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Overrides;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The per-post overrides over substituted repositories: no database, no host. The starter's widgets are the known ids.</summary>
public class PostOverrideHandlersTests
{
    private readonly IRepository<PostOverride> _overrides = Substitute.For<IRepository<PostOverride>>();
    private readonly IReadRepository<WidgetsPolicy> _policies = Substitute.For<IReadRepository<WidgetsPolicy>>();
    private readonly IAccessScopes _access = Substitute.For<IAccessScopes>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SavePostOverrideHandler Save() =>
        new(_overrides, new WidgetsSettingsReader(_policies), _access, _events, new TestTenant("acme"), _clock);

    private PostOverride Stored(string post = "p1", params string[] hiddenWidgets)
    {
        var row = PostOverride.Create(post, new PostChoices([], hiddenWidgets), "user-0", _clock.Now);
        _overrides.FirstOrDefaultAsync(Arg.Any<ISpecification<PostOverride>>(), Arg.Any<CancellationToken>()).Returns(row);
        return row;
    }

    [Fact]
    public async Task SaveNeedsASignedInCaller()
    {
        var result = await Save().Handle(new SavePostOverrideCommand("p1", 0, [WidgetAreas.PostSidebar], null), Ct);

        result.Status.ShouldBe(ResultStatus.Unauthorized);
    }

    [Fact]
    public async Task SaveRefusesANonPostAreaAndABlankPostId()
    {
        _access.UserId.Returns("user-1");

        (await Save().Handle(new SavePostOverrideCommand("p1", 0, [WidgetAreas.HomeSidebar], null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Save().Handle(new SavePostOverrideCommand(" ", 0, [WidgetAreas.PostSidebar], null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        await _overrides.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
    }

    [Fact]
    public async Task TheFirstSaveCreatesVersionOneKeepsOnlyKnownWidgetsAndPublishesTheEvent()
    {
        _access.UserId.Returns("user-1");

        var result = await Save().Handle(new SavePostOverrideCommand("p1", 0, [WidgetAreas.PostSidebar], ["latest-post", "deleted-long-ago"]), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(1);
        result.Value.HideAreas.ShouldBe([WidgetAreas.PostSidebar]);
        result.Value.HideWidgets.ShouldBe(["latest-post"]);
        await _overrides.Received(1).AddAsync(Arg.Is<PostOverride>(o => o.PostPublicId == "p1"), Ct);
        _events.Received(1).Publish(WidgetsEventTypes.Changed, Arg.Is<WidgetsChanged>(e => e.Tenant == "acme" && e.PostPublicId == "p1" && e.Version == 0), WidgetsEventTypes.Subject);
    }

    [Fact]
    public async Task ASaveBasedOnAnOldVersionIsAConflict()
    {
        _access.UserId.Returns("user-1");
        Stored();

        var result = await Save().Handle(new SavePostOverrideCommand("p1", 0, [WidgetAreas.PostSidebar], null), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!);
    }

    [Fact]
    public async Task SavingNothingHiddenRemovesTheRowAndTellsSite()
    {
        _access.UserId.Returns("user-1");
        var row = Stored(hiddenWidgets: "latest-post");

        var result = await Save().Handle(new SavePostOverrideCommand("p1", 1, [], []), Ct);

        result.Value.Version.ShouldBe(0);
        await _overrides.Received(1).DeleteAsync(row, Ct);
        _events.Received(1).Publish(WidgetsEventTypes.Changed, Arg.Any<WidgetsChanged>(), WidgetsEventTypes.Subject);
    }

    [Fact]
    public async Task SavingNothingForAPostWithoutARowDoesNothing()
    {
        _access.UserId.Returns("user-1");

        var result = await Save().Handle(new SavePostOverrideCommand("p1", 0, [], ["no-such-widget"]), Ct);

        result.Value.Version.ShouldBe(0);
        await _overrides.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!);
    }

    [Fact]
    public async Task GetShowsVersionZeroForAPostWithNothingHidden()
    {
        var result = await new GetPostOverrideHandler(Substitute.For<IReadRepository<PostOverride>>()).Handle(new GetPostOverrideQuery("p9"), Ct);

        result.Value.ShouldBe(PostOverrideDto.None("p9"));
    }

    [Fact]
    public async Task DeleteIsSafeToRepeatAndPublishesOnlyWhenARowWent()
    {
        var handler = new DeletePostOverrideHandler(_overrides, new WidgetsSettingsReader(_policies), _events, new TestTenant("acme"));

        (await handler.Handle(new DeletePostOverrideCommand("p1"), Ct)).IsSuccess.ShouldBeTrue();
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!);

        var row = Stored();
        (await handler.Handle(new DeletePostOverrideCommand("p1"), Ct)).IsSuccess.ShouldBeTrue();

        await _overrides.Received(1).DeleteAsync(row, Ct);
        _events.Received(1).Publish(WidgetsEventTypes.Changed, Arg.Is<WidgetsChanged>(e => e.PostPublicId == "p1"), WidgetsEventTypes.Subject);
    }
}
