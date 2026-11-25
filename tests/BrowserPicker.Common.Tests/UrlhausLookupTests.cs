using System.Globalization;
using System.Net;
using System.Net.Http;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common.Tests;

public class UrlhausLookupTests
{
	// Shape from https://urlhaus-api.abuse.ch/#hostinfo
	private const string Listed = """
		{
		  "query_status": "ok",
		  "urlhaus_reference": "https://urlhaus.abuse.ch/host/bad.example/",
		  "host": "bad.example",
		  "firstseen": "2026-11-01 04:43:06 UTC",
		  "url_count": "3",
		  "blacklists": { "spamhaus_dbl": "abused_legit_malware", "surbl": "listed" },
		  "urls": [
		    { "url_status": "online", "date_added": "2026-11-20 10:00:00 UTC", "threat": "malware_download", "tags": ["exe", "AgentTesla"] },
		    { "url_status": "offline", "date_added": "2026-11-02 10:00:00 UTC", "threat": "malware_download", "tags": ["exe"] },
		    { "url_status": "offline", "date_added": "2026-11-01 10:00:00 UTC", "threat": "malware_download", "tags": null }
		  ]
		}
		""";

	[Fact]
	public void ReadsAListedHost()
	{
		var result = UrlhausLookup.Parse(Listed, "bad.example");
		var rows = result.Details.ToDictionary(row => row.Key, row => row.Value);

		Assert.Equal(Strings.Lookup_UrlhausListedOnline, result.Summary);
		Assert.Equal("3", rows[Strings.Lookup_RowMalwareUrls]);
		Assert.Equal("1", rows[Strings.Lookup_RowOnlineNow]);
		Assert.Equal("exe, AgentTesla", rows[Strings.Lookup_RowTags]);
		Assert.Equal("abused_legit_malware", rows["Spamhaus DBL"]);
		Assert.Equal("listed", rows["SURBL"]);
		Assert.Equal("https://urlhaus.abuse.ch/host/bad.example/", rows[Strings.Lookup_RowReference]);
		Assert.NotNull(rows[Strings.Lookup_RowFirstSeen]);
		Assert.NotNull(rows[Strings.Lookup_RowLatestAdded]);
	}

	[Fact]
	public void OfflineOnlyHostIsStillListed()
	{
		var json = Listed.Replace("\"online\"", "\"offline\"");

		Assert.Equal(Strings.Lookup_UrlhausListed, UrlhausLookup.Parse(json, "bad.example").Summary);
	}

	[Fact]
	public void NoResultsSaysItIsNotASafetyVerdict()
	{
		var result = UrlhausLookup.Parse("""{ "query_status": "no_results" }""", "www.example.com");

		Assert.Equal(Strings.Lookup_UrlhausNotListed, result.Summary);
		Assert.Contains(result.Details, row => row.Value?.Contains("doesn't mean the site is safe") == true);
	}

	[Theory]
	[InlineData("""{ "query_status": "invalid_host" }""")]
	[InlineData("""{ "query_status": "something_new" }""")]
	public void OtherStatusesAreNeutral(string json)
	{
		Assert.Equal(Strings.Lookup_NotAvailable, UrlhausLookup.Parse(json, "www.example.com").Summary);
	}

	[Theory]
	[InlineData("https://www.example.com/account?token=secret", "www.example.com")]
	[InlineData("http://45.61.49.78/razor/r4z0r.mips", "45.61.49.78")]
	[InlineData("https://intranet/", null)]
	[InlineData("https://[::1]/", null)]
	[InlineData("mailto:someone@example.com", null)]
	public void SendsOnlyTheHost(string url, string? expected)
	{
		Assert.Equal(expected, UrlhausLookup.GetHost(new Uri(url)));
	}

