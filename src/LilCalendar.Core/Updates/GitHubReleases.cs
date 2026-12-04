using System.Net;
using System.Text.Json;

namespace LilCalendar.Core.Updates;

/// <summary>A published release: its version (major.minor.build) and the page people download it from.</summary>
public sealed record ReleaseInfo(Version Version, Uri PageUrl)
{
    public bool IsNewerThan(Version current) => Normalize(Version) > Normalize(current);

    /// <summary>Compares major.minor.build only, so 1.0.12 and 1.0.12.0 are the same version.</summary>
    public static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));

    /// <summary>Reads a release tag such as <c>v1.0.12</c> or <c>1.0.12</c>; anything else (for example a prerelease suffix) is null.</summary>
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        return Version.TryParse(text, out var version) ? Normalize(version) : null;
    }
}

/// <summary>The update check couldn't be completed, for example because the device is offline.</summary>
public sealed class UpdateCheckException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>Looks up the latest published release of a GitHub repository.</summary>
public sealed class GitHubReleaseClient(HttpClient http, string repository)
{
    public Uri ReleasesPage { get; } = new($"https://github.com/{repository}/releases");

    /// <summary>
    /// Returns the latest release, or null when none has been published. GitHub leaves out drafts and
    /// prereleases, and also answers "not found" for a private repository.
    /// </summary>
    /// <exception cref="UpdateCheckException">The check failed; try again later.</exception>
    public async Task<ReleaseInfo?> GetLatestAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repository}/releases/latest");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateCheckException($"GitHub answered {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return Parse(document.RootElement);
        }
        catch (HttpRequestException ex)
        {
            throw new UpdateCheckException("GitHub couldn't be reached.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdateCheckException("GitHub didn't answer in time.", ex);
        }
        catch (JsonException ex)
        {
            throw new UpdateCheckException("GitHub's answer couldn't be read.", ex);
        }
    }

    private ReleaseInfo Parse(JsonElement release)
    {
        if (release.ValueKind != JsonValueKind.Object
            || !release.TryGetProperty("tag_name", out var tag)
            || tag.ValueKind != JsonValueKind.String
            || ReleaseInfo.ParseTag(tag.GetString()) is not { } version)
        {
            throw new UpdateCheckException("The latest release doesn't have a version tag.");
        }

        // Only an https link on GitHub is opened; anything else falls back to the releases page.
        var page = release.TryGetProperty("html_url", out var html)
            && html.ValueKind == JsonValueKind.String
            && Uri.TryCreate(html.GetString(), UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps
            && url.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                ? url
                : ReleasesPage;

        return new ReleaseInfo(version, page);
    }
}
