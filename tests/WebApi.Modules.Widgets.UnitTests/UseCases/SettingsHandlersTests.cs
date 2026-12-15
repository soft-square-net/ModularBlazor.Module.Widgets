using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.UseCases;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Events;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;
using Microsoft.Extensions.Options;

namespace soft.square.net.WebApi.Modules.Widgets.UnitTests.UseCases;

/// <summary>The settings use cases over substituted repositories and platform contracts: no database, no host.</summary>
public class SettingsHandlersTests
{
    private readonly IRepository<WidgetsPolicy> _policies = Substitute.For<IRepository<WidgetsPolicy>>();
    private readonly IReadRepository<WidgetsPolicy> _reader = Substitute.For<IReadRepository<WidgetsPolicy>>();
    private readonly IWidgetsHistory _history = Substitute.For<IWidgetsHistory>();
    private readonly IAccessScopes _access = Substitute.For<IAccessScopes>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SaveWidgetsSettingsHandler Save() => new(_policies, _access, _events, new TestTenant("acme"), _clock);

    private WidgetsPolicy Stored(int versions = 1)
    {
        var policy = WidgetsPolicy.Create(WidgetSettings.Starter(), "user-0", _clock.Now, null);
        for (var i = 1; i < versions; i++) policy.Save(i, WidgetSettings.Starter(), "user-0", _clock.Now, null);
        _policies.FirstOrDefaultAsync(Arg.Any<ISpecification<WidgetsPolicy>>(), Arg.Any<CancellationToken>()).Returns(policy);
        return policy;
    }

    [Fact]
    public async Task SaveNeedsASignedInCaller()
    {
        var result = await Save().Handle(new SaveWidgetsSettingsCommand(0, WidgetSettings.Starter(), null), Ct);

        result.Status.ShouldBe(ResultStatus.Unauthorized);
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!);
    }

    [Fact]
    public async Task SaveRefusesInvalidSettingsWithEveryProblem()
    {
        _access.UserId.Returns("user-1");
        var bad = new WidgetSettings
        {
            Areas = new Dictionary<string, IReadOnlyList<Widget>>
            {
                ["nowhere"] = [],
                [WidgetAreas.HomeSidebar] = [new Widget { Id = "w1", Type = "carousel" }]
            }
        };

        var result = await Save().Handle(new SaveWidgetsSettingsCommand(0, bad, null), Ct);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Count().ShouldBe(2);
        await _policies.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
    }

    [Fact]
    public async Task TheFirstSaveCreatesVersionOneAndPublishesTheEvent()
    {
        _access.UserId.Returns("user-1");

        var result = await Save().Handle(new SaveWidgetsSettingsCommand(0, WidgetSettings.Starter(), "first"), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(1);
        result.Value.UpdatedBy.ShouldBe("user-1");
        result.Value.Areas.Count.ShouldBe(3);
        await _policies.Received(1).AddAsync(Arg.Is<WidgetsPolicy>(p => p.Version == 1), Ct);
        _events.Received(1).Publish("widgets.changed.v1", Arg.Is<object>(d => d is WidgetsChanged && ((WidgetsChanged)d).Tenant == "acme" && ((WidgetsChanged)d).Version == 1),
            "widgets:settings");
    }

    [Fact]
    public async Task ASaveBasedOnTheCurrentVersionIsTheNextVersion()
    {
        _access.UserId.Returns("user-1");
        var policy = Stored(versions: 2);

        var result = await Save().Handle(new SaveWidgetsSettingsCommand(2, new WidgetSettings(), null), Ct);

        result.Value.Version.ShouldBe(3);
        policy.Version.ShouldBe(3);
        await _policies.Received(1).UpdateAsync(policy, Ct);
        _events.Received(1).Publish("widgets.changed.v1", Arg.Is<object>(d => ((WidgetsChanged)d).Version == 3), "widgets:settings");
    }

    [Fact]
    public async Task AStaleSaveIsAConflictAndPublishesNothing()
    {
        _access.UserId.Returns("user-1");
        Stored(versions: 2);

        var result = await Save().Handle(new SaveWidgetsSettingsCommand(1, new WidgetSettings(), null), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.Single().ShouldContain("you had version 1, they are now 2");
        await _policies.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!);
    }

    [Fact]
    public async Task ASaveOverTheStarterMustBeBasedOnVersionZero()
    {
        _access.UserId.Returns("user-1");

        var result = await Save().Handle(new SaveWidgetsSettingsCommand(4, WidgetSettings.Starter(), null), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task RestoreSavesTheOldVersionAgainAsTheNewestWithItsNote()
    {
        _access.UserId.Returns("user-1");
        var policy = Stored(versions: 3);
        var old = new WidgetSettings { Areas = new Dictionary<string, IReadOnlyList<Widget>> { [WidgetAreas.HomeSidebar] = [new Widget { Id = "old", Type = WidgetTypes.Latest }] } };
        _history.GetAsync(1, Arg.Any<CancellationToken>()).Returns(WidgetsSettingsDto.Of(1, old, _clock.Now, "user-0"));

        var result = await new RestoreWidgetsVersionHandler(_policies, _history, _access, _events, new TestTenant("acme"), _clock)
            .Handle(new RestoreWidgetsVersionCommand(1), Ct);

        result.Value.Version.ShouldBe(4);
        result.Value.Areas[WidgetAreas.HomeSidebar].Single().Id.ShouldBe("old");
        policy.Versions.Last().Comment.ShouldBe("Restored from version 1.");
        _events.Received(1).Publish("widgets.changed.v1", Arg.Is<object>(d => ((WidgetsChanged)d).Version == 4), "widgets:settings");
    }

    [Fact]
    public async Task RestoreOfAMissingVersionIsNotFound()
    {
        _access.UserId.Returns("user-1");
        Stored();
        _history.GetAsync(9, Arg.Any<CancellationToken>()).Returns((WidgetsSettingsDto?)null);

        var result = await new RestoreWidgetsVersionHandler(_policies, _history, _access, _events, new TestTenant(), _clock)
            .Handle(new RestoreWidgetsVersionCommand(9), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task TheSettingsAreTheStarterUntilTheFirstSave()
    {
        var reader = new WidgetsSettingsReader(_reader);
        var handlers = new SettingsQueryHandlers(reader, _history, Options.Create(new WidgetsOptions()));

        var result = await handlers.Handle(new GetWidgetsSettingsQuery(), Ct);

        result.Value.Version.ShouldBe(0);
        result.Value.UpdatedBy.ShouldBeNull();
        result.Value.Areas.ContainsKey(WidgetAreas.PostAfterBody).ShouldBeTrue();
    }

    [Fact]
    public async Task TheHistoryPageSizeIsCapped()
    {
        var handlers = new SettingsQueryHandlers(new WidgetsSettingsReader(_reader), _history, Options.Create(new WidgetsOptions { MaxPageSize = 50 }));
        _history.ListAsync(1, 50, Arg.Any<CancellationToken>()).Returns(new WidgetsVersionPage([], 1, 50, 0));

        var result = await handlers.Handle(new ListWidgetsHistoryQuery(0, 1000), Ct);

        result.IsSuccess.ShouldBeTrue();
        await _history.Received(1).ListAsync(1, 50, Ct);
    }
}
