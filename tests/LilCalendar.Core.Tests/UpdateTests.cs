using System.Net;
using LilCalendar.Core.Updates;

namespace LilCalendar.Core.Tests;

public class UpdateTests
{
    private const string Repository = "owner/repo";

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static GitHubReleaseClient Client(StubHandler handler) => new(new HttpClient(handler), Repository);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    [Theory]
    [InlineData("v1.0.12", "1.0.12")]
    [InlineData("1.0.12", "1.0.12")]
    [InlineData("V2.1", "2.1.0")]
    [InlineData("1.0.12.7", "1.0.12")]
    [InlineData("1.0.12-beta", null)]
    [InlineData("release", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParsesReleaseTags(string? tag, string? expected) =>
        Assert.Equal(expected, ReleaseInfo.ParseTag(tag)?.ToString());

    [Theory]
    [InlineData("1.0.13", "1.0.12.0", true)]
    [InlineData("1.0.12", "1.0.12.0", false)]
    [InlineData("1.0.12", "1.0.13.0", false)]
    [InlineData("1.1.0", "1.0.99.0", true)]
    public void ComparesMajorMinorAndBuildOnly(string latest, string current, bool newer) =>
        Assert.Equal(newer, new ReleaseInfo(Version.Parse(latest), new Uri("https://github.com/")).IsNewerThan(Version.Parse(current)));

    [Fact]
    public async Task ReadsTheLatestRelease()
    {
        var handler = new StubHandler(_ => Json("""{ "tag_name": "v1.0.12", "html_url": "https://github.com/owner/repo/releases/tag/v1.0.12" }"""));

        var release = await Client(handler).GetLatestAsync(CancellationToken.None);

        Assert.Equal(new Version(1, 0, 12), release?.Version);
        Assert.Equal("https://github.com/owner/repo/releases/tag/v1.0.12", release?.PageUrl.AbsoluteUri);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.github.com/repos/owner/repo/releases/latest", request.RequestUri?.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://github.com/owner/repo/releases/tag/v1.0.12")]
    [InlineData("https://example.com/download")]
    [InlineData("not a link")]
    public async Task OpensOnlyGitHubPages(string link)
    {
        var handler = new StubHandler(_ => Json($$"""{ "tag_name": "v1.0.12", "html_url": "{{link}}" }"""));

        var release = await Client(handler).GetLatestAsync(CancellationToken.None);

        Assert.Equal("https://github.com/owner/repo/releases", release?.PageUrl.AbsoluteUri);
    }

    [Fact]
    public async Task TreatsNotFoundAsNoReleases()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await Client(handler).GetLatestAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReportsServerErrors()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<UpdateCheckException>(() => Client(handler).GetLatestAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReportsNetworkFailures()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("offline"));

        var ex = await Assert.ThrowsAsync<UpdateCheckException>(() => Client(handler).GetLatestAsync(CancellationToken.None));
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Theory]
    [InlineData("""{ "tag_name": "nightly" }""")]
    [InlineData("""{ "name": "No tag" }""")]
    [InlineData("<html>")]
    public async Task ReportsUnreadableReleases(string body)
    {
        var handler = new StubHandler(_ => Json(body));

        await Assert.ThrowsAsync<UpdateCheckException>(() => Client(handler).GetLatestAsync(CancellationToken.None));
    }
}
