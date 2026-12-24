using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Common;

/// <summary>
/// A published release of Browser Picker.
/// </summary>
/// <param name="Version">The version in the release's tag.</param>
/// <param name="Page">The release's page on GitHub.</param>
public sealed record PublishedRelease(Version Version, Uri Page)
{
	/// <summary>
	/// Whether this release is newer than the installed version. Unset parts count as zero, so 3.2.6 and the
	/// assembly version 3.2.6.0 are the same.
	/// </summary>
	public bool IsNewerThan(Version? installed) => installed != null && WithAllParts(Version) > WithAllParts(installed);

	private static Version WithAllParts(Version version) =>
		new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
}

/// <summary>
/// Asks GitHub for the latest release of Browser Picker, when the user turned that on. The request says nothing
/// about the user, the computer or the installed version; versions are compared here.
/// </summary>
public sealed class UpdateCheck(HttpClient client, ILogger logger)
{
	/// <summary>
	/// The latest full release. GitHub leaves out drafts and pre-releases:
	/// https://docs.github.com/en/rest/releases/releases#get-the-latest-release
	/// </summary>
	public static readonly Uri LatestReleaseEndpoint = new(
		"https://api.github.com/repos/mortenn/BrowserPicker/releases/latest"
	);

	private const string ReleasePagePrefix = "https://github.com/mortenn/BrowserPicker/releases/";

	// Redirects are not followed, so only the disclosed host is ever contacted.
	private static readonly HttpClient SharedClient = new(new HttpClientHandler { AllowAutoRedirect = false })
	{
		Timeout = TimeSpan.FromSeconds(10),
	};

	public UpdateCheck(ILogger logger)
		: this(SharedClient, logger) { }

	/// <summary>
	/// Whether the settings allow the request: the check is turned on and network access is not turned off.
	/// </summary>
	public static bool IsAllowed(IApplicationSettings settings) =>
		settings is { CheckForUpdates: true, DisableNetworkAccess: false };

	/// <summary>
	/// The latest release, or null when the settings don't allow asking or GitHub gave no usable answer.
	/// </summary>
	public async Task<PublishedRelease?> GetLatestReleaseAsync(
		IApplicationSettings settings,
		CancellationToken cancellationToken
	)
	{
		if (!IsAllowed(settings))
		{
			return null;
		}

		try
		{
			using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseEndpoint);
			// GitHub rejects requests without a User-Agent. The app's version is left out on purpose.
			request.Headers.Add("User-Agent", "BrowserPicker");
			request.Headers.Add("Accept", "application/vnd.github+json");
			using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
			if (!response.IsSuccessStatusCode)
			{
				logger.LogUpdateCheckFailed($"HTTP status {(int)response.StatusCode}");
				return null;
			}

			var release = Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
			if (release == null)
			{
				logger.LogUpdateCheckFailed("unexpected answer");
			}
			return release;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogUpdateCheckFailed("timeout");
			return null;
		}
		catch (HttpRequestException exception)
		{
			// Only the kind of error: the message can name the user's proxy server.
			logger.LogUpdateCheckFailed(exception.HttpRequestError.ToString());
			return null;
		}
	}

	/// <summary>
	/// Reads GitHub's description of a release. Null when it isn't one, its tag isn't a version, or its page is
	/// not a release page of this repository.
	/// </summary>
	public static PublishedRelease? Parse(string json)
	{
		try
		{
			using var document = JsonDocument.Parse(json);
			return
				ParseVersion(GetString(document.RootElement, "tag_name")) is { } version
				&& ParseReleasePage(GetString(document.RootElement, "html_url")) is { } page
				? new PublishedRelease(version, page)
				: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary>
	/// Reads a version from a tag such as <c>v3.2.6</c>, without a suffix such as <c>-beta1</c> or <c>+sha</c>.
	/// </summary>
	private static Version? ParseVersion(string? tag)
	{
		var text = tag.AsSpan().Trim().TrimStart("vV");
		var suffix = text.IndexOfAny('-', '+');
		return Version.TryParse(suffix < 0 ? text : text[..suffix], out var version) ? version : null;
	}

	private static Uri? ParseReleasePage(string? url) =>
		Uri.TryCreate(url, UriKind.Absolute, out var page)
		&& page.AbsoluteUri.StartsWith(ReleasePagePrefix, StringComparison.OrdinalIgnoreCase)
			? page
			: null;

	private static string? GetString(JsonElement element, string name) =>
		element.ValueKind == JsonValueKind.Object
		&& element.TryGetProperty(name, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
}
