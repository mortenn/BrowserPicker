using System.Collections.Generic;
using System.Linq;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

public sealed record MatchTypeOption(string Label, MatchType Type)
{
	public override string ToString() => Label;
}

public static class MatchTypeOptions
{
	/// <summary>
	/// The match types a rule on the Defaults tab can use. <see cref="MatchType.Default"/> is left out:
	/// the fallback browser in Behaviour covers it.
	/// </summary>
	public static IReadOnlyList<MatchTypeOption> ForRules { get; } =
	[
		new(Strings.MatchType_Hostname, MatchType.Hostname),
		new(Strings.MatchType_Prefix, MatchType.Prefix),
		new(Strings.MatchType_Regex, MatchType.Regex),
		new(Strings.MatchType_Contains, MatchType.Contains),
		new(Strings.MatchType_Folder, MatchType.Folder),
	];

	/// <summary>
	/// Describes a rule by its match type, pattern and source app.
	/// </summary>
	public static string Describe(DefaultSetting rule)
	{
		var type = ForRules.FirstOrDefault(option => option.Type == rule.Type)?.Label;
		var parts = new[] { type ?? rule.Type.ToString(), rule.Pattern, rule.SourceApp };
		return string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
	}
}
