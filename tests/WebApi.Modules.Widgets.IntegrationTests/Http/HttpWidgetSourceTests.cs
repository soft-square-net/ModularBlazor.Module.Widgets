using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Widgets.Infrastructure.Http;
using soft.square.net.WebApi.Modules.Widgets.UseCases;

namespace soft.square.net.WebApi.Modules.Widgets.IntegrationTests.Http;

/// <summary>The source of the list widgets against a stubbed gateway: the URLs, the tenant header, and every way it can fail.</summary>
public sealed class HttpWidgetSourceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Gateway(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Url, string? Tenant)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.RequestUri!.PathAndQuery, request.Headers.TryGetValues("X-Tenant", out var v) ? v.Single() : null));
            return Task.FromResult(answer(request));
        }
    }

    private sealed class StubTenant(string id) : ITenantContext
    {
        public TenantInfo? Tenant { get; } = new(id, id, TenantStatus.Active, [], "", "");
        public string? ResolvedBy => "test";
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpWidgetSource Source(Gateway gateway, string? baseUrl = "http://gateway.test", int timeout = 5) =>
        new(new HttpClient(gateway), new StubTenant("acme"), Options.Create(new WidgetsOptions { ApiBaseUrl = baseUrl ?? "", RequestTimeoutSeconds = timeout }));

    private const string ContentList = """
        { "page": 1, "pageSize": 6, "total": 3, "items": [
          { "publicId": "p1", "title": "الخبر الأول", "summary": "s", "firstPublishedAt": "2026-12-15T08:00:00Z", "path": "/ar/news/2026/12/15/first" },
          { "publicId": "p2", "title": "الخبر الثاني", "path": "/ar/news/2026/12/15/second" },
          { "publicId": "p3", "title": "Bad link", "path": "javascript:alert(1)" },
          { "publicId": "p4", "title": "", "path": "/ar/news/empty-title" } ] }
        """;

    [Fact]
    public async Task LatestAsksContentForTheLanguageAndTenantAndKeepsTheSafeLinks()
    {
        var gateway = new Gateway(_ => Json(ContentList));

        var links = await Source(gateway).LatestAsync("ar", null, 5, null, Ct);

        gateway.Requests.ShouldBe([("/api/content/public/lists/ar?page=1&pageSize=5", "acme")]);
        links!.Select(l => (l.Title, l.Href)).ShouldBe([("الخبر الأول", "/ar/news/2026/12/15/first"), ("الخبر الثاني", "/ar/news/2026/12/15/second")]);
    }

    [Fact]
    public async Task ASectionTermNarrowsTheList_AndTheCurrentPostIsLeftOut()
    {
        var gateway = new Gateway(_ => Json(ContentList));

        var links = await Source(gateway).LatestAsync("ar", "politics", 1, "p1", Ct);

        gateway.Requests.Single().Url.ShouldBe("/api/content/public/lists/ar/terms/politics?page=1&pageSize=2"); // one more, for the post itself
        links!.Select(l => l.Title).ShouldBe(["الخبر الثاني"]);
    }

    [Fact]
    public async Task RelatedUsesSeoWhenItAnswers_AndAddsTheLanguageFolder()
    {
        var gateway = new Gateway(_ => Json("""
            [ { "postId": "1", "publicId": "p2", "title": "مقال ذو صلة", "url": "/news/2026/12/14/related", "pinned": true },
              { "postId": "2", "publicId": "p3", "title": "Already there", "url": "/ar/news/x" },
              { "postId": "3", "publicId": "p9", "title": "The post itself", "url": "/news/self" } ]
            """));

        var links = await Source(gateway).RelatedAsync("ar", "p9", "politics", 3, Ct);

        gateway.Requests.Single().Url.ShouldBe("/api/seo/related?post=p9&limit=3&culture=ar&section=politics");
        links!.Select(l => (l.Title, l.Href)).ShouldBe([("مقال ذو صلة", "/ar/news/2026/12/14/related"), ("Already there", "/ar/news/x")]);
    }

    [Theory]
    [InlineData(404)] // Seo is not installed
    [InlineData(401)] // an unmapped /api route answers with the authentication challenge
    [InlineData(503)]
    public async Task RelatedFallsBackToTheNewestOfTheSectionWhenSeoDoesNotAnswer(int seoStatus)
    {
        var gateway = new Gateway(r => r.RequestUri!.AbsolutePath.StartsWith("/api/seo/") ? Json("{}", (HttpStatusCode)seoStatus) : Json(ContentList));

        var links = await Source(gateway).RelatedAsync("ar", "p1", "politics", 5, Ct);

        gateway.Requests.Select(r => r.Url).ShouldBe(["/api/seo/related?post=p1&limit=5&culture=ar&section=politics",
                                                      "/api/content/public/lists/ar/terms/politics?page=1&pageSize=6"]);
        links!.Select(l => l.Title).ShouldBe(["الخبر الثاني"]); // not the post itself
    }

    [Fact]
    public async Task RelatedFallsBackWhenSeoHasNothing()
    {
        var gateway = new Gateway(r => r.RequestUri!.AbsolutePath.StartsWith("/api/seo/") ? Json("[]") : Json(ContentList));

        (await Source(gateway).RelatedAsync("ar", "p9", null, 5, Ct))!.Count.ShouldBe(2);

        gateway.Requests.Last().Url.ShouldBe("/api/content/public/lists/ar?page=1&pageSize=6");
    }

    [Fact]
    public async Task RelatedFallsBackToAllPostsWhenTheSectionGivesNone()
    {
        // The page names a section Content does not know as a term (404), then the list of all answers.
        var gateway = new Gateway(r => r.RequestUri!.AbsolutePath.StartsWith("/api/seo/") ? Json("[]")
            : r.RequestUri.AbsolutePath.Contains("/terms/") ? Json("{}", HttpStatusCode.NotFound) : Json(ContentList));

        var links = await Source(gateway).RelatedAsync("ar", "p1", "7b0f3f6e-0c1a-4a52-9d8e-1f0000000001", 5, Ct);

        gateway.Requests.Last().Url.ShouldBe("/api/content/public/lists/ar?page=1&pageSize=6");
        links!.Select(l => l.Title).ShouldBe(["الخبر الثاني"]);
    }

    [Theory]
    [InlineData(404)]
    [InlineData(500)]
    [InlineData(401)]
    public async Task ASourceThatRefusesIsNull(int status) =>
        (await Source(new Gateway(_ => Json("{}", (HttpStatusCode)status))).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();

    [Fact]
    public async Task AnAnswerThatIsNotUnderstoodIsNull()
    {
        (await Source(new Gateway(_ => Json("not json"))).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();
        (await Source(new Gateway(_ => Json("[1,2]"))).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();
        (await Source(new Gateway(_ => Json("null"))).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://gateway.test")]
    public async Task WithoutAUsableBaseAddressNothingIsCalled(string baseUrl)
    {
        var gateway = new Gateway(_ => Json(ContentList));

        (await Source(gateway, baseUrl).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();
        gateway.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnUnreachableGatewayIsNull()
    {
        var gateway = new Gateway(_ => throw new HttpRequestException("connection refused"));

        (await Source(gateway).LatestAsync("ar", null, 5, null, Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task ASlowGatewayTimesOutToNull()
    {
        var slow = new SlowHandler();

        var result = await new HttpWidgetSource(new HttpClient(slow), new StubTenant("acme"),
            Options.Create(new WidgetsOptions { ApiBaseUrl = "http://gateway.test", RequestTimeoutSeconds = 1 })).LatestAsync("ar", null, 5, null, Ct);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task ACallerThatCancelsStillCancels()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => new HttpWidgetSource(new HttpClient(new SlowHandler()), new StubTenant("acme"),
            Options.Create(new WidgetsOptions { ApiBaseUrl = "http://gateway.test" })).LatestAsync("ar", null, 5, null, cancelled.Token));
    }

    [Theory]
    [InlineData("/news/a", "ar", "/ar/news/a")]
    [InlineData("/ar/news/a", "ar", "/ar/news/a")]
    [InlineData("/AR/news/a", "ar", "/AR/news/a")]
    [InlineData("/arctic/news", "ar", "/ar/arctic/news")]
    [InlineData("https://example.com/a", "ar", "https://example.com/a")]
    [InlineData(null, "ar", null)]
    public void SeoAddressesGetTheLanguageFolder(string? url, string language, string? expected) =>
        HttpWidgetSource.SitePath(url, language).ShouldBe(expected);

    private sealed class SlowHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
