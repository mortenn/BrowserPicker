using System.Net;
using System.Net.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public class UpdateCheckTests
{
	private const string ReleasePage = "https://github.com/mortenn/BrowserPicker/releases/tag/v3.2.6";

	// The fields used here, as answered by the real endpoint.
	private const string Latest = $$"""
		{
		  "url": "https://api.github.com/repos/mortenn/BrowserPicker/releases/463684646",
		  "html_url": "{{ReleasePage}}",
		  "tag_name": "v3.2.6",
		  "name": "v3.2.6",
		  "draft": false,
		  "prerelease": false,
		  "assets": []
		}
		""";

	private static readonly SerializableSettings Enabled = new() { CheckForUpdates = true };

	[Fact]
	public void IsOffByDefaultAndSurvivesACopy()
	{
		Assert.False(new SerializableSettings().CheckForUpdates);
		Assert.True(new SerializableSettings(Enabled).CheckForUpdates);
	}

	[Fact]
	public void SecurityProfilesDoNotTurnItOn()
	{
		var settings = new SerializableSettings();

		settings.ApplySecurityOptions(SecurityOptions.EnableAll);

		Assert.False(settings.CheckForUpdates);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, true)]
	public async Task SendsNothingUnlessTheSettingsAllowIt(bool checkForUpdates, bool disableNetworkAccess)
	{
		var handler = new FakeHandler(HttpStatusCode.OK, Latest);
		var settings = new SerializableSettings
		{
			CheckForUpdates = checkForUpdates,
			DisableNetworkAccess = disableNetworkAccess,
		};

		var release = await Check(handler).GetLatestReleaseAsync(settings, TestContext.Current.CancellationToken);

		Assert.Null(release);
		Assert.Empty(handler.Requests);
	}

	[Fact]
	public async Task AsksGitHubWithoutIdentifyingTheUser()
	{
		var handler = new FakeHandler(HttpStatusCode.OK, Latest);

		var release = await Check(handler).GetLatestReleaseAsync(Enabled, TestContext.Current.CancellationToken);

		Assert.Equal(new PublishedRelease(new Version(3, 2, 6), new Uri(ReleasePage)), release);
		Assert.Equal(
			"""
			GET https://api.github.com/repos/mortenn/BrowserPicker/releases/latest
			User-Agent: BrowserPicker
			Accept: application/vnd.github+json
			""",
			Assert.Single(handler.Requests),
			ignoreLineEndingDifferences: true
		);
	}

	[Theory]
	[InlineData("v3.2.7", "3.2.6.0", true)]
	[InlineData("v3.10.0", "3.9.9.0", true)]
	[InlineData("V4.0", "3.2.6.0", true)]
	[InlineData("3.2.6.1", "3.2.6.0", true)]
	[InlineData("v3.2.7-beta1+0123abc", "3.2.6.0", true)]
	// A local build is an old version like any other.
	[InlineData("v3.2.6", "1.0.0.0", true)]
	[InlineData("v3.2.6", "3.2.6.0", false)]
	[InlineData("v3.2.6", "3.2.6", false)]
	[InlineData("v3.2.6.0", "3.2.6", false)]
	[InlineData("v3.2", "3.2.0.0", false)]
	[InlineData("v3.2.6-beta1", "3.2.6.0", false)]
	[InlineData("v3.2.6+0123abc", "3.2.6.0", false)]
	[InlineData("v3.2.6", "3.2.7.0", false)]
	[InlineData("v3.2.6", "3.10.0.0", false)]
	[InlineData("v3.2.6", null, false)]
	public void OnlyAHigherVersionIsNewer(string tag, string? installed, bool expected)
	{
		var release = UpdateCheck.Parse(Latest.Replace("\"tag_name\": \"v3.2.6\"", $"\"tag_name\": \"{tag}\""));

		Assert.NotNull(release);
		Assert.Equal(expected, release.IsNewerThan(installed == null ? null : Version.Parse(installed)));
	}

	[Theory]
	[InlineData("")]
	[InlineData("<html>")]
	[InlineData("null")]
	[InlineData("[]")]
	[InlineData("{}")]
	[InlineData($$"""{ "html_url": "{{ReleasePage}}" }""")]
	[InlineData($$"""{ "html_url": "{{ReleasePage}}", "tag_name": null }""")]
	[InlineData($$"""{ "html_url": "{{ReleasePage}}", "tag_name": 3.2 }""")]
	[InlineData($$"""{ "html_url": "{{ReleasePage}}", "tag_name": "nightly" }""")]
	[InlineData("""{ "tag_name": "v3.2.6" }""")]
	[InlineData("""{ "tag_name": "v3.2.6", "html_url": 1 }""")]
	public async Task UnexpectedAnswersAreIgnored(string json)
	{
		var handler = new FakeHandler(HttpStatusCode.OK, json);

		Assert.Null(await Check(handler).GetLatestReleaseAsync(Enabled, TestContext.Current.CancellationToken));
		Assert.Single(handler.Requests);
	}

	[Theory]
	[InlineData("https://example.com/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://github.com.example.com/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://github.com@example.com/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://user@github.com/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://github.com:8443/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("http://github.com/mortenn/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://github.com/someone/BrowserPicker/releases/tag/v3.2.6")]
	[InlineData("https://github.com/mortenn/BrowserPicker/releases/../../../someone/else")]
	[InlineData("https://github.com/mortenn/BrowserPicker/releases/%2e%2e/%2e%2e/%2e%2e/someone/else")]
	[InlineData("file:///C:/Windows/System32/calc.exe")]
	[InlineData("calc.exe")]
	public void OtherReleasePagesAreRejected(string page)
	{
		Assert.Null(UpdateCheck.Parse(Latest.Replace(ReleasePage, page)));
	}

	[Theory]
	[InlineData(HttpStatusCode.Moved)]
	[InlineData(HttpStatusCode.Forbidden)]
	[InlineData(HttpStatusCode.NotFound)]
	[InlineData(HttpStatusCode.TooManyRequests)]
	[InlineData(HttpStatusCode.ServiceUnavailable)]
	public async Task HttpErrorsAreIgnoredWithoutARetry(HttpStatusCode status)
	{
		// The body is a valid release, so only the status can be the reason.
		var handler = new FakeHandler(status, Latest);

		Assert.Null(await Check(handler).GetLatestReleaseAsync(Enabled, TestContext.Current.CancellationToken));
		Assert.Single(handler.Requests);
	}

	[Fact]
	public async Task BeingOfflineIsIgnored()
	{
		var handler = new FakeHandler((_, _) => throw new HttpRequestException("offline"));

		Assert.Null(await Check(handler).GetLatestReleaseAsync(Enabled, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task ATimeoutIsIgnored()
	{
		var client = new HttpClient(new FakeHandler(NeverAnswer)) { Timeout = TimeSpan.FromMilliseconds(50) };
		var check = new UpdateCheck(client, NullLogger.Instance);

		Assert.Null(await check.GetLatestReleaseAsync(Enabled, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task ClosingTheWindowCancelsTheRequest()
	{
		using var closed = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		var handler = new FakeHandler(NeverAnswer);

		var check = Check(handler).GetLatestReleaseAsync(Enabled, closed.Token);
		Assert.False(check.IsCompleted);
		await closed.CancelAsync();

		// Well before HttpClient's own timeout, which also ends in a cancellation.
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check.WaitAsync(TimeSpan.FromSeconds(5)));
	}

	private static UpdateCheck Check(FakeHandler handler) => new(new HttpClient(handler), NullLogger.Instance);

	private static async Task<HttpResponseMessage> NeverAnswer(HttpRequestMessage _, CancellationToken token)
	{
		await Task.Delay(Timeout.Infinite, token);
		throw new InvalidOperationException("The delay only ends by cancellation.");
	}

	private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
		: HttpMessageHandler
	{
		public FakeHandler(HttpStatusCode status, string body)
			: this((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) })) { }

		public List<string> Requests { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
		{
			var headers = request.Headers.Select(header => $"\n{header.Key}: {string.Join(", ", header.Value)}");
			Requests.Add($"{request.Method} {request.RequestUri}{string.Concat(headers)}");
			return respond(request, token);
		}
	}
}
