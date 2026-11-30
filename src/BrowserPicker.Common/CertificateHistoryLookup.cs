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
/// Looks up the public certificate transparency history of a host name on crt.sh. Only the host name is sent.
/// This is separate from the connection check's own CT check, which reads the proofs embedded in the
/// certificate the website presents and needs no request.
/// </summary>
public sealed class CertificateHistoryLookup : IExternalLookup
{
	public const string Source = "crt.sh";

	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

	// crt.sh can return a large history for busy hosts; give up instead of buffering without limit.
	private static readonly HttpClient SharedClient = new() { MaxResponseContentBufferSize = 16 * 1024 * 1024 };

	private readonly HttpClient client;
	private readonly TimeProvider clock;

	public CertificateHistoryLookup()
		: this(SharedClient, TimeProvider.System) { }

	public CertificateHistoryLookup(HttpClient client, TimeProvider clock)
	{
		this.client = client;
		this.clock = clock;
	}

	public string? DescribeRequest(Uri url)
	{
		var host = GetHost(url);
		return host == null ? null : string.Format(Strings.Lookup_CertificateHistoryDisclosure, host);
	}

	public async Task<ExternalLookupResult> LookupAsync(Uri url, CancellationToken cancellationToken)
	{
		var host = GetHost(url);
		if (host == null)
		{
			return NotAvailable(Strings.Lookup_NoHost);
		}

		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(RequestTimeout);
			var requestUri = new Uri($"https://crt.sh/?q={Uri.EscapeDataString(host)}&output=json");
			using var response = await client.GetAsync(requestUri, timeout.Token).ConfigureAwait(false);
			if (response.StatusCode == HttpStatusCode.TooManyRequests)
			{
				return NotAvailable(Strings.Lookup_CtRateLimited, host);
			}

			if (!response.IsSuccessStatusCode)
			{
				return NotAvailable(
					string.Format(CultureInfo.CurrentCulture, Strings.Lookup_CtHttpStatus, (int)response.StatusCode),
					host
				);
			}

			var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
			return Parse(json, host, clock.GetUtcNow());
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return NotAvailable(Strings.Lookup_CtTimeout, host);
		}
		catch (HttpRequestException)
		{
			return NotAvailable(Strings.Lookup_CtUnreachable, host);
		}
		catch (JsonException)
		{
			return NotAvailable(Strings.Lookup_CtUnexpectedAnswer, host);
		}
	}

	/// <summary>
	/// The host name sent to crt.sh, or null for IP addresses, single-label hosts and non-web URLs.
	/// </summary>
	public static string? GetHost(Uri url)
	{
		if (
			!url.IsAbsoluteUri
			|| url.HostNameType != UriHostNameType.Dns
			|| (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
		)
		{
			return null;
		}

		var host = url.IdnHost.TrimEnd('.').ToLowerInvariant();
		return host.Contains('.') ? host : null;
	}

	/// <summary>
	/// Summarizes a crt.sh JSON answer. A certificate is logged as a precertificate and again as the final
	/// certificate, so entries are counted once per issuer and serial number.
	/// </summary>
	public static ExternalLookupResult Parse(string json, string host, DateTimeOffset now)
	{
		using var document = JsonDocument.Parse(json);
		if (document.RootElement.ValueKind != JsonValueKind.Array)
		{
			throw new JsonException("Expected an array.");
		}

		var certificates = new Dictionary<string, (DateTimeOffset NotBefore, string Issuer)>(StringComparer.Ordinal);
		foreach (var entry in document.RootElement.EnumerateArray())
		{
			if (
				entry.ValueKind != JsonValueKind.Object
				|| !TryGetString(entry, "not_before", out var notBeforeText)
				|| !DateTimeOffset.TryParse(
					notBeforeText,
					CultureInfo.InvariantCulture,
					DateTimeStyles.AssumeUniversal,
					out var notBefore
				)
			)
			{
				continue;
			}

			var issuer = TryGetString(entry, "issuer_name", out var issuerName) ? issuerName : string.Empty;
			var serial =
				TryGetString(entry, "serial_number", out var serialNumber) ? serialNumber
				: entry.TryGetProperty("id", out var id) ? id.ToString()
				: notBeforeText;
			certificates.TryAdd(issuer + "|" + serial, (notBefore, issuer));
		}

		if (certificates.Count == 0)
		{
			return new ExternalLookupResult(
				Strings.Lookup_CtTitle,
				Strings.Lookup_CtNoCertificates,
				[
					new(Strings.Lookup_RowHost, host),
					new(Strings.Lookup_RowResult, Strings.Lookup_CtNoCertificatesDetail),
					new(Strings.Lookup_RowSource, Source),
				]
			);
		}

		var first = certificates.Values.Min(c => c.NotBefore);
		var latest = certificates.Values.Max(c => c.NotBefore);
		var issuers = certificates
			.Values.GroupBy(c => GetCommonName(c.Issuer))
			.OrderByDescending(g => g.Count())
			.Select(g => g.Key)
			.Where(name => name.Length > 0)
			.ToArray();

		return new ExternalLookupResult(
			Strings.Lookup_CtTitle,
			string.Format(Strings.Lookup_CtFirstCertificateAgo, RdapDomainLookup.FormatAge(now - first)),
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowCertificates, certificates.Count.ToString(CultureInfo.CurrentCulture)),
				new(Strings.Lookup_RowFirstIssued, RdapDomainLookup.FormatDateWithAge(first, now)),
				new(Strings.Lookup_RowLatestIssued, RdapDomainLookup.FormatDateWithAge(latest, now)),
				new(Strings.Lookup_RowIssuers, FormatIssuers(issuers)),
				new(Strings.Lookup_RowSource, Source),
			]
		);
	}

	/// <summary>
	/// The CN of a distinguished name such as "C=US, O=Let's Encrypt, CN=R3", or the whole name if it has none.
	/// </summary>
	public static string GetCommonName(string distinguishedName)
	{
		foreach (var part in distinguishedName.Split(','))
		{
			var trimmed = part.Trim();
			if (trimmed.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
			{
				return trimmed[3..].Trim('"', ' ');
			}
		}
		return distinguishedName.Trim();
	}

	private static bool TryGetString(JsonElement element, string name, out string value)
	{
		if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
		{
			value = property.GetString() ?? string.Empty;
			return value.Length > 0;
		}
		value = string.Empty;
		return false;
	}

	private static string? FormatIssuers(string[] issuers)
	{
		if (issuers.Length == 0)
		{
			return null;
		}

		var shown = string.Join(", ", issuers.Take(3));
		return issuers.Length > 3
			? string.Format(CultureInfo.CurrentCulture, Strings.Lookup_CtIssuersMore, shown, issuers.Length - 3)
			: shown;
	}

	private static ExternalLookupResult NotAvailable(string reason, string? host = null) =>
		new(
			Strings.Lookup_CtTitle,
			Strings.Lookup_NotAvailable,
			[
				new(Strings.Lookup_RowHost, host),
				new(Strings.Lookup_RowResult, reason),
				new(Strings.Lookup_RowSource, Source),
			]
		);
}
