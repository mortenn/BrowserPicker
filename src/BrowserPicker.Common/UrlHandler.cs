using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using BrowserPicker.Common.Framework;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
#if DEBUG
using JetBrains.Annotations;
#endif

namespace BrowserPicker.Common;

/// <summary>
/// Handles the target URL: resolves shorteners, jump pages, and optional favicon loading.
/// </summary>
public sealed class UrlHandler : ModelBase, ILongRunningProcess
{
	private readonly ILogger logger;

	/// <summary>
	/// Initializes the URL handler with the requested URL and settings.
	/// </summary>
	/// <param name="logger">Logger for URL resolution and favicon steps.</param>
	/// <param name="requestedUrl">The URL passed to the application (e.g. from command line).</param>
	/// <param name="settings">Application settings (shorteners, network access).</param>
	public UrlHandler(ILogger<UrlHandler> logger, string? requestedUrl, IApplicationSettings settings)
	{
		this.logger = logger;
		requestedUrl = NormalizeRequestedUrl(requestedUrl);
		logger.LogRequestedUrl(requestedUrl);
		var canProbe = requestedUrl != null;
		probe_redirects = canProbe && settings.ProbeRedirects;
		redirects_known_only = settings.RedirectsKnownOnly;
		probe_favicons = canProbe && settings.ProbeFavicons;
		favicons_for_defaults = settings.FaviconsForDefaults;
		logger.LogNetworkAccessDisabled(!probe_redirects && !probe_favicons);
		url_shorteners = [.. settings.UrlShorteners];
		defaults = [.. settings.Defaults];

		// Add new ones to config as requested
		var newShorteners = DefaultUrlShorteners.Except(url_shorteners).ToArray();
		if (newShorteners.Length > 0)
		{
			settings.UrlShorteners = [.. settings.UrlShorteners, .. newShorteners];
		}

		TargetURL = requestedUrl;
		underlying_target_url = requestedUrl;

		if (requestedUrl == null)
		{
			return;
		}
		try
		{
			uri = new Uri(requestedUrl);
			host_name = uri.IsFile ? null : uri.Host;
		}
		catch
		{
			host_name = string.Empty;
			// ignored
		}
	}

#if DEBUG
	[UsedImplicitly]
	// Design time constructor
	public UrlHandler()
	{
		logger = NullLogger.Instance;
		probe_redirects = false;
		redirects_known_only = true;
		probe_favicons = false;
		favicons_for_defaults = true;
		url_shorteners = [.. DefaultUrlShorteners];
		defaults = [];
		TargetURL = "https://www.github.com/mortenn/BrowserPicker";
		uri = new Uri(TargetURL);
		host_name = uri.Host;
		HostName = "extremely-long-domain-example-for-design-time-use.some-long-domain-name.com";
	}
#endif

	/// <summary>
	/// Perform some tests on the Target URL to see if it is a URL shortener
	/// </summary>
	public async Task Start(CancellationToken cancellationToken)
	{
		try
		{
			if (uri == null)
			{
				return;
			}
			HostName = uri.IsFile ? null : uri.Host;
			var visited = new HashSet<string> { uri.AbsoluteUri };
			while (true)
			{
				var (jump, isSafeLinks) = ResolveJumpPage(uri);
				if (jump != null && TryFollow(jump, visited, out var jumpUri))
				{
					logger.LogJumpUrl(uri);
					if (isSafeLinks)
					{
						// Keep the outermost Safe Links URL, so it can be opened instead of the unwrapped one.
						safe_links_url ??= UnderlyingTargetURL;
					}
					// Keep the target exactly as written, so rules and signed links behave the same as without the jump page.
					UnderlyingTargetURL = jump;
					resolved_target_url = jump;
					uri = jumpUri;
					HostName = uri.Host;
					continue;
				}

				var shortened = await ResolveRedirect(uri, cancellationToken);
				if (shortened != null && TryFollow(shortened, visited, out var shortenedUri))
				{
					logger.LogShortenedUrl(shortened);
					IsShortenedURL = true;
					UnderlyingTargetURL = shortened;
					resolved_target_url = shortened;
					uri = shortenedUri;
					HostName = uri.Host;
					continue;
				}

				if (!TryGetCurrentPageUri(out var pageUri))
				{
					break;
				}

				if (TryLoadCachedFavicon(pageUri))
				{
					break;
				}

				if (ShouldProbeFavicon(pageUri, probe_favicons, favicons_for_defaults, defaults))
				{
					// Do not hold up the picker (or an automatic launch) for the icon; it appears when it arrives.
					FindIconInBackground(pageUri, cancellationToken);
				}
				break;
			}
		}
		catch (TaskCanceledException)
		{
			// TaskCanceledException occurs when the CancellationToken is triggered before the request completes
			// In this case, end the lookup to avoid poor user experience
		}
	}

