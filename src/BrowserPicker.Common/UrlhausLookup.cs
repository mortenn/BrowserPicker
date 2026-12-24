using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

/// <summary>
/// Looks up a host on URLhaus (abuse.ch), which tracks URLs that distribute malware. Uses the user's own
/// Auth-Key and sends only the host name, never the URL. URLhaus doesn't track phishing, so a host that
/// isn't listed is not a verdict that the site is safe.
/// </summary>
public sealed class UrlhausLookup : IExternalLookup
{
	public const string Title = "URLhaus";
	public const string Source = "URLhaus (abuse.ch)";
	public static readonly Uri HostEndpoint = new("https://urlhaus-api.abuse.ch/v1/host/");

	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
	private static readonly HttpClient SharedClient = new();

	private readonly Func<string?> auth_key;
	private readonly HttpClient client;

	/// <param name="authKey">Reads the user's Auth-Key when a lookup starts, so a changed key is used at once.</param>
	public UrlhausLookup(Func<string?> authKey)
		: this(authKey, SharedClient) { }

	public UrlhausLookup(Func<string?> authKey, HttpClient client)
	{
		auth_key = authKey;
		this.client = client;
	}

	public string? DescribeRequest(Uri url)
	{
		var host = GetHost(url);
		return host == null ? null : string.Format(Strings.Lookup_UrlhausDisclosure, host);
	}

	public async Task<ExternalLookupResult> LookupAsync(Uri url, CancellationToken cancellationToken)
	{
		var host = GetHost(url);
		if (host == null)
		{
			return NotAvailable(Strings.Lookup_NoHost);
		}

		var key = auth_key();
		if (string.IsNullOrWhiteSpace(key))
		{
			return NotAvailable(Strings.Lookup_UrlhausNoKey, host);
		}

		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(RequestTimeout);
			using var request = new HttpRequestMessage(HttpMethod.Post, HostEndpoint)
			{
				Content = new FormUrlEncodedContent([new("host", host)]),
			};
			request.Headers.Add("Auth-Key", key);
			using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);

			switch (response.StatusCode)
			{
				case HttpStatusCode.Unauthorized:
				case HttpStatusCode.Forbidden:
					return NotAvailable(Strings.Lookup_UrlhausKeyRejected, host);
				case HttpStatusCode.TooManyRequests:
					return NotAvailable(Strings.Lookup_UrlhausRateLimited, host);
			}

			if (!response.IsSuccessStatusCode)
			{
				return NotAvailable(
					string.Format(
						CultureInfo.CurrentCulture,
						Strings.Lookup_UrlhausHttpStatus,
						(int)response.StatusCode
					),
					host
				);
			}

			var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
			return Parse(json, host);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return NotAvailable(Strings.Lookup_UrlhausTimeout, host);
		}
		catch (HttpRequestException)
		{
			return NotAvailable(Strings.Lookup_UrlhausUnreachable, host);
		}
		catch (JsonException)
		{
			return NotAvailable(Strings.Lookup_UrlhausUnexpectedAnswer, host);
		}
	}

	/// <summary>
	/// The host name or IPv4 address sent to URLhaus or VirusTotal, or null for other URLs.
	/// </summary>
	public static string? GetHost(Uri url)
	{
		if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
		{
			return null;
		}

		if (url.HostNameType == UriHostNameType.IPv4)
		{
			return url.Host;
		}

		if (url.HostNameType != UriHostNameType.Dns)
		{
			return null;
		}

		var host = url.IdnHost.TrimEnd('.').ToLowerInvariant();
		return host.Contains('.') ? host : null;
	}

	/// <summary>
	/// Reads a URLhaus host answer (https://urlhaus-api.abuse.ch/#hostinfo).
	/// </summary>
	public static ExternalLookupResult Parse(string json, string host)
	{
		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var status = GetString(root, "query_status");
		switch (status)
		{
			case "no_results":
				return new ExternalLookupResult(
					Title,
					Strings.Lookup_UrlhausNotListed,
					[
						new(Strings.Lookup_RowHost, host),
						new(Strings.Lookup_RowResult, Strings.Lookup_UrlhausNotListedDetail),
						new(Strings.Lookup_RowSource, Source),
					]
				);
			case "ok":
				break;
			case "invalid_host":
				return NotAvailable(Strings.Lookup_UrlhausInvalidHost, host);
			default:
				return NotAvailable(Strings.Lookup_UrlhausUnexpectedAnswer, host);
		}

		var urls =
			root.TryGetProperty("urls", out var list) && list.ValueKind == JsonValueKind.Array
				? list.EnumerateArray().Where(u => u.ValueKind == JsonValueKind.Object).ToArray()
				: [];
		var online = urls.Count(u => GetString(u, "url_status") == "online");
		var count = GetString(root, "url_count") ?? urls.Length.ToString(CultureInfo.InvariantCulture);
		var latest = urls.Select(u => ParseDate(GetString(u, "date_added"))).Where(d => d != null).Max();
		var tags = urls.SelectMany(u =>
				u.TryGetProperty("tags", out var t) && t.ValueKind == JsonValueKind.Array
					? t.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)
					: []
			)
			.GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
			.OrderByDescending(g => g.Count())
			.Take(5)
			.Select(g => g.Key)
			.ToArray();
		var blacklists =
			root.TryGetProperty("blacklists", out var b) && b.ValueKind == JsonValueKind.Object ? b : default;

		return new ExternalLookupResult(
			Title,
			online > 0 ? Strings.Lookup_UrlhausListedOnline : Strings.Lookup_UrlhausListed,
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowMalwareUrls, count),
				new(Strings.Lookup_RowOnlineNow, online.ToString(CultureInfo.CurrentCulture)),
				new(
					Strings.Lookup_RowFirstSeen,
					ParseDate(GetString(root, "firstseen")) is { } first ? FormatDate(first) : null
				),
				new(Strings.Lookup_RowLatestAdded, latest is { } last ? FormatDate(last) : null),
				new(Strings.Lookup_RowTags, tags.Length == 0 ? null : string.Join(", ", tags)),
				new(
					"Spamhaus DBL",
					blacklists.ValueKind == JsonValueKind.Object ? GetString(blacklists, "spamhaus_dbl") : null
				),
				new("SURBL", blacklists.ValueKind == JsonValueKind.Object ? GetString(blacklists, "surbl") : null),
				new(Strings.Lookup_RowReference, GetString(root, "urlhaus_reference")),
				new(Strings.Lookup_RowSource, Source),
			]
		);
	}

	private static string? GetString(JsonElement element, string name)
	{
		if (!element.TryGetProperty(name, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()) ? null : value.GetString(),
			JsonValueKind.Number => value.GetRawText(),
			_ => null,
		};
	}

	// URLhaus timestamps look like "2019-01-19 04:43:06 UTC".
	private static DateTimeOffset? ParseDate(string? value) =>
		value != null
		&& DateTimeOffset.TryParseExact(
			value.Replace(" UTC", string.Empty, StringComparison.Ordinal),
			"yyyy-MM-dd HH:mm:ss",
			CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal,
			out var date
		)
			? date
			: null;

	private static string FormatDate(DateTimeOffset date) =>
		date.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture);

	private static ExternalLookupResult NotAvailable(string reason, string? host = null) =>
		new(
			Title,
			Strings.Lookup_NotAvailable,
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowResult, reason),
				new(Strings.Lookup_RowSource, Source),
			]
		);
}
