using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Widgets.Core.Settings;
using soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data;
using soft.square.net.WebApi.Modules.Widgets.UseCases.Settings;

namespace soft.square.net.WebApi.Modules.Widgets.IntegrationTests.Data;

/// <summary>The module's mapping through the platform's repositories, on a real database (SQLite in memory).</summary>
public sealed class WidgetsDataTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    private readonly WidgetsDatabase _database = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _database.Dispose();

    private static WidgetSettings Settings(string id) => new()
    {
        Areas = new Dictionary<string, IReadOnlyList<Widget>>
        {
            [WidgetAreas.HomeSidebar] = [new Widget { Id = id, Type = WidgetTypes.Latest, Title = new Dictionary<string, string> { ["ar"] = "آخر الأخبار" } }]
        }
    };

    private async Task SaveFirstAsync(string tenant = "acme", string id = "w1")
    {
        await using var context = _database.For(tenant);
        await new EfRepository<WidgetsPolicy>(context).AddAsync(WidgetsPolicy.Create(Settings(id), "user-1", Now, "first"), Ct);
    }

    [Fact]
    public async Task StoresThePolicyWithItsFirstVersionAndTheArabicSettings()
    {
        await SaveFirstAsync();

        await using var context = _database.For("acme");
        var policy = await new EfRepository<WidgetsPolicy>(context).FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), Ct);

        policy.ShouldNotBeNull();
        policy.TenantId.ShouldBe("acme");
        policy.Version.ShouldBe(1);
        policy.Read().Areas[WidgetAreas.HomeSidebar].Single().Title["ar"].ShouldBe("آخر الأخبار");
        (await context.PolicyVersions.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task EachTenantSeesItsOwnWidgetsOnly()
    {
        await SaveFirstAsync("acme", "acme-widget");
        await SaveFirstAsync("globex", "globex-widget");

        await using var acme = _database.For("acme");
        var reader = new WidgetsSettingsReader(new EfRepository<WidgetsPolicy>(acme));
        (await reader.CurrentAsync(Ct)).Areas[WidgetAreas.HomeSidebar].Single().Id.ShouldBe("acme-widget");

        await using var other = _database.For("initech");
        (await new WidgetsSettingsReader(new EfRepository<WidgetsPolicy>(other)).CurrentAsync(Ct)).Version.ShouldBe(0); // the starter
    }

    [Fact]
    public async Task ANewVersionAddsARowAndTheHistoryListsNewestFirst()
    {
        await SaveFirstAsync();
        await using (var context = _database.For("acme"))
        {
            var policies = new EfRepository<WidgetsPolicy>(context);
            var policy = (await policies.FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), Ct))!;
            policy.Save(1, Settings("w2"), "user-2", Now.AddHours(1), "second");
            await policies.UpdateAsync(policy, Ct);
        }

        await using var read = _database.For("acme");
        var history = new WidgetsHistory(read);
        var page = await history.ListAsync(1, 10, Ct);

        page.Total.ShouldBe(2);
        page.Items.Select(v => (v.Version, v.SavedBy, v.Comment)).ShouldBe([(2, "user-2", "second"), (1, "user-1", "first")]);
        (await history.GetAsync(1, Ct))!.Areas[WidgetAreas.HomeSidebar].Single().Id.ShouldBe("w1");
        (await history.GetAsync(2, Ct))!.Areas[WidgetAreas.HomeSidebar].Single().Id.ShouldBe("w2");
        (await history.GetAsync(3, Ct)).ShouldBeNull();
        (await new WidgetsHistory(_database.For("globex")).ListAsync(1, 10, Ct)).Total.ShouldBe(0);
        (await new WidgetsSettingsReader(new EfRepository<WidgetsPolicy>(read)).CurrentAsync(Ct)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task TheHistoryPagesByVersion()
    {
        await SaveFirstAsync();
        await using (var context = _database.For("acme"))
        {
            var policies = new EfRepository<WidgetsPolicy>(context);
            var policy = (await policies.FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), Ct))!;
            for (var v = 1; v <= 4; v++) policy.Save(v, Settings($"w{v}"), "user-1", Now.AddMinutes(v), null);
            await policies.UpdateAsync(policy, Ct);
        }

        await using var read = _database.For("acme");
        var second = await new WidgetsHistory(read).ListAsync(2, 2, Ct);

        second.Total.ShouldBe(5);
        second.Items.Select(v => v.Version).ShouldBe([3, 2]);
    }

    [Fact]
    public async Task TwoSavesBasedOnTheSameVersionCannotBothWin()
    {
        await SaveFirstAsync();

        await using var first = _database.For("acme");
        await using var second = _database.For("acme");
        var mine = (await new EfRepository<WidgetsPolicy>(first).FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), Ct))!;
        var theirs = (await new EfRepository<WidgetsPolicy>(second).FirstOrDefaultAsync(new TrackedWidgetsPolicySpec(), Ct))!;

        mine.Save(1, Settings("mine"), "user-1", Now, null);
        await new EfRepository<WidgetsPolicy>(first).UpdateAsync(mine, Ct);

        theirs.Save(1, Settings("theirs"), "user-2", Now, null);
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => new EfRepository<WidgetsPolicy>(second).UpdateAsync(theirs, Ct));
    }

    [Fact]
    public async Task ATenantHasOnePolicy()
    {
        await SaveFirstAsync();

        await Should.ThrowAsync<DbUpdateException>(() => SaveFirstAsync());
    }

    [Fact]
    public async Task SaveAndRestoreThroughTheHandlersOnTheRealRepository()
    {
        var access = Substitute.For<IAccessScopes>();
        access.UserId.Returns("user-9");
        var events = Substitute.For<IIntegrationEvents>();

        async Task<WidgetsSettingsDto> SaveAsync(int basedOn, WidgetSettings settings)
        {
            await using var context = _database.For("acme");
            var save = new SaveWidgetsSettingsHandler(new EfRepository<WidgetsPolicy>(context), access, events, new FakeTenant("acme"), TimeProvider.System);
            return (await save.Handle(new SaveWidgetsSettingsCommand(basedOn, settings, null), Ct)).Value;
        }

        (await SaveAsync(0, Settings("a"))).Version.ShouldBe(1);
        (await SaveAsync(1, Settings("b"))).Version.ShouldBe(2);

        await using (var context = _database.For("acme"))
        {
            var restore = new RestoreWidgetsVersionHandler(new EfRepository<WidgetsPolicy>(context), new WidgetsHistory(context), access, events,
                new FakeTenant("acme"), TimeProvider.System);
            var restored = (await restore.Handle(new RestoreWidgetsVersionCommand(1), Ct)).Value;
            restored.Version.ShouldBe(3);
            restored.Areas[WidgetAreas.HomeSidebar].Single().Id.ShouldBe("a");
        }

        await using var read = _database.For("acme");
        var page = await new WidgetsHistory(read).ListAsync(1, 10, Ct);
        page.Items.Select(v => v.Version).ShouldBe([3, 2, 1]);
        page.Items[0].Comment.ShouldBe("Restored from version 1.");
        events.Received(3).Publish("widgets.changed.v1", Arg.Any<object>(), "widgets:settings");
    }

    private sealed class FakeTenant(string id) : ITenantContext
    {
        public TenantInfo? Tenant { get; } = new(id, id, TenantStatus.Active, [], "", "");
        public string? ResolvedBy => "test";
    }

    [Fact]
    public async Task StoresAPostsChoicesOncePerTenantAndPostAndKeepsTenantsApart()
    {
        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<PostOverride>(context);
            await repo.AddAsync(PostOverride.Create("p1", new PostChoices([WidgetAreas.PostSidebar], ["w1"]), "user-1", Now), Ct);
            await repo.AddAsync(PostOverride.Create("p2", new PostChoices([], ["w2"]), "user-1", Now), Ct);
        }
        await using (var other = _database.For("globex"))
            await new EfRepository<PostOverride>(other).AddAsync(PostOverride.Create("p1", new PostChoices([WidgetAreas.PostAfterBody], []), "user-9", Now), Ct);

        await using var acme = _database.For("acme");
        var found = await new EfRepository<PostOverride>(acme).FirstOrDefaultAsync(new PostOverrideSpec("p1", tracked: false), Ct);

        found.ShouldNotBeNull();
        found.TenantId.ShouldBe("acme");
        found.Read().HideAreas.ShouldBe([WidgetAreas.PostSidebar]);
        found.Read().HideWidgets.ShouldBe(["w1"]);
        (await acme.PostOverrides.CountAsync(Ct)).ShouldBe(2);
    }

    [Fact]
    public async Task APostsChoicesCanBeSavedAgainAndDeleted()
    {
        await using (var context = _database.For("acme"))
            await new EfRepository<PostOverride>(context).AddAsync(PostOverride.Create("p1", new PostChoices([WidgetAreas.PostSidebar], []), "user-1", Now), Ct);

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<PostOverride>(context);
            var row = await repo.FirstOrDefaultAsync(new PostOverrideSpec("p1", tracked: true), Ct);
            row!.Save(1, new PostChoices([], ["w1"]), "user-2", Now);
            await repo.UpdateAsync(row, Ct);
        }

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<PostOverride>(context);
            var row = await repo.FirstOrDefaultAsync(new PostOverrideSpec("p1", tracked: true), Ct);
            row!.Version.ShouldBe(2);
            row.Read().HideWidgets.ShouldBe(["w1"]);
            await repo.DeleteAsync(row, Ct);
        }

        await using var last = _database.For("acme");
        (await last.PostOverrides.CountAsync(Ct)).ShouldBe(0);
    }
}