	/// <summary>
	/// Re-evaluates favicon policy against the current URL and fetches an icon if the current settings now allow it.
	/// Intended for live settings changes while the picker is already open.
	/// </summary>
	public async Task RefreshFavicon(IApplicationSettings settings, CancellationToken cancellationToken)
	{
		if (FavIconProbed || FavIcon != null || !TryGetCurrentPageUri(out var pageUri))
		{
			return;
		}

		if (TryLoadCachedFavicon(pageUri))
		{
			return;
		}

		if (!ShouldProbeFavicon(pageUri, settings.ProbeFavicons, settings.FaviconsForDefaults, settings.Defaults))
		{
			return;
		}

		await favicon_refresh_lock.WaitAsync(cancellationToken);
		try
		{
			if (FavIconProbed || FavIcon != null || !TryGetCurrentPageUri(out pageUri))
			{
				return;
			}

			if (TryLoadCachedFavicon(pageUri))
			{
				return;
			}

			if (!ShouldProbeFavicon(pageUri, settings.ProbeFavicons, settings.FaviconsForDefaults, settings.Defaults))
			{
				return;
			}

			await FindIcon(pageUri, cancellationToken);
		}
		finally
		{
			favicon_refresh_lock.Release();
		}
	}

	private static bool TryGetCurrentPageUri(string? currentUrl, out Uri pageUri)
	{
		if (Uri.TryCreate(currentUrl, UriKind.Absolute, out var parsed))
		{
			pageUri = parsed;
			return true;
		}

		pageUri = null!;
		return false;
	}

	private bool TryGetCurrentPageUri(out Uri pageUri)
	{
		return TryGetCurrentPageUri(underlying_target_url ?? TargetURL, out pageUri);
	}

	// async void is safe here: the whole body is inside a try/catch, so no exception can escape.
	private async void FindIconInBackground(Uri pageUri, CancellationToken cancellationToken)
	{
		try
		{
			await FindIcon(pageUri, cancellationToken);
		}
		catch (OperationCanceledException)
		{
			// Application is shutting down.
		}
		catch (Exception exception)
		{
			logger.LogFaviconBackgroundFailed(exception);
		}
	}

