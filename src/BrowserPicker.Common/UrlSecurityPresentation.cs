using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

public enum UrlSecuritySchemeState
{
	Secure,
	Insecure,
	Neutral,
}

public enum UrlDisplaySegmentKind
{
	Other,
	Scheme,
	UserInfo,
	Host,
	RegistrableDomain,
	NonAsciiHost,
	FileRoot,
	FileName,
	Path,
	Query,
	Fragment,
}

public sealed record UrlDisplaySegment(string Text, UrlDisplaySegmentKind Kind);

public sealed record UrlToolTipLine(string Label, string Value);

public sealed partial record UrlSecurityPresentation(
	IReadOnlyList<UrlDisplaySegment> Segments,
	string SchemeLabel,
	UrlSecuritySchemeState SchemeState,
	string SchemeToolTip,
	string ToolTip,
	IReadOnlyList<UrlToolTipLine> ToolTipLines,
	string? RegistrableDomain
)
{
	private static readonly IdnMapping Idn = new();

	private static readonly (string Suffix, int LabelCount)[] KnownMultiPartSuffixes =
	[
		("co.uk", 2),
		("org.uk", 2),
		("ac.uk", 2),
		("gov.uk", 2),
		("com.au", 2),
		("net.au", 2),
		("org.au", 2),
		("co.nz", 2),
		("com.br", 2),
		("com.tr", 2),
		("co.jp", 2),
	];

	public static UrlSecurityPresentation FromDisplayUrl(string? displayUrl)
	{
		if (string.IsNullOrWhiteSpace(displayUrl))
		{
			return new(
				Array.Empty<UrlDisplaySegment>(),
				string.Empty,
				UrlSecuritySchemeState.Neutral,
				Strings.Picker_UrlNothingToInspect,
				string.Empty,
				Array.Empty<UrlToolTipLine>(),
				null
			);
		}

		if (!Uri.TryCreate(displayUrl, UriKind.Absolute, out var uri))
		{
			return new(
				[new UrlDisplaySegment(displayUrl, UrlDisplaySegmentKind.Other)],
				"URL",
				UrlSecuritySchemeState.Neutral,
				Strings.Picker_UrlNotAbsolute,
				displayUrl,
				[new UrlToolTipLine(Strings.Picker_UrlLabelUrl, Strings.Picker_UrlNotAbsolute)],
				null
			);
		}

		var schemeState = GetSchemeState(uri);
		var schemeLabel = uri.Scheme.ToUpperInvariant();
		if (uri.IsFile)
		{
			var filePath = GetCanonicalFilePath(uri);
			var fileToolTipLines = BuildFileToolTipLines(uri, filePath);
			return new(
				BuildFileSegments(filePath),
				schemeLabel,
				schemeState,
				BuildSchemeToolTip(uri, schemeState),
				BuildToolTip(fileToolTipLines),
				fileToolTipLines,
				null
			);
		}

		var segments = BuildSegments(
			displayUrl,
			uri,
			out var registrableDomain,
			out var unicodeHost,
			out var asciiHost
		);
		var schemeToolTip = BuildSchemeToolTip(uri, schemeState);
		var toolTipLines = BuildToolTipLines(uri, schemeToolTip, registrableDomain, unicodeHost, asciiHost);

		return new(
			segments,
			schemeLabel,
			schemeState,
			schemeToolTip,
			BuildToolTip(toolTipLines),
			toolTipLines,
			registrableDomain
		);
	}

	private static string GetCanonicalFilePath(Uri uri)
	{
		var path = uri.LocalPath.Replace('/', '\\');
		if (path.Length >= 2 && path[1] == ':')
		{
			path = char.ToUpperInvariant(path[0]) + path[1..];
		}

		return path;
	}

	private static IReadOnlyList<UrlDisplaySegment> BuildFileSegments(string filePath)
	{
		if (filePath.Length >= 2 && filePath[1] == ':')
		{
			return BuildRootedFileSegments(filePath[..2], filePath[2..]);
		}

		if (filePath.StartsWith(@"\\", StringComparison.Ordinal))
		{
			var serverEnd = filePath.IndexOf('\\', 2);
			if (serverEnd > 2)
			{
				return BuildRootedFileSegments(filePath[..serverEnd], filePath[serverEnd..]);
			}
		}

		return BuildPathSegments(filePath);
	}

	private static IReadOnlyList<UrlDisplaySegment> BuildRootedFileSegments(string root, string remainingPath)
	{
		var segments = new List<UrlDisplaySegment> { new(root, UrlDisplaySegmentKind.FileRoot) };
		segments.AddRange(BuildPathSegments(remainingPath));
		return segments;
	}

	private static IReadOnlyList<UrlDisplaySegment> BuildPathSegments(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return [];
		}

		var fileNameStart = path.LastIndexOf('\\') + 1;
		if (fileNameStart <= 0 || fileNameStart >= path.Length)
		{
			return [new UrlDisplaySegment(path, UrlDisplaySegmentKind.Path)];
		}

		return
		[
			new UrlDisplaySegment(path[..fileNameStart], UrlDisplaySegmentKind.Path),
			new UrlDisplaySegment(path[fileNameStart..], UrlDisplaySegmentKind.FileName),
		];
	}

	private static IReadOnlyList<UrlToolTipLine> BuildFileToolTipLines(Uri uri, string filePath)
	{
		return
		[
			new UrlToolTipLine(Strings.Picker_UrlLabelScheme, BuildSchemeToolTip(uri, UrlSecuritySchemeState.Neutral)),
			new UrlToolTipLine(Strings.Picker_UrlLabelPath, filePath),
			new UrlToolTipLine(Strings.Picker_UrlLabelNote, Strings.Picker_UrlNoNetworkRequest),
		];
	}

	private static UrlSecuritySchemeState GetSchemeState(Uri uri)
	{
		return uri.Scheme switch
		{
			"https" => UrlSecuritySchemeState.Secure,
			"http" => UrlSecuritySchemeState.Insecure,
			_ => UrlSecuritySchemeState.Neutral,
		};
	}

	private static string BuildSchemeToolTip(Uri uri, UrlSecuritySchemeState schemeState)
	{
		return schemeState switch
		{
			UrlSecuritySchemeState.Secure => Strings.Picker_UrlSchemeHttps,
			UrlSecuritySchemeState.Insecure => Strings.Picker_UrlSchemeHttp,
			_ => string.Format(Strings.Picker_UrlSchemeLocal, uri.Scheme.ToUpperInvariant()),
		};
	}

	private static IReadOnlyList<UrlToolTipLine> BuildToolTipLines(
		Uri uri,
		string schemeToolTip,
		string? registrableDomain,
		string? unicodeHost,
		string? asciiHost
	)
	{
		var lines = new List<UrlToolTipLine> { new(Strings.Picker_UrlLabelScheme, schemeToolTip) };

		if (!string.IsNullOrWhiteSpace(unicodeHost))
		{
			lines.Add(new UrlToolTipLine(Strings.Picker_UrlLabelHost, unicodeHost));
		}

		if (!string.IsNullOrWhiteSpace(registrableDomain))
		{
			lines.Add(new UrlToolTipLine(Strings.Picker_UrlLabelHighlightedDomain, registrableDomain));
		}

		if (
			!string.IsNullOrWhiteSpace(unicodeHost)
			&& !string.IsNullOrWhiteSpace(asciiHost)
			&& !string.Equals(unicodeHost, asciiHost, StringComparison.OrdinalIgnoreCase)
		)
		{
			lines.Add(new UrlToolTipLine(Strings.Picker_UrlLabelIdnAscii, asciiHost));
		}

		if (!string.IsNullOrWhiteSpace(unicodeHost))
		{
			lines.AddRange(
				BuildDeceptiveShapeNotes(uri, unicodeHost)
					.Select(note => new UrlToolTipLine(Strings.Picker_UrlLabelNote, note))
			);
		}

		lines.Add(new UrlToolTipLine(Strings.Picker_UrlLabelNote, Strings.Picker_UrlNoNetworkRequest));
		return lines;
	}

	/// <summary>
	/// Describes link shapes that are often used to disguise where a link leads. Ordinary links give no notes.
	/// </summary>
	private static IEnumerable<string> BuildDeceptiveShapeNotes(Uri uri, string unicodeHost)
	{
		if (uri.UserInfo.Length > 0)
		{
			yield return string.Format(Strings.Picker_UrlNoteUserInfo, unicodeHost);
		}

		if (IPAddress.TryParse(unicodeHost, out var address))
		{
			// The parsed address also reveals disguised forms, such as 3221225985 for 192.0.2.1.
			yield return string.Format(Strings.Picker_UrlNoteIpAddress, address);
		}

		// Uri only knows the default port of well-known schemes, and reports every port of other schemes as unusual.
		if (!uri.IsDefaultPort && UriParser.IsKnownScheme(uri.Scheme))
		{
			yield return string.Format(Strings.Picker_UrlNotePort, uri.Port, uri.Scheme.ToUpperInvariant());
		}

		foreach (var label in unicodeHost.Split('.').Where(MixesScripts))
		{
			yield return string.Format(Strings.Picker_UrlNoteMixedScripts, label);
		}
	}

	/// <summary>
	/// True when the label combines scripts that are not normally written together, such as Latin with Cyrillic
	/// look-alikes. Windows checks this by the "Highly Restrictive" level of Unicode Technical Standard #39, which
	/// allows the usual mixes in Japanese, Chinese and Korean.
	/// </summary>
	/// <param name="label">One label of a host name, in Unicode rather than punycode.</param>
	private static bool MixesScripts(string label)
	{
		if (!ContainsNonAscii(label))
		{
			return false;
		}

		// After an error, the other calls do nothing and the check reports no problem.
		var error = 0;
		try
		{
			var checker = OpenSpoofChecker(ref error);
			SetRestrictionLevel(checker, HighlyRestrictive);
			SetChecks(checker, RestrictionLevelCheck, ref error);
			var failedChecks = CheckSpoof(checker, label, label.Length, 0, ref error);
			CloseSpoofChecker(checker);
			return failedChecks != 0;
		}
		catch (DllNotFoundException)
		{
			// Windows has icu.dll since Windows 10 version 1903.
			return false;
		}
	}

	private const int HighlyRestrictive = 0x30000000;
	private const int RestrictionLevelCheck = 16;

	// Only the copy in the system folder is loaded, never one next to the portable app.
	[LibraryImport("icu.dll", EntryPoint = "uspoof_open")]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	private static partial nint OpenSpoofChecker(ref int error);

	[LibraryImport("icu.dll", EntryPoint = "uspoof_setRestrictionLevel")]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	private static partial void SetRestrictionLevel(nint checker, int level);

	[LibraryImport("icu.dll", EntryPoint = "uspoof_setChecks")]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	private static partial void SetChecks(nint checker, int checks, ref int error);

	[LibraryImport("icu.dll", EntryPoint = "uspoof_check", StringMarshalling = StringMarshalling.Utf16)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	private static partial int CheckSpoof(nint checker, string label, int length, nint position, ref int error);

	[LibraryImport("icu.dll", EntryPoint = "uspoof_close")]
	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	private static partial void CloseSpoofChecker(nint checker);

	private static string BuildToolTip(IReadOnlyList<UrlToolTipLine> lines)
	{
		return string.Join(
			Environment.NewLine,
			lines.Select(line => string.Format(Strings.Common_LabelValue, line.Label, line.Value))
		);
	}

	private static IReadOnlyList<UrlDisplaySegment> BuildSegments(
		string displayUrl,
		Uri uri,
		out string? registrableDomain,
		out string? unicodeHost,
		out string? asciiHost
	)
	{
		registrableDomain = null;
		unicodeHost = null;
		asciiHost = null;

		if (!TryGetHostRange(displayUrl, out var hostStart, out var hostLength))
		{
			return BuildSchemeOnlySegments(displayUrl);
		}

		var segments = new List<UrlDisplaySegment>();
		var authorityStart = displayUrl.IndexOf("//", StringComparison.Ordinal) + 2;
		AddIfNotEmpty(segments, displayUrl[..authorityStart], UrlDisplaySegmentKind.Scheme);
		AddIfNotEmpty(segments, displayUrl[authorityStart..hostStart], UrlDisplaySegmentKind.UserInfo);

		var hostText = displayUrl.Substring(hostStart, hostLength);
		asciiHost = GetAsciiHost(uri, hostText);
		unicodeHost = GetUnicodeHost(asciiHost);
		var hostDisplayText =
			!string.IsNullOrWhiteSpace(unicodeHost)
			&& !string.Equals(unicodeHost, asciiHost, StringComparison.OrdinalIgnoreCase)
				? unicodeHost
				: hostText;
		AddHostSegments(segments, hostDisplayText, asciiHost, out registrableDomain);

		AddTrailingSegments(segments, displayUrl[(hostStart + hostLength)..]);

		return segments;
	}

	private static IReadOnlyList<UrlDisplaySegment> BuildSchemeOnlySegments(string displayUrl)
	{
		var schemeEnd = displayUrl.IndexOf(':');
		if (schemeEnd < 0)
		{
			return [new UrlDisplaySegment(displayUrl, UrlDisplaySegmentKind.Other)];
		}

		var segments = new List<UrlDisplaySegment>();
		var pathStart = schemeEnd + 1;
		if (displayUrl[pathStart..].StartsWith("//", StringComparison.Ordinal))
		{
			pathStart += 2;
		}

		AddIfNotEmpty(segments, displayUrl[..pathStart], UrlDisplaySegmentKind.Scheme);
		AddTrailingSegments(segments, displayUrl[pathStart..]);
		return segments;
	}

	private static bool TryGetHostRange(string displayUrl, out int hostStart, out int hostLength)
	{
		hostStart = 0;
		hostLength = 0;

		var schemeSeparator = displayUrl.IndexOf(':');
		if (schemeSeparator < 0 || schemeSeparator + 2 >= displayUrl.Length)
		{
			return false;
		}

		var authorityStart = schemeSeparator + 1;
		if (!displayUrl[authorityStart..].StartsWith("//", StringComparison.Ordinal))
		{
			return false;
		}

		authorityStart += 2;
		var authorityEnd = displayUrl.IndexOfAny(['/', '?', '#'], authorityStart);
		if (authorityEnd < 0)
		{
			authorityEnd = displayUrl.Length;
		}

		var authority = displayUrl[authorityStart..authorityEnd];
		var userInfoEnd = authority.LastIndexOf('@');
		hostStart = authorityStart + userInfoEnd + 1;
		if (hostStart >= authorityEnd)
		{
			return false;
		}

		if (displayUrl[hostStart] == '[')
		{
			var bracketEnd = displayUrl.IndexOf(']', hostStart + 1);
			if (bracketEnd < 0 || bracketEnd >= authorityEnd)
			{
				return false;
			}

			hostLength = bracketEnd - hostStart + 1;
			return true;
		}

		var hostEnd = displayUrl.IndexOf(':', hostStart, authorityEnd - hostStart);
		if (hostEnd < 0)
		{
			hostEnd = authorityEnd;
		}

		hostLength = hostEnd - hostStart;
		return hostLength > 0;
	}

	private static string? GetAsciiHost(Uri uri, string hostText)
	{
		var host = TrimHost(hostText);
		if (string.IsNullOrWhiteSpace(host))
		{
			return null;
		}

		if (IPAddress.TryParse(host, out _))
		{
			return host;
		}

		try
		{
			return Idn.GetAscii(host).TrimEnd('.').ToLowerInvariant();
		}
		catch
		{
			return string.IsNullOrWhiteSpace(uri.IdnHost) ? host : uri.IdnHost.TrimEnd('.').ToLowerInvariant();
		}
	}

	private static string? GetUnicodeHost(string? asciiHost)
	{
		if (string.IsNullOrWhiteSpace(asciiHost) || IPAddress.TryParse(asciiHost, out _))
		{
			return asciiHost;
		}

		try
		{
			return Idn.GetUnicode(asciiHost).TrimEnd('.');
		}
		catch
		{
			return asciiHost;
		}
	}

	private static void AddHostSegments(
		List<UrlDisplaySegment> segments,
		string hostText,
		string? asciiHost,
		out string? registrableDomain
	)
	{
		registrableDomain = null;
		var displayHost = TrimHost(hostText);
		if (string.IsNullOrWhiteSpace(displayHost) || string.IsNullOrWhiteSpace(asciiHost))
		{
			AddIfNotEmpty(segments, hostText, UrlDisplaySegmentKind.Host);
			return;
		}

		var labels = displayHost.TrimEnd('.').Split('.');
		var registrableLabelCount = GetRegistrableLabelCount(asciiHost);
		if (registrableLabelCount is null || labels.Length < registrableLabelCount)
		{
			AddIfNotEmpty(
				segments,
				hostText,
				ContainsNonAscii(hostText) ? UrlDisplaySegmentKind.NonAsciiHost : UrlDisplaySegmentKind.Host
			);
			return;
		}

		var registrableStart = labels.Length - registrableLabelCount.Value;
		registrableDomain = GetRegistrableDomain(asciiHost, registrableLabelCount.Value);

		for (var i = 0; i < labels.Length; i++)
		{
			if (i > 0)
			{
				segments.Add(
					new UrlDisplaySegment(
						".",
						i >= registrableStart ? UrlDisplaySegmentKind.RegistrableDomain : UrlDisplaySegmentKind.Host
					)
				);
			}

			var kind = i >= registrableStart ? UrlDisplaySegmentKind.RegistrableDomain : UrlDisplaySegmentKind.Host;
			AddHostLabelSegments(segments, labels[i], kind);
		}

		if (hostText.EndsWith(".", StringComparison.Ordinal))
		{
			segments.Add(new UrlDisplaySegment(".", UrlDisplaySegmentKind.Host));
		}
	}

	private static int? GetRegistrableLabelCount(string asciiHost)
	{
		var normalized = asciiHost.TrimEnd('.').ToLowerInvariant();
		if (string.IsNullOrWhiteSpace(normalized) || IPAddress.TryParse(normalized, out _))
		{
			return null;
		}

		var labels = normalized.Split('.', StringSplitOptions.RemoveEmptyEntries);
		if (labels.Length < 2)
		{
			return null;
		}

		foreach (var suffix in KnownMultiPartSuffixes)
		{
			if (
				normalized.EndsWith($".{suffix.Suffix}", StringComparison.OrdinalIgnoreCase)
				&& labels.Length > suffix.LabelCount
			)
			{
				return suffix.LabelCount + 1;
			}
		}

		return labels[^1].All(c => c is >= 'a' and <= 'z') ? 2 : null;
	}

	private static string GetRegistrableDomain(string asciiHost, int registrableLabelCount)
	{
		var labels = asciiHost.TrimEnd('.').Split('.', StringSplitOptions.RemoveEmptyEntries);
		return string.Join('.', labels.Skip(labels.Length - registrableLabelCount));
	}

	private static string TrimHost(string hostText)
	{
		var host = hostText;
		if (host.StartsWith("[", StringComparison.Ordinal) && host.EndsWith("]", StringComparison.Ordinal))
		{
			host = host[1..^1];
		}

		return host.TrimEnd('.');
	}

	private static void AddTrailingSegments(List<UrlDisplaySegment> segments, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}

		var queryStart = text.IndexOf('?');
		var fragmentStart = text.IndexOf('#');
		var pathEnd = text.Length;
		if (queryStart >= 0)
		{
			pathEnd = queryStart;
		}
		else if (fragmentStart >= 0)
		{
			pathEnd = fragmentStart;
		}

		AddIfNotEmpty(segments, text[..pathEnd], UrlDisplaySegmentKind.Path);

		if (queryStart >= 0)
		{
			var queryEnd = fragmentStart >= 0 && fragmentStart > queryStart ? fragmentStart : text.Length;
			AddIfNotEmpty(segments, text[queryStart..queryEnd], UrlDisplaySegmentKind.Query);
		}

		if (fragmentStart >= 0)
		{
			AddIfNotEmpty(segments, text[fragmentStart..], UrlDisplaySegmentKind.Fragment);
		}
	}

	private static bool ContainsNonAscii(string text)
	{
		return text.Any(c => c > 0x7f);
	}

	private static void AddHostLabelSegments(List<UrlDisplaySegment> segments, string label, UrlDisplaySegmentKind kind)
	{
		if (string.IsNullOrEmpty(label))
		{
			return;
		}

		var segmentStart = 0;
		for (var i = 0; i < label.Length; i++)
		{
			if (label[i] <= 0x7f)
			{
				continue;
			}

			AddIfNotEmpty(segments, label[segmentStart..i], kind);
			segments.Add(new UrlDisplaySegment(label[i].ToString(), UrlDisplaySegmentKind.NonAsciiHost));
			segmentStart = i + 1;
		}

		AddIfNotEmpty(segments, label[segmentStart..], kind);
	}

	private static void AddIfNotEmpty(List<UrlDisplaySegment> segments, string text, UrlDisplaySegmentKind kind)
	{
		if (!string.IsNullOrEmpty(text))
		{
			segments.Add(new UrlDisplaySegment(text, kind));
		}
	}
}
