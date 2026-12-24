using System;
using System.Collections.Generic;
using System.Linq;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

/// <summary>
/// Puts into words what happened when Browser Picker decided where a link goes, for the Test defaults tab.
/// It decides nothing itself: every property is filled with what the real decision saw.
/// </summary>
public sealed class LinkExplanation
{
	/// <summary>A titled part of the explanation, with one or more lines of text.</summary>
	public sealed record Section(string Heading, string Text);

	/// <summary>The link and each address it was unwrapped to; see <see cref="UrlHandler.UnwrapJumpPages"/>.</summary>
	public required IReadOnlyList<string> Addresses { get; init; }

	/// <summary>True when the last of the <see cref="Addresses"/> belongs to a known link shortener.</summary>
	public bool IsShortLink { get; init; }

	/// <summary>True when short links are expanded when a link is opened.</summary>
	public bool ExpandsShortLinks { get; init; }

	/// <summary>
	/// True when the last of the <see cref="Addresses"/> is not a known short link, but is checked for a redirect all
	/// the same when it is opened, because <see cref="IApplicationSettings.RedirectsKnownOnly"/> is off.
	/// </summary>
	public bool MayRedirect { get; init; }

	/// <summary>
	/// True when the browser opens the Safe Links address instead of the address it was unwrapped to; see
	/// <see cref="IApplicationSettings.OpenOriginalSafeLinks"/>.
	/// </summary>
	public bool OpensOriginalSafeLink { get; init; }

	/// <summary>Normalised process name of the app that opened the link, or null when it is unknown.</summary>
	public string? SourceApp { get; init; }

	/// <summary>
	/// The rules that match the link, with their match length, in the order they were considered. Leaves out the
	/// fallback browser: it is stored as a rule that matches every link, but it isn't one to the user.
	/// </summary>
	public required IReadOnlyList<(DefaultSetting Rule, int MatchLength)> Matches
	{
		get;
		init => field = [.. value.Where(match => match.Rule.Type != MatchType.Default)];
	}

	/// <summary>The browsers to look up names in.</summary>
	public required IReadOnlyList<BrowserModel> Browsers { get; init; }

	/// <summary>
	/// The browser id or name given by the first rule, or by the fallback when no rule matches. Null when there is none.
	/// </summary>
	public string? BrowserKey { get; init; }

	/// <summary>Why the browser in <see cref="BrowserKey"/> was not used.</summary>
	public RuleBrowserProblem BrowserProblem { get; init; }

	/// <summary>Why the link opens in <see cref="Browser"/>, or why it doesn't open in one.</summary>
	public AutomaticLaunchReason Reason { get; init; }

	/// <summary>The browser that opens the link, or null when none does.</summary>
	public BrowserModel? Browser { get; init; }

	/// <summary>The profile that opens the link, if any.</summary>
	public BrowserProfile? Profile { get; init; }

	/// <summary>True when the link opens in private mode.</summary>
	public bool PrivateMode { get; init; }

	/// <summary>True when the first rule or the fallback asks for private mode.</summary>
	public bool AsksForPrivateMode { get; init; }

	/// <summary>The rule's extra arguments for the browser, if any.</summary>
	public string? Arguments { get; init; }

	/// <summary>
	/// The explanation, starting with the reason for the result. Empty when there is no link.
	/// </summary>
	public IEnumerable<Section> GetSections()
	{
		if (Addresses.Count == 0)
		{
			yield break;
		}
		yield return CreateSection(Strings.Explain_HeadingWhy, GetReasons());
		yield return CreateSection(Strings.Explain_HeadingLink, GetLink());
		if (Matches.Count > 0)
		{
			yield return CreateSection(Strings.Explain_HeadingRules, Matches.Select(DescribeMatch));
		}
		if (Browser != null)
		{
			yield return CreateSection(Strings.Explain_HeadingLaunch, GetLaunch(Browser));
		}
	}

	private static Section CreateSection(string heading, IEnumerable<string> lines) =>
		new(heading, string.Join(Environment.NewLine, lines));

	private IEnumerable<string> GetReasons()
	{
		if (Reason == AutomaticLaunchReason.AlwaysPrompt)
		{
			yield return string.Format(Strings.Explain_AlwaysPrompt, Strings.Config_AlwaysShowPicker);
			yield break;
		}

		if (Reason != AutomaticLaunchReason.RulesTie)
		{
			yield return GetFirstRuleReason();
		}
		if (Matches.Count == 0 && BrowserKey != null)
		{
			yield return string.Format(Strings.Explain_Fallback, GetBrowserName(BrowserKey));
		}
		if (GetBrowserProblem() is { } problem)
		{
			yield return problem;
		}
		if (GetOutcome() is { } outcome)
		{
			yield return outcome;
		}

		// The only running browser opens the link without the rule's profile and private mode, whatever they are.
		if (Browser == null || Reason == AutomaticLaunchReason.OnlyRunningBrowser)
		{
			yield break;
		}
		if (Profile == null && Matches is [{ Rule.Profile: { } profile }, ..])
		{
			yield return string.Format(
				Strings.Explain_ProfileUnavailable,
				GetProfileName(Browser, profile),
				Browser.Name
			);
		}
		if (AsksForPrivateMode && !PrivateMode)
		{
			yield return string.Format(Strings.Explain_PrivateModeUnavailable, Browser.Name);
		}
	}

