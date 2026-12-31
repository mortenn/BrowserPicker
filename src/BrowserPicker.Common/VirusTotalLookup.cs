using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

/// <summary>
/// Reads the report VirusTotal already has on a host. Uses the user's own API key and sends only the host,
/// never the URL, and never submits anything for scanning. The answer sums up what third-party engines
/// report, so neither "no detections" nor "no report" is a verdict that the site is safe.
/// </summary>
public sealed class VirusTotalLookup : IExternalLookup
{
	public const string Title = "VirusTotal";

	private const string ApiRoot = "https://www.virustotal.com/api/v3/";
	private const long MaxUnixSeconds = 253402300799;

	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

	// Redirects are not followed: .NET would send the x-apikey header on to the new address.
	private static readonly HttpClient SharedClient = new(new HttpClientHandler { AllowAutoRedirect = false });

	private readonly Func<string?> api_key;
	private readonly HttpClient client;

	/// <param name="apiKey">Reads the user's API key when a lookup starts, so a changed key is used at once.</param>
	public VirusTotalLookup(Func<string?> apiKey)
		: this(apiKey, SharedClient) { }

	public VirusTotalLookup(Func<string?> apiKey, HttpClient client)
	{
		api_key = apiKey;
		this.client = client;
	}

	public string? DescribeRequest(Uri url)
	{
		var host = UrlhausLookup.GetHost(url);
		return host == null ? null : string.Format(Strings.Lookup_VirusTotalDisclosure, host);
	}

	public async Task<ExternalLookupResult> LookupAsync(Uri url, CancellationToken cancellationToken)
	{
		var host = UrlhausLookup.GetHost(url);
		if (host == null)
		{
			return NotAvailable(Strings.Lookup_NoHost);
		}

		var key = api_key();
		if (string.IsNullOrWhiteSpace(key))
		{
			return NotAvailable(Strings.Lookup_VirusTotalNoKey, host);
		}

		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(RequestTimeout);
			var collection = url.HostNameType == UriHostNameType.IPv4 ? "ip_addresses" : "domains";
			using var request = new HttpRequestMessage(
				HttpMethod.Get,
				$"{ApiRoot}{collection}/{Uri.EscapeDataString(host)}"
			);
			request.Headers.Add("x-apikey", key);
			using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);

			// Status codes: https://docs.virustotal.com/reference/errors
			switch (response.StatusCode)
			{
				case HttpStatusCode.OK:
					var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
					return Parse(json, host);
				case HttpStatusCode.NotFound:
					return NoReport(host);
				case HttpStatusCode.BadRequest:
					return NotAvailable(Strings.Lookup_VirusTotalBadRequest, host);
				case HttpStatusCode.Unauthorized:
				case HttpStatusCode.Forbidden:
					return NotAvailable(Strings.Lookup_VirusTotalKeyRejected, host);
				case HttpStatusCode.TooManyRequests:
					return NotAvailable(Strings.Lookup_VirusTotalQuotaReached, host);
				default:
					return NotAvailable(
						string.Format(
							CultureInfo.CurrentCulture,
							Strings.Lookup_VirusTotalHttpStatus,
							(int)response.StatusCode
						),
						host
					);
			}
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return NotAvailable(Strings.Lookup_VirusTotalTimeout, host);
		}
		catch (HttpRequestException)
		{
			return NotAvailable(Strings.Lookup_VirusTotalUnreachable, host);
		}
		catch (JsonException)
		{
			return NotAvailable(Strings.Lookup_VirusTotalUnexpectedAnswer, host);
		}
	}

	/// <summary>
	/// Reads a VirusTotal domain or IP address object (https://docs.virustotal.com/reference/domains-object).
	/// </summary>
	public static ExternalLookupResult Parse(string json, string host)
	{
		using var document = JsonDocument.Parse(json);
		var attributes = GetMember(GetMember(document.RootElement, "data"), "attributes");
		var stats = GetMember(attributes, "last_analysis_stats");
		if (
			GetNumber(stats, "malicious") is not { } malicious
			|| GetNumber(stats, "suspicious") is not { } suspicious
			|| GetNumber(stats, "harmless") is not { } harmless
			|| GetNumber(stats, "undetected") is not { } undetected
		)
		{
			// Without every count, "no detections" would be a guess.
			return NotAvailable(Strings.Lookup_VirusTotalUnexpectedAnswer, host);
		}

		// Engines that timed out reported nothing, so they are not part of the total.
		var flagged = malicious + suspicious;
		var engines = flagged + harmless + undetected;
		if (engines == 0)
		{
			return NoReport(host);
		}

		return new ExternalLookupResult(
			Title,
			flagged > 0
				? string.Format(CultureInfo.CurrentCulture, Strings.Lookup_VirusTotalFlagged, flagged, engines)
				: Strings.Lookup_VirusTotalNoDetections,
			[
				new(Strings.Lookup_RowHost, host),
				new(
					Strings.Lookup_RowResult,
					flagged > 0
						? Strings.Lookup_VirusTotalFlaggedDetail
						: string.Format(
							CultureInfo.CurrentCulture,
							Strings.Lookup_VirusTotalNoDetectionsDetail,
							engines
						)
				),
				new(Strings.Lookup_RowMalicious, malicious.ToString(CultureInfo.CurrentCulture)),
				new(Strings.Lookup_RowSuspicious, suspicious.ToString(CultureInfo.CurrentCulture)),
				new(
					Strings.Lookup_RowLastAnalysis,
					GetNumber(attributes, "last_analysis_date") is { } seconds and > 0 and <= MaxUnixSeconds
						? DateTimeOffset
							.FromUnixTimeSeconds(seconds)
							.ToLocalTime()
							.ToString("d MMM yyyy", CultureInfo.CurrentCulture)
						: null
				),
				new(Strings.Lookup_RowSource, Title),
			]
		);
	}

	private static JsonElement GetMember(JsonElement element, string name) =>
		element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

	private static long? GetNumber(JsonElement element, string name) =>
		GetMember(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt64(out var number)
			? number
			: null;

	private static ExternalLookupResult NoReport(string host) =>
		new(
			Title,
			Strings.Lookup_VirusTotalNoReport,
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowResult, Strings.Lookup_VirusTotalNoReportDetail),
				new(Strings.Lookup_RowSource, Title),
			]
		);

	private static ExternalLookupResult NotAvailable(string reason, string? host = null) =>
		new(
			Title,
			Strings.Lookup_NotAvailable,
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowResult, reason),
				new(Strings.Lookup_RowSource, Title),
			]
		);
}
