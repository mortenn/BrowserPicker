using System;
using System.Linq;

namespace BrowserPicker.Common;

/// <summary>
/// Builds the command line used to open a URL in a browser.
/// </summary>
public static class LaunchArguments
{
	/// <summary>
	/// Joins the browser's arguments, the profile arguments, the privacy arguments and the quoted URL, in that order.
	/// </summary>
	/// <param name="commandArgs">Arguments configured for the browser.</param>
	/// <param name="profileArgs">Arguments that select a profile.</param>
	/// <param name="privacyArgs">Arguments for private mode, or null when not opening in private mode.</param>
	/// <param name="url">The URL to open.</param>
	/// <returns>The argument string to pass to the browser executable.</returns>
	/// <exception cref="ArgumentException">The URL cannot be passed safely; see <see cref="Quote"/>.</exception>
	public static string Build(string? commandArgs, string? profileArgs, string? privacyArgs, string url)
	{
		return Join(commandArgs, Join(profileArgs, PrefixUrl(privacyArgs, Quote(url))));
	}

	/// <summary>
	/// Quotes the URL as a single command-line argument, so nothing inside it can end the argument early.
	/// A quote character is percent-encoded as %22: valid URLs and Windows paths never contain one, and without it
	/// the argument reads the same under CommandLineToArgvW (used by browsers) and cmd.exe (used for .bat/.cmd files).
	/// Trailing backslashes are doubled, so CommandLineToArgvW does not read the closing quote as escaped.
	/// </summary>
	/// <exception cref="ArgumentException">
	/// The URL starts with "-" or "/", which browsers read as a switch even when quoted, or it has leading or trailing
	/// whitespace or a control character.
	/// </exception>
	private static string Quote(string url)
	{
		if (url.Any(char.IsControl))
		{
			throw new ArgumentException("The URL contains a control character.", nameof(url));
		}
		if (url.Length > 0 && (char.IsWhiteSpace(url[0]) || char.IsWhiteSpace(url[^1])))
		{
			throw new ArgumentException("The URL starts or ends with whitespace.", nameof(url));
		}
		if (url.StartsWith('-') || url.StartsWith('/'))
		{
			throw new ArgumentException(
				"The URL starts with '-' or '/', so the browser would read it as a switch.",
				nameof(url)
			);
		}

		var escaped = url.Replace("\"", "%22");
		var trailingBackslashes = escaped.Length - escaped.TrimEnd('\\').Length;
		return "\"" + escaped + new string('\\', trailingBackslashes) + "\"";
	}

	/// <summary>
	/// Puts the privacy arguments right before the URL. The built-in ones end with a space, but a user may type
	/// "--incognito" without one, which the browser would otherwise receive as "--incognitohttps://…".
	/// Arguments ending with "=" stay attached on purpose, for switches such as "--app=".
	/// </summary>
	private static string PrefixUrl(string? privacyArgs, string quotedUrl)
	{
		if (string.IsNullOrEmpty(privacyArgs))
		{
			return quotedUrl;
		}

		var last = privacyArgs[^1];
		return char.IsWhiteSpace(last) || last == '=' ? privacyArgs + quotedUrl : privacyArgs + " " + quotedUrl;
	}

	private static string Join(string? first, string second)
	{
		return string.IsNullOrEmpty(first) ? second : first + " " + second;
	}
}
