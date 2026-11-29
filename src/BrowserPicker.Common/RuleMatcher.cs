using System;
using System.Collections.Generic;
using System.Linq;

namespace BrowserPicker.Common;

/// <summary>
/// A rule that matches a link, with the length of its URL match.
/// </summary>
/// <param name="Rule">The matching rule.</param>
/// <param name="MatchLength">The length of the URL match; always greater than 0.</param>
public readonly record struct RuleMatch(DefaultSetting Rule, int MatchLength);

/// <summary>
/// Finds the rules that match a link and orders them by precedence.
/// </summary>
public static class RuleMatcher
{
	/// <summary>
	/// Returns every rule that matches the URL and source app, best first.
	/// Rules with a source app condition come before rules without one, because they are more specific
	/// to this link; within each group the longest URL match wins, and equal matches keep the order of the rules.
	/// </summary>
	/// <param name="rules">The configured rules.</param>
	/// <param name="url">The URL of the link.</param>
	/// <param name="sourceApp">Process name of the app that opened the link, or null when it is unknown.</param>
	public static List<RuleMatch> FindMatches(IEnumerable<DefaultSetting> rules, Uri url, string? sourceApp) =>
		[
			.. rules
				.Select(rule => new RuleMatch(rule, rule.MatchLength(url, sourceApp)))
				.Where(match => match.MatchLength > 0)
				.OrderByDescending(match => match.Rule.HasSourceApp)
				.ThenByDescending(match => match.MatchLength),
		];
}
