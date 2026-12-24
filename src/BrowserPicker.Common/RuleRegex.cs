using System;
using System.Text.RegularExpressions;

namespace BrowserPicker.Common;

/// <summary>
/// The regular expression of a <see cref="MatchType.Regex"/> rule. The pattern is parsed once, and neither an invalid
/// nor a slow one can stop links from opening: both count as no match.
/// </summary>
internal sealed class RuleRegex
{
	internal static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

	private readonly Regex? regex;
	private string? timed_out_url;
	private string? unreported_problem;

	internal RuleRegex(string pattern)
	{
		try
		{
			regex = new Regex(pattern, RegexOptions.None, MatchTimeout);
		}
		catch (ArgumentException e)
		{
			Error = e.Message;
			unreported_problem = e.Message;
		}
	}

	/// <summary>
	/// Why the pattern is invalid, or null when it is valid.
	/// </summary>
	internal string? Error { get; }

	/// <summary>
	/// Returns the length of the first match in the URL; 0 when there is none, the pattern is invalid or matching
	/// takes longer than <see cref="MatchTimeout"/>.
	/// </summary>
	internal int MatchLength(string url)
	{
		// Rules are checked several times for one link, and it should only wait for a slow pattern once.
		if (regex == null || url == timed_out_url)
		{
			return 0;
		}

		try
		{
			return regex.Match(url).Length;
		}
		catch (RegexMatchTimeoutException)
		{
			if (timed_out_url == null)
			{
				unreported_problem = $"matching took longer than {MatchTimeout.TotalMilliseconds} ms";
			}
			timed_out_url = url;
			return 0;
		}
	}

	/// <summary>
	/// Returns why the pattern was skipped the first time it is called after a problem, then null, so that it is
	/// logged once.
	/// </summary>
	internal string? TakeProblem()
	{
		var problem = unreported_problem;
		unreported_problem = null;
		return problem;
	}
}
