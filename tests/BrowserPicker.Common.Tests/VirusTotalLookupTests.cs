using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using BrowserPicker.Common.Resources;
using BrowserPicker.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public class VirusTotalLookupTests
{
	private static CancellationToken Token => TestContext.Current.CancellationToken;

	// Shape from https://docs.virustotal.com/reference/domains-object
	private static string Report(int malicious, int suspicious, int harmless, int undetected, int timeout = 0) =>
		$$"""
			{
			  "data": {
			    "type": "domain",
			    "id": "bad.example",
			    "attributes": {
			      "last_analysis_date": 1795262400,
			      "last_analysis_stats": {
			        "harmless": {{harmless}},
			        "malicious": {{malicious}},
			        "suspicious": {{suspicious}},
			        "timeout": {{timeout}},
			        "undetected": {{undetected}}
			      },
			      "reputation": -12
			    }
			  }
			}
			""";

	// Shape from https://docs.virustotal.com/reference/errors
	private static string Error(string code) => $$"""{ "error": { "code": "{{code}}", "message": "Some message" } }""";

	[Fact]
	public void DetectionsAreWordedAsEngineReports()
	{
		var result = VirusTotalLookup.Parse(Report(5, 2, 60, 25, timeout: 3), "bad.example");
		var rows = Rows(result);

		// The three engines that timed out reported nothing, so they don't count.
		Assert.Equal("Flagged by 7 of 92 engines", result.Summary);
		Assert.Equal("bad.example", rows[Strings.Lookup_RowHost]);
		Assert.Contains("not a Browser Picker verdict", rows[Strings.Lookup_RowResult]);
		Assert.Equal("5", rows[Strings.Lookup_RowMalicious]);
		Assert.Equal("2", rows[Strings.Lookup_RowSuspicious]);
		Assert.Contains("2026", rows[Strings.Lookup_RowLastAnalysis]);
	}

	[Theory]
	[InlineData(1, 0)]
	[InlineData(0, 1)]
	public void AMaliciousOrSuspiciousReportAloneIsADetection(int malicious, int suspicious)
	{
		var result = VirusTotalLookup.Parse(Report(malicious, suspicious, 0, 9), "bad.example");

		Assert.Equal("Flagged by 1 of 10 engines", result.Summary);
	}

	[Fact]
	public void NoDetectionsDoesNotReadAsSafe()
	{
		var result = VirusTotalLookup.Parse(Report(0, 0, 65, 27), "www.example.com");

		Assert.Equal(Strings.Lookup_VirusTotalNoDetections, result.Summary);
		Assert.Contains("None of the 92 engines", Rows(result)[Strings.Lookup_RowResult]);
		Assert.Contains("doesn't mean the site is safe", Rows(result)[Strings.Lookup_RowResult]);
	}

	[Fact]
	public void AHostNoEngineHasReportedOnIsNotShownAsNoDetections()
	{
		var result = VirusTotalLookup.Parse(Report(0, 0, 0, 0, timeout: 4), "www.example.com");

		Assert.Equal(Strings.Lookup_VirusTotalNoReport, result.Summary);
		Assert.Contains("doesn't mean the site is safe", Rows(result)[Strings.Lookup_RowResult]);
	}

	[Theory]
	[InlineData("[]")]
	[InlineData("null")]
	[InlineData("{}")]
	[InlineData("""{ "data": [] }""")]
	[InlineData("""{ "data": { "attributes": null } }""")]
	[InlineData("""{ "data": { "attributes": { "last_analysis_stats": 3 } } }""")]
	[InlineData("""{ "data": { "attributes": { "last_analysis_stats": { "harmless": 60, "undetected": 30 } } } }""")]
	[InlineData(
		"""{ "data": { "attributes": { "last_analysis_stats": { "malicious": "4", "suspicious": 0, "harmless": 60, "undetected": 30 } } } }"""
	)]
	public void AnAnswerWithoutEveryCountIsNeverReportedAsNoDetections(string json)
	{
		var result = VirusTotalLookup.Parse(json, "www.example.com");

		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Equal(Strings.Lookup_VirusTotalUnexpectedAnswer, Rows(result)[Strings.Lookup_RowResult]);
	}

	[Theory]
	[InlineData("\"yesterday\"")]
	[InlineData("0")]
	[InlineData("9223372036854775807")]
	public void AnUnusableAnalysisDateIsLeftOut(string date)
	{
		var json = Report(1, 0, 9, 0).Replace("1795262400", date);

		var result = VirusTotalLookup.Parse(json, "bad.example");

		Assert.Equal("Flagged by 1 of 10 engines", result.Summary);
		Assert.Null(Rows(result)[Strings.Lookup_RowLastAnalysis]);
	}

	[Theory]
	[InlineData("https://bad.example/", "domains/bad.example")]
	[InlineData("https://user:secret@BAD.example:8443/secret?id=secret#secret", "domains/bad.example")]
	[InlineData("https://www.bücher.example./secret", "domains/www.xn--bcher-kva.example")]
	[InlineData("https://45.61.49.78:8443/secret", "ip_addresses/45.61.49.78")]
	public async Task GetsOnlyTheHostWithTheKeyInAHeader(string url, string expectedPath)
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.OK, Report(5, 0, 60, 27)));

		var result = await Lookup(handler).LookupAsync(new Uri(url), Token);

		Assert.Equal("Flagged by 5 of 92 engines", result.Summary);
		var request = Assert.Single(handler.Requests);
		Assert.Equal(HttpMethod.Get, request.Method);
		Assert.Equal($"https://www.virustotal.com/api/v3/{expectedPath}", request.RequestUri?.AbsoluteUri);
		Assert.Null(request.Content);
		var header = Assert.Single(request.Headers);
		Assert.Equal("x-apikey", header.Key);
		Assert.Equal("my-key", Assert.Single(header.Value));
	}

	[Theory]
	[InlineData("https://intranet/")]
	[InlineData("https://localhost:5001/")]
	[InlineData("https://[2001:db8::1]/")]
	[InlineData("mailto:someone@example.com")]
	public async Task SendsNothingForOtherAddresses(string url)
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.OK, Report(0, 0, 1, 0)));
		var lookup = Lookup(handler);

		var result = await lookup.LookupAsync(new Uri(url), Token);

		Assert.Null(lookup.DescribeRequest(new Uri(url)));
		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Empty(handler.Requests);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(" ")]
	public async Task WithoutAKeyNothingIsSent(string? key)
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.OK, Report(0, 0, 1, 0)));
		var lookup = new VirusTotalLookup(() => key, new HttpClient(handler));

		var result = await lookup.LookupAsync(new Uri("https://www.example.com/"), Token);

		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Equal(Strings.Lookup_VirusTotalNoKey, Rows(result)[Strings.Lookup_RowResult]);
		Assert.Empty(handler.Requests);
	}

	[Theory]
	[InlineData(400, "InvalidArgumentError", nameof(Strings.Lookup_VirusTotalBadRequest))]
	[InlineData(401, "WrongCredentialsError", nameof(Strings.Lookup_VirusTotalKeyRejected))]
	[InlineData(403, "ForbiddenError", nameof(Strings.Lookup_VirusTotalKeyRejected))]
	[InlineData(429, "QuotaExceededError", nameof(Strings.Lookup_VirusTotalQuotaReached))]
	[InlineData(429, "TooManyRequestsError", nameof(Strings.Lookup_VirusTotalQuotaReached))]
	[InlineData(302, "", nameof(Strings.Lookup_VirusTotalHttpStatus))]
	[InlineData(503, "TransientError", nameof(Strings.Lookup_VirusTotalHttpStatus))]
	[InlineData(504, "DeadlineExceededError", nameof(Strings.Lookup_VirusTotalHttpStatus))]
	public async Task ErrorsAreNeutralAndNotRetried(int status, string code, string resource)
	{
		var reason = string.Format(CultureInfo.CurrentCulture, Strings.ResourceManager.GetString(resource)!, status);
		var handler = new FakeHandler(_ => Respond((HttpStatusCode)status, Error(code)));

		var result = await Lookup(handler).LookupAsync(new Uri("https://www.example.com/"), Token);

		Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
		Assert.Equal(reason, Rows(result)[Strings.Lookup_RowResult]);
		Assert.Single(handler.Requests);
	}

	[Fact]
	public async Task AHostVirusTotalDoesNotKnowHasNoReport()
	{
		var handler = new FakeHandler(_ => Respond(HttpStatusCode.NotFound, Error("NotFoundError")));

		var result = await Lookup(handler).LookupAsync(new Uri("https://www.example.com/"), Token);

		Assert.Equal(Strings.Lookup_VirusTotalNoReport, result.Summary);
		Assert.Contains("doesn't mean the site is safe", Rows(result)[Strings.Lookup_RowResult]);
	}

	[Fact]
	public async Task MalformedUnreachableAndTimedOutAreToldApart()
	{
		Assert.Equal(
			Strings.Lookup_VirusTotalUnexpectedAnswer,
			await FailWith(_ => Respond(HttpStatusCode.OK, "<html>"))
		);
		Assert.Equal(
			Strings.Lookup_VirusTotalUnreachable,
			await FailWith(_ => throw new HttpRequestException("offline"))
		);
		Assert.Equal(Strings.Lookup_VirusTotalTimeout, await FailWith(_ => throw new TaskCanceledException()));

		static async Task<string?> FailWith(Func<HttpRequestMessage, HttpResponseMessage> respond)
		{
			var result = await Lookup(new FakeHandler(respond)).LookupAsync(new Uri("https://www.example.com/"), Token);
			Assert.Equal(Strings.Lookup_NotAvailable, result.Summary);
			return Rows(result)[Strings.Lookup_RowResult];
		}
	}

	[Fact]
	public async Task CancellingTheCheckCancelsTheLookup()
	{
		using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
		var handler = new FakeHandler(_ =>
		{
			cancellation.Cancel();
			throw new TaskCanceledException();
		});

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
			Lookup(handler).LookupAsync(new Uri("https://www.example.com/"), cancellation.Token)
		);
	}

	[Fact]
	public void DisclosesTheHostAndKeyUseButNotTheKey()
	{
		var text = new VirusTotalLookup(() => "super-secret-key").DescribeRequest(
			new Uri("https://www.example.com/path?q=secret")
		);

		Assert.NotNull(text);
		Assert.Contains("\"www.example.com\"", text);
		Assert.Contains("API key", text);
		Assert.DoesNotContain("secret", text);
	}

	[Fact]
	public void IsOffUntilTheUserTurnsItOn()
	{
		Assert.False(SecurityOptions.Default.LookupVirusTotal);
		Assert.False(SecurityOptions.MaxPrivacy.LookupVirusTotal);
		Assert.False(new SerializableSettings().LookupVirusTotal);

		var directory = Path.Combine(Path.GetTempPath(), "BrowserPickerTests", Guid.NewGuid().ToString("N"));
		var path = Path.Combine(directory, "settings.json");
		Directory.CreateDirectory(directory);
		try
		{
			File.WriteAllText(path, """{ "BrowserList": [], "Defaults": [] }""");
			var settings = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, path, migrateFrom: null);
			Assert.False(settings.LookupVirusTotal);

			settings.LookupVirusTotal = true;
			Assert.True(
				new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, path, migrateFrom: null).LookupVirusTotal
			);

			// Exports, backups and feedback reports are this same document: it holds the switch, never a key.
			using var document = JsonDocument.Parse(JsonSerializer.Serialize(new SerializableSettings(settings)));
			var property = Assert.Single(
				document.RootElement.EnumerateObject(),
				p => p.Name.Contains("VirusTotal", StringComparison.OrdinalIgnoreCase)
			);
			Assert.Equal(JsonValueKind.True, property.Value.ValueKind);
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[Fact]
	public void EachServiceKeepsItsOwnKey()
	{
		// Changing a target name would lose the keys people have already saved.
		Assert.Equal("BrowserPicker:URLhaus Auth-Key", StoredApiKey.Urlhaus.TargetName);
		Assert.Equal("BrowserPicker:VirusTotal API key", StoredApiKey.VirusTotal.TargetName);
	}

	private static VirusTotalLookup Lookup(HttpMessageHandler handler) => new(() => "my-key", new HttpClient(handler));

	private static Dictionary<string, string?> Rows(ExternalLookupResult result) =>
		result.Details.ToDictionary(row => row.Key, row => row.Value);

	private static HttpResponseMessage Respond(HttpStatusCode status, string body) =>
		new(status) { Content = new StringContent(body) };

	private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
	{
		public List<HttpRequestMessage> Requests { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken
		)
		{
			Requests.Add(request);
			return Task.FromResult(respond(request));
		}
	}
}