	private async Task FindIcon(Uri pageUri, CancellationToken cancellationToken)
	{
		var timeout = new CancellationTokenSource(2000);
		await using var _ = cancellationToken.Register(timeout.Cancel);
		try
		{
			if (pageUri.IsFile)
			{
				return;
			}
			// Only http/https can be fetched; other schemes (e.g. ms-windows-store, mailto) are not supported by HttpClient
			if (pageUri.Scheme != Uri.UriSchemeHttp && pageUri.Scheme != Uri.UriSchemeHttps)
			{
				return;
			}
			FavIconProbed = true;

			// The link itself may only work once (sign-in, password reset, unsubscribe) and may carry a token,
			// so never request its path or query: only the site's own icon and root page.
			var siteRoot = new UriBuilder(pageUri.Scheme, pageUri.Host, pageUri.Port).Uri;
			logger.LogDefaultFavicon();
			if (await TryLoadIcon(new Uri(siteRoot, "/favicon.ico"), siteRoot, timeout.Token))
			{
				return;
			}

			using var result = await Client.GetAsync(siteRoot, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
			if (!result.IsSuccessStatusCode)
			{
				logger.LogFaviconFailed(result.StatusCode);
				return;
			}

			var iconUri = await FindDeclaredIcon(result.Content, siteRoot, timeout.Token);
			if (iconUri == null)
			{
				logger.LogFaviconNotFound();
				return;
			}

			logger.LogFaviconFound(iconUri.AbsoluteUri);
			await TryLoadIcon(iconUri, siteRoot, timeout.Token);
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException)
		{
			// The request failed, or the connection was lost while reading the response.
		}
		catch (RegexMatchTimeoutException)
		{
			cancellationToken.ThrowIfCancellationRequested();
		}
		catch (TaskCanceledException)
		{
			if (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
		}
	}

	private const int MaxPageBytes = 64 * 1024;
	private const int PageChunkBytes = 1024;

	/// <summary>
	/// Reads an HTML page in small chunks, only until it declares a usable icon, its head ends or
	/// <see cref="MaxPageBytes"/> is reached. Returns null if no icon was found.
	/// </summary>
	private static async Task<Uri?> FindDeclaredIcon(HttpContent page, Uri pageUri, CancellationToken cancellationToken)
	{
		if (page.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
		{
			return null;
		}

		await using var stream = await page.ReadAsStreamAsync(cancellationToken);
		var buffer = new byte[MaxPageBytes];
		var length = 0;
		var searched = 0;
		while (length < buffer.Length)
		{
			var chunk = buffer.AsMemory(length, PageChunkBytes);
			var read = await stream.ReadAtLeastAsync(chunk, chunk.Length, throwOnEndOfStream: false, cancellationToken);
			length += read;

			// Always decode as UTF-8: servers may declare a charset .NET does not support (e.g. UTF-8-SIG from Discord CDN).
			var html = Encoding.UTF8.GetString(buffer, searched, length - searched);
			var iconUri = FindDeclaredIcon(html, pageUri);
			if (
				iconUri != null
				|| read < chunk.Length // The page has ended.
				|| html.Contains("</head>", StringComparison.OrdinalIgnoreCase)
			)
			{
				return iconUri;
			}

			// Everything up to the last complete tag has been searched. Only a tag that is still open can go on in the next chunk.
			searched += buffer.AsSpan(searched, length - searched).LastIndexOf((byte)'>') + 1;
		}
		return null;
	}

	/// <summary>
	/// Returns the first icon declared in the page that is allowed by <see cref="IsSafeFaviconUri"/> and is not an SVG,
	/// which the picker cannot show; null if there is none.
	/// </summary>
	private static Uri? FindDeclaredIcon(string html, Uri pageUri)
	{
		foreach (Match link in Pattern.HtmlIconLink().Matches(html))
		{
			var href = HttpUtility.HtmlDecode(Pattern.LinkHref().Match(link.Value).Groups["url"].Value).Trim();
			if (
				href.Length > 0
				&& Uri.TryCreate(pageUri, href, out var iconUri)
				&& IsSafeFaviconUri(iconUri, pageUri)
				&& !iconUri.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
			)
			{
				return iconUri;
			}
		}
		return null;
	}

	/// <summary>
	/// Only allow http/https and same host as the page to prevent SSRF and protocol abuse.
	/// Caller must pass an absolute URI (resolve relative against page first).
	/// </summary>
	private static bool IsSafeFaviconUri(Uri iconUri, Uri pageUri)
	{
		if (iconUri.Scheme != Uri.UriSchemeHttp && iconUri.Scheme != Uri.UriSchemeHttps)
			return false;
		return string.Equals(iconUri.Host, pageUri.Host, StringComparison.OrdinalIgnoreCase);
	}

	private const int MaxFaviconBytes = 512 * 1024;

	private async Task<bool> TryLoadIcon(Uri iconUri, Uri pageUri, CancellationToken cancellationToken)
	{
		using var icon = await Client.GetAsync(iconUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
		if (!icon.IsSuccessStatusCode)
		{
			logger.LogFaviconFailed(icon.StatusCode);
			return false;
		}

		var bytes = await ReadIcon(icon.Content, cancellationToken);
		if (bytes == null)
		{
			return false;
		}

		logger.LogFaviconLoaded(iconUri.AbsoluteUri);
		FavIcon = bytes;
		SaveFaviconToCache(pageUri, bytes);
		return true;
	}

	/// <summary>
	/// Reads an icon, giving up as soon as it turns out not to be an image or to exceed <see cref="MaxFaviconBytes"/>.
	/// </summary>
	private static async Task<byte[]?> ReadIcon(HttpContent content, CancellationToken cancellationToken)
	{
		if (content.Headers.ContentLength > MaxFaviconBytes)
		{
			return null;
		}

		await using var stream = await content.ReadAsStreamAsync(cancellationToken);
		using var icon = new MemoryStream();
		var chunk = new byte[4096];
		int read;
		do
		{
			read = await stream.ReadAtLeastAsync(chunk, chunk.Length, throwOnEndOfStream: false, cancellationToken);
			if (icon.Length == 0 && !IsImage(chunk.AsSpan(0, read)))
			{
				return null;
			}
			icon.Write(chunk, 0, read);
			if (icon.Length > MaxFaviconBytes)
			{
				return null;
			}
		} while (read == chunk.Length);
		return icon.ToArray();
	}

	/// <summary>
	/// Checks for the signature of an image format the picker can show. Some sites answer a request for a missing
	/// favicon.ico with 200 OK and an HTML page, and content types for icons are unreliable.
	/// </summary>
	private static bool IsImage(ReadOnlySpan<byte> bytes) =>
		bytes.StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0]) // ICO
		|| bytes.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G'])
		|| bytes.StartsWith("GIF8"u8)
		|| bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) // JPEG
		|| bytes.StartsWith("BM"u8)
		|| (bytes.StartsWith("RIFF"u8) && bytes.Length >= 12 && bytes[8..12].SequenceEqual("WEBP"u8));

	private bool TryLoadCachedFavicon(Uri pageUri)
	{
		var cachePath = GetFaviconCachePath(pageUri);
		if (cachePath == null || !File.Exists(cachePath))
		{
			return false;
		}

		try
		{
			var bytes = File.ReadAllBytes(cachePath);
			if (bytes.Length == 0 || bytes.Length > MaxFaviconBytes)
			{
				File.Delete(cachePath);
				return false;
			}

			FavIcon = bytes;
			FavIconProbed = true;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private void SaveFaviconToCache(Uri pageUri, byte[] bytes)
	{
		var cachePath = GetFaviconCachePath(pageUri);
		if (cachePath == null || bytes.Length == 0 || bytes.Length > MaxFaviconBytes)
		{
			return;
		}

		try
		{
			var dir = Path.GetDirectoryName(cachePath);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}

			File.WriteAllBytes(cachePath, bytes);
		}
		catch
		{
			// ignored
		}
	}

	private string? GetFaviconCachePath(Uri pageUri)
	{
		var host = pageUri.IdnHost.Trim().ToLowerInvariant();
		if (string.IsNullOrWhiteSpace(host))
		{
			return null;
		}

		return Path.Combine(FaviconCacheFolder, $"{host}.bin");
	}

	/// <summary>
	/// Folder where downloaded favicons are kept, one file per host. Tests replace it to stay out of the user's cache.
	/// </summary>
	internal string FaviconCacheFolder { get; init; } =
		Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			nameof(BrowserPicker),
			"favicons"
		);

	/// <summary>
	/// Some callers (e.g. CLI tools such as the Claude CLI that launch via the BROWSER environment variable)
	/// pass the URL wrapped in quotes, e.g. <c>"https://example.com"</c>. Those literal quote characters make
	/// the value fail to parse as a <see cref="Uri"/>, leaving the host blank and skipping rule evaluation.
	/// Strip a single matched pair of surrounding double or single quotes (and surrounding whitespace).
	/// </summary>
	private static string? NormalizeRequestedUrl(string? requestedUrl)
	{
		if (requestedUrl == null)
		{
			return null;
		}

		var trimmed = requestedUrl.Trim();
		if (trimmed.Length >= 2)
		{
			var first = trimmed[0];
			var last = trimmed[^1];
			if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
			{
				trimmed = trimmed[1..^1].Trim();
			}
		}

		return trimmed;
	}

	private static (string? url, bool isSafeLinks) ResolveJumpPage(Uri uri)
	{
		return (
			from jumpPage in JumpPages
			where uri.Host.EndsWith(jumpPage.url) || uri.AbsoluteUri.StartsWith(jumpPage.url)
			let queryStringValues = HttpUtility.ParseQueryString(uri.Query)
			select (url: queryStringValues[jumpPage.parameter], jumpPage.isSafeLinks)
		).FirstOrDefault(jump => jump.url != null);
	}

	private static bool ShouldProbeFavicon(
		Uri pageUri,
		bool probeFavicons,
		bool faviconsForDefaults,
		IEnumerable<DefaultSetting> rules
	)
	{
		if (!probeFavicons)
		{
			return false;
		}

		return !faviconsForDefaults || DefaultsMatch(pageUri, rules);
	}

	private static bool DefaultsMatch(Uri url, IEnumerable<DefaultSetting> rules)
	{
		return rules.Any(rule => rule.MatchLength(url) > 0);
	}

	private async Task<string?> ResolveRedirect(Uri shortenerUri, CancellationToken cancellationToken)
	{
		if (!probe_redirects)
		{
			return null;
		}

		if (redirects_known_only && !url_shorteners.Any(s => IsSameOrSubdomain(shortenerUri.Host, s)))
		{
			return null;
		}
		var response = await Client.GetAsync(shortenerUri, cancellationToken);
		var location = response.Headers.Location;
		if (location == null)
		{
			return null;
		}
		// A relative Location such as "/x" or "//host/x" is relative to the shortener's URL.
		return (location.IsAbsoluteUri ? location : new Uri(shortenerUri, location)).OriginalString;
	}

	private static bool IsSameOrSubdomain(string host, string domain)
	{
		return host.Equals(domain, StringComparison.OrdinalIgnoreCase)
			|| host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
	}

	private const int MaxFollowedLinks = 10;

	/// <summary>
	/// Checks a jump page or redirect target before it replaces the current URL. Only http and https targets are
	/// followed, at most <see cref="MaxFollowedLinks"/> in a row and never back to a URL already visited.
	/// Otherwise the current URL is kept and the reason is logged.
	/// </summary>
	private bool TryFollow(string target, HashSet<string> visited, [NotNullWhen(true)] out Uri? followed)
	{
		string? reason = null;
		if (
			!Uri.TryCreate(target, UriKind.Absolute, out followed)
			|| target.Any(char.IsControl)
			|| target != target.Trim()
		)
		{
			reason = "it is not a valid absolute URL";
		}
		else if (followed.Scheme != Uri.UriSchemeHttp && followed.Scheme != Uri.UriSchemeHttps)
		{
			reason = "only http and https links are followed";
		}
		else if (visited.Count > MaxFollowedLinks) // The starting URL and every link followed so far.
		{
			reason = $"more than {MaxFollowedLinks} links in a row";
		}
		else if (!visited.Add(followed.AbsoluteUri))
		{
			reason = "it leads back to a URL already visited";
		}

		if (reason != null)
		{
			logger.LogLinkTargetNotFollowed(target, reason);
			followed = null;
		}
		return followed != null;
	}

	/// <summary>
	/// Returns the URL to pass to the browser. For file URLs, may expand to a local path when <paramref name="expandFileUrls"/> is true.
	/// </summary>
	/// <param name="expandFileUrls">When true, file:// URLs are returned as local paths.</param>
	/// <param name="openOriginalSafeLinks">
	/// When true and the link was unwrapped from Microsoft Safe Links, returns the Safe Links URL instead,
	/// unless the URL has been edited since.
	/// </param>
	/// <returns>The URL or path to open, or null if none.</returns>
	public string? GetTargetUrl(bool expandFileUrls, bool openOriginalSafeLinks = false)
	{
		if (uri == null)
		{
			return null;
		}
		if (openOriginalSafeLinks && safe_links_url != null && UnderlyingTargetURL == resolved_target_url)
		{
			return safe_links_url;
		}
		if (uri.IsFile && expandFileUrls)
		{
			return uri.LocalPath;
		}
		return UnderlyingTargetURL ?? TargetURL;
	}

	/// <summary>
	/// The URL as originally passed to the application.
	/// </summary>
	public string? TargetURL { get; }

	/// <summary>
	/// The resolved URL after following shorteners or jump pages; same as <see cref="TargetURL"/> if no resolution occurred.
	/// </summary>
	public string? UnderlyingTargetURL
	{
		get => underlying_target_url;
		set
		{
			if (SetProperty(ref underlying_target_url, value))
			{
				OnPropertyChanged(nameof(DisplayURL));
				OnPropertyChanged(nameof(SecurityPresentation));
				OnPropertyChanged(nameof(RegistrableDomain));
				OnPropertyChanged(nameof(CanRememberRegistrableDomain));
			}
		}
	}

	/// <summary>
	/// True when the URL was resolved from a known shortener.
	/// </summary>
	public bool IsShortenedURL
	{
		get => is_shortened_url;
		set => SetProperty(ref is_shortened_url, value);
	}

	/// <summary>
	/// Host name of the (possibly resolved) URL; null for file URLs.
	/// </summary>
	public string? HostName
	{
		get => host_name;
		set
		{
			if (SetProperty(ref host_name, value))
			{
				OnPropertyChanged(nameof(CanRememberChoice));
				OnPropertyChanged(nameof(CanRememberRegistrableDomain));
				OnPropertyChanged(nameof(FolderPath));
				OnPropertyChanged(nameof(CanRememberFolder));
			}
		}
	}

	/// <summary>
	/// True when the current URL has a host that can be stored as a hostname default.
	/// </summary>
	public bool CanRememberChoice => !string.IsNullOrWhiteSpace(HostName);

	/// <summary>
	/// Folder of the current URL when it is a local or network file (for example <c>C:\Reports\</c>); otherwise null.
	/// </summary>
	public string? FolderPath => FileFolder.Of(uri);

	/// <summary>
	/// True when the current URL is a file whose folder can be stored as a <see cref="MatchType.Folder"/> default.
	/// </summary>
	public bool CanRememberFolder => FolderPath != null;

	/// <summary>
	/// Registrable domain derived from the current display URL, if it can be classified locally.
	/// </summary>
	public string? RegistrableDomain => SecurityPresentation.RegistrableDomain;

	/// <summary>
	/// True when the registrable domain is a useful broader default than the full host.
	/// </summary>
	public bool CanRememberRegistrableDomain =>
		!string.IsNullOrWhiteSpace(RegistrableDomain)
		&& !string.Equals(RegistrableDomain, HostName, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Favicon image bytes loaded from the target page, if available.
	/// </summary>
	public byte[]? FavIcon
	{
		get => fav_icon;
		private set => SetProperty(ref fav_icon, value);
	}

	/// <summary>
	/// True when a network favicon probe was attempted for the current URL.
	/// </summary>
	public bool FavIconProbed
	{
		get => fav_icon_probed;
		private set => SetProperty(ref fav_icon_probed, value);
	}

	/// <summary>
	/// The URL to display in the UI (underlying resolved URL or original target).
	/// </summary>
	public string? DisplayURL => UnderlyingTargetURL ?? TargetURL;

	/// <summary>
	/// Local-only URL presentation hints derived from <see cref="DisplayURL"/>.
	/// </summary>
	public UrlSecurityPresentation SecurityPresentation => UrlSecurityPresentation.FromDisplayUrl(DisplayURL);

	/// <summary>
	/// Default list of URL shortener host names used to resolve redirects.
	/// </summary>
	public static readonly string[] DefaultUrlShorteners =
	[
		"safelinks.protection.outlook.com",
		"aka.ms",
		"fwd.olsvc.com",
		"t.co",
		"bit.ly",
		"goo.gl",
		"tinyurl.com",
		"ow.ly",
		"is.gd",
		"buff.ly",
		"adf.ly",
		"bit.do",
		"mcaf.ee",
		"su.pr",
		"go.microsoft.com",
		"linkprotect.cudasvc.com",
		"dub.sh",
		"shorturl.at",
	];

	private static readonly List<(string url, string parameter, bool isSafeLinks)> JumpPages =
	[
		("safelinks.protection.outlook.com", "url", true),
		("https://statics.teams.cdn.office.net/evergreen-assets/safelinks/", "url", true),
		("https://staticsint.teams.cdn.office.net/evergreen-assets/safelinks/", "url", true),
		("https://l.facebook.com/l.php", "u", false),
	];

	private Uri? uri;
	private string? underlying_target_url;
	private string? resolved_target_url;
	private string? safe_links_url;
	private bool is_shortened_url;
	private string? host_name;
	private byte[]? fav_icon;
	private bool fav_icon_probed;
	private readonly List<string> url_shorteners;
	private readonly List<DefaultSetting> defaults;
	private readonly SemaphoreSlim favicon_refresh_lock = new(1, 1);

	// Without MaxResponseDrainSize = 0, up to 1 MB of a response that is not read to its end is still downloaded.
	private static readonly HttpClient Client = new(
		new SocketsHttpHandler { AllowAutoRedirect = false, MaxResponseDrainSize = 0 }
	);
	private readonly bool probe_redirects;
	private readonly bool redirects_known_only;
	private readonly bool probe_favicons;
	private readonly bool favicons_for_defaults;
}