	/// <summary>
	/// Compares the first rule with the next one, to say what put it first.
	/// </summary>
	private string GetFirstRuleReason() =>
		Matches switch
		{
			[] when !Uri.TryCreate(Addresses[^1], UriKind.Absolute, out _) => Strings.Explain_InvalidAddress,
			[] => Strings.Explain_NoRule,
			[_] => Strings.Explain_OnlyRule,
			[var first, var next, ..] when first.Rule.HasSourceApp && !next.Rule.HasSourceApp =>
				Strings.Explain_FirstBySourceApp,
			[var first, var next, ..] when first.MatchLength > next.MatchLength => Strings.Explain_FirstByLength,
			_ => Strings.Explain_FirstByOrder,
		};

	private string? GetBrowserProblem() =>
		BrowserProblem switch
		{
			RuleBrowserProblem.NotListed => string.Format(Strings.Explain_BrowserNotListed, GetBrowserName(BrowserKey)),
			RuleBrowserProblem.Disabled => string.Format(Strings.Explain_BrowserDisabled, GetBrowserName(BrowserKey)),
			RuleBrowserProblem.NotRunning => string.Format(
				Strings.Explain_BrowserNotRunning,
				GetBrowserName(BrowserKey),
				Strings.Config_UseDefaultsWhenNotRunning
			),
			_ => null,
		};

	private string? GetOutcome() =>
		Reason switch
		{
			AutomaticLaunchReason.RulesTie => string.Format(Strings.Explain_RulesTie, Strings.Config_AskOnRuleTie),
			AutomaticLaunchReason.RuleShowsPicker => Strings.Explain_RuleShowsPicker,
			AutomaticLaunchReason.DoNothing => Strings.Explain_RuleIgnoresLink,
			AutomaticLaunchReason.AskWithoutDefault => string.Format(
				Strings.Explain_AskWithoutDefault,
				Strings.Config_AlwaysAskWithoutDefault
			),
			AutomaticLaunchReason.OnlyRunningBrowser => string.Format(
				Strings.Explain_OnlyRunningBrowser,
				Browser?.Name
			),
			AutomaticLaunchReason.NoBrowserRunning => Strings.Explain_NoBrowserRunning,
			AutomaticLaunchReason.SeveralBrowsersRunning => Strings.Explain_SeveralBrowsersRunning,
			_ => null,
		};

	private IEnumerable<string> GetLink()
	{
		yield return string.Format(Strings.Explain_Address, Addresses[0]);
		foreach (var address in Addresses.Skip(1))
		{
			yield return string.Format(Strings.Explain_Unwrapped, address);
		}
		if (OpensOriginalSafeLink)
		{
			yield return string.Format(Strings.Explain_OpensOriginalSafeLink, Strings.Security_OpenOriginalSafeLinks);
		}
		if (IsShortLink)
		{
			yield return ExpandsShortLinks
				? Strings.Explain_ShortLink
				: string.Format(Strings.Explain_ShortLinkNotExpanded, Strings.Security_ProbeShorteners);
		}
		else if (MayRedirect)
		{
			yield return string.Format(Strings.Explain_MayRedirect, Strings.Security_OnlyKnownShorteners);
		}
		yield return string.Format(Strings.Explain_SourceApp, SourceApp ?? Strings.TestDefaults_UnknownSourceApp);
	}

	private string DescribeMatch((DefaultSetting Rule, int MatchLength) match, int index)
	{
		var rule = match.Rule;
		return string.Format(
			Strings.Explain_Rule,
			index + 1,
			JoinParts(
				DescribeType(rule.Type),
				rule.Pattern,
				rule.HasSourceApp ? string.Format(Strings.Explain_FromApp, rule.SourceApp) : null
			),
			match.MatchLength,
			DescribeTarget(rule)
		);
	}

	private static string DescribeType(MatchType type) =>
		type switch
		{
			MatchType.Hostname => Strings.MatchType_Hostname,
			MatchType.Prefix => Strings.MatchType_Prefix,
			MatchType.Regex => Strings.MatchType_Regex,
			MatchType.Contains => Strings.MatchType_Contains,
			MatchType.Folder => Strings.MatchType_Folder,
			_ => type.ToString(),
		};

	private string DescribeTarget(DefaultSetting rule)
	{
		switch (rule.Action)
		{
			case RuleAction.ShowPicker:
				return Strings.RuleAction_ShowPicker;
			case RuleAction.DoNothing:
				return Strings.RuleAction_DoNothing;
		}

		var profile = rule.Profile == null ? null : GetProfileName(FindBrowser(rule.Browser), rule.Profile);
		var target = JoinParts(GetBrowserName(rule.Browser), profile, rule.Arguments);
		return rule.PrivateMode ? string.Format(Strings.TestDefaults_PrivateMode, target) : target;
	}

	private IEnumerable<string> GetLaunch(BrowserModel browser)
	{
		yield return string.Format(Strings.Explain_LaunchBrowser, browser.Name);
		if (Profile != null)
		{
			yield return string.Format(Strings.Explain_LaunchProfile, Profile.Name);
		}
		if (PrivateMode)
		{
			yield return Strings.Explain_LaunchPrivate;
		}
		if (Arguments != null)
		{
			yield return string.Format(Strings.Explain_LaunchArguments, Arguments);
		}
	}

	private static string JoinParts(params IEnumerable<string?> parts) =>
		string.Join(" \u00B7 ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

	private string GetBrowserName(string? key) =>
		string.IsNullOrWhiteSpace(key) ? Strings.Defaults_NoProfile : FindBrowser(key)?.Name ?? key;

	private BrowserModel? FindBrowser(string? key) =>
		Browsers.Where(browser => browser.Id == key || browser.Name == key).MinBy(browser => browser.Removed);

	private static string GetProfileName(BrowserModel? browser, string id) =>
		browser?.Profiles.Find(profile => string.Equals(profile.Id, id, StringComparison.OrdinalIgnoreCase))?.Name
		?? id;
}
