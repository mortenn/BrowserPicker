using System.Text.RegularExpressions;

namespace BrowserPicker.Common;

/// <summary>
/// Compiled regex patterns used for HTML and URL parsing (e.g. favicon discovery).
/// </summary>
internal static partial class Pattern
{
	/// <summary>
	/// Matches HTML link elements with rel="icon" or rel="shortcut icon" for favicon discovery.
	/// </summary>
	[GeneratedRegex(
		"<link\\s[^>]*?\\brel\\s*=\\s*[\"']?(?:shortcut\\s+)?icon(?=[\"'\\s/>])[^>]*>",
		RegexOptions.IgnoreCase,
		100
	)]
	public static partial Regex HtmlIconLink();

	/// <summary>
	/// Matches the href attribute of an HTML element; the <c>url</c> group holds its value, absolute or relative.
	/// </summary>
	[GeneratedRegex(
		"\\shref\\s*=\\s*(?:\"(?<url>[^\"]*)\"|'(?<url>[^']*)'|(?<url>[^\\s\"'>]+))",
		RegexOptions.IgnoreCase,
		100
	)]
	public static partial Regex LinkHref();
}