	[Fact]
	public async Task PostsTheHostWithTheAuthKey()
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.OK, Listed));
		var lookup = new UrlhausLookup(() => "my-key", new HttpClient(handler));
		var token = TestContext.Current.CancellationToken;

		var result = await lookup.LookupAsync(new Uri("https://bad.example/payload.exe?id=secret"), token);

		Assert.Equal(Strings.Lookup_UrlhausListedOnline, result.Summary);
		var request = Assert.Single(handler.Requests);
		Assert.Equal("POST https://urlhaus-api.abuse.ch/v1/host/", request.Line);
		Assert.Equal("host=bad.example", request.Body);
		Assert.Equal("my-key", request.AuthKey);
	}

	[Fact]
	public async Task WithoutAKeyNothingIsSent()
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.OK, Listed));
		var lookup = new UrlhausLookup(() => null, new HttpClient(handler));

		var result = await lookup.LookupAsync(new Uri("https://bad.example/"), TestContext.Current.CancellationToken);

		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Contains(result.Details, row => row.Value == Strings.Lookup_UrlhausNoKey);
		Assert.Empty(handler.Requests);
	}

	[Theory]
	[InlineData(HttpStatusCode.Unauthorized, nameof(Strings.Lookup_UrlhausKeyRejected))]
	[InlineData(HttpStatusCode.Forbidden, nameof(Strings.Lookup_UrlhausKeyRejected))]
	[InlineData(HttpStatusCode.TooManyRequests, nameof(Strings.Lookup_UrlhausRateLimited))]
	[InlineData(HttpStatusCode.ServiceUnavailable, nameof(Strings.Lookup_UrlhausHttpStatus))]
	public async Task ProviderErrorsAreNeutral(HttpStatusCode status, string resource)
	{
		var reason = string.Format(CultureInfo.CurrentCulture, Strings.ResourceManager.GetString(resource)!, 503);
		var handler = new FakeHandler(_ => Respond(status, """{ "query_status": "unknown_auth_key" }"""));
		var lookup = new UrlhausLookup(() => "key", new HttpClient(handler));
		var token = TestContext.Current.CancellationToken;

		var result = await lookup.LookupAsync(new Uri("https://www.example.com/"), token);

		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Contains(result.Details, row => row.Value == reason);
		Assert.Single(handler.Requests);
	}

	[Fact]
	public async Task MalformedOrUnreachableIsNeutral()
	{
		var token = TestContext.Current.CancellationToken;
		var malformed = await new UrlhausLookup(
			() => "key",
			new HttpClient(new FakeHandler(_ => Respond(HttpStatusCode.OK, "<html>")))
		).LookupAsync(new Uri("https://www.example.com/"), token);
		var unreachable = await new UrlhausLookup(
			() => "key",
			new HttpClient(new FakeHandler(_ => throw new HttpRequestException("offline")))
		).LookupAsync(new Uri("https://www.example.com/"), token);

		Assert.Equal(Strings.Lookup_NotAvailable, malformed.Summary);
		Assert.Equal(Strings.Lookup_NotAvailable, unreachable.Summary);
	}

	[Fact]
	public void DisclosesTheHostAndKeyUseButNotTheKey()
	{
		var text = new UrlhausLookup(() => "super-secret-key").DescribeRequest(
			new Uri("https://www.example.com/path?q=secret")
		);

		Assert.NotNull(text);
		Assert.Contains("\"www.example.com\"", text);
		Assert.Contains("Auth-Key", text);
		Assert.DoesNotContain("secret", text);
	}

	private static HttpResponseMessage Respond(HttpStatusCode status, string body) =>
		new(status) { Content = new StringContent(body) };

	private sealed record RecordedRequest(string Line, string Body, string? AuthKey);

	private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
	{
		public List<RecordedRequest> Requests { get; } = [];

		protected override async Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken
		)
		{
			var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
			Requests.Add(
				new RecordedRequest(
					$"{request.Method} {request.RequestUri}",
					body,
					request.Headers.TryGetValues("Auth-Key", out var keys) ? keys.Single() : null
				)
			);
			return respond(request);
		}
	}
}
