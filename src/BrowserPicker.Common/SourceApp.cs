using System;

namespace BrowserPicker.Common;

/// <summary>
/// Helpers for the app that opened a link (the source app), identified by its process name, for example <c>ms-teams</c>.
/// </summary>
public static class SourceApp
{
	/// <summary>
	/// How an unknown source app is shown in the log and the tester.
	/// </summary>
	public const string UnknownDisplayName = "(unknown)";

	/// <summary>
	/// Normalises a process name or a rule's source app: trims it and drops a trailing <c>.exe</c>.
	/// </summary>
	/// <param name="name">A process name, an executable file name such as <c>Teams.exe</c>, or null.</param>
	/// <returns>The normalised name, or null when <paramref name="name"/> is empty.</returns>
	public static string? Normalize(string? name)
	{
		var trimmed = name?.Trim();
		if (trimmed != null && trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			trimmed = trimmed[..^4].TrimEnd();
		}
		return string.IsNullOrEmpty(trimmed) ? null : trimmed;
	}

	/// <summary>
	/// True when the detected source app is the one a rule asks for. Names are compared ignoring case.
	/// An unknown source app (null or empty) never matches.
	/// </summary>
	/// <param name="condition">The rule's source app.</param>
	/// <param name="detected">The process name of the app that opened the link, or null when it is unknown.</param>
	public static bool Matches(string? condition, string? detected)
	{
		var wanted = Normalize(condition);
		var actual = Normalize(detected);
		return wanted != null && actual != null && string.Equals(wanted, actual, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// The name to show for a detected source app: the process name, or <see cref="UnknownDisplayName"/>.
	/// </summary>
	public static string Display(string? detected) => Normalize(detected) ?? UnknownDisplayName;
}
