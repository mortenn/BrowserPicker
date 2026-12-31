using AwesomeAssertions;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common.Tests;

public class LinkExplanationTests
{
	private const string Link = "https://docs.example.com/guide";

	private static readonly BrowserModel Demo = CreateBrowser("demo", "Demo Browser");
	private static readonly BrowserModel Other = CreateBrowser("other", "Other Browser");

	[Fact]
	public void SaysNothingWithoutALink()
	{
		var explanation = new LinkExplanation
		{
			Addresses = [],
			Matches = [],
			Browsers = [],
		};

		explanation.GetSections().Should().BeEmpty();
	}

	[Fact]
	public void SaysThatALongerMatchWins()
	{
		GetReasonsForFirstRule(
				new DefaultSetting(MatchType.Hostname, "docs.example.com", "demo"),
				new DefaultSetting(MatchType.Hostname, "example.com", "other")
			)
			.Should()
			.Equal(Strings.Explain_FirstByLength);
	}

	[Fact]
	public void SaysThatTheOrderDecidesBetweenEqualMatches()
	{
		GetReasonsForFirstRule(
				new DefaultSetting(MatchType.Hostname, "example.com", "demo"),
				new DefaultSetting(MatchType.Contains, "example.com", "other")
			)
			.Should()
			.Equal(Strings.Explain_FirstByOrder);
	}

	[Fact]
	public void SaysThatASourceAppBeatsALongerMatch()
	{
		GetReasonsForFirstRule(
				new DefaultSetting(MatchType.Hostname, "", "demo", initialSourceApp: "ms-teams"),
				new DefaultSetting(MatchType.Hostname, "example.com", "other")
			)
			.Should()
			.Equal(Strings.Explain_FirstBySourceApp);
	}

	[Fact]
	public void SaysThatALongerMatchWinsBetweenRulesWithASourceApp()
	{
		GetReasonsForFirstRule(
				new DefaultSetting(MatchType.Hostname, "example.com", "demo", initialSourceApp: "ms-teams"),
				new DefaultSetting(MatchType.Hostname, "", "other", initialSourceApp: "ms-teams")
			)
			.Should()
			.Equal(Strings.Explain_FirstByLength);
	}

	[Fact]
	public void ListsEveryMatchingRuleWithItsTarget()
	{
		var explanation = Explain(
			AutomaticLaunchReason.Rule,
			new DefaultSetting(MatchType.Hostname, "docs.example.com", "demo", "work", "ms-teams")
			{
				PrivateMode = true,
				Arguments = "--new-window",
			},
			new DefaultSetting(MatchType.Contains, "example", "gone"),
			new DefaultSetting(MatchType.Prefix, "https", "other") { Action = RuleAction.DoNothing }
		);

		var fromTeams = string.Format(Strings.Explain_FromApp, "ms-teams");
		var target = string.Format(Strings.TestDefaults_PrivateMode, "Demo Browser · Work · --new-window");
		GetLines(explanation, Strings.Explain_HeadingRules)
			.Should()
			.Equal(
				string.Format(
					Strings.Explain_Rule,
					1,
					$"{Strings.MatchType_Hostname} · docs.example.com · {fromTeams}",
					16,
					target
				),
				string.Format(Strings.Explain_Rule, 2, $"{Strings.MatchType_Contains} · example", 7, "gone"),
				string.Format(
					Strings.Explain_Rule,
					3,
					$"{Strings.MatchType_Prefix} · https",
					5,
					Strings.RuleAction_DoNothing
				)
			);
	}

	[Fact]
	public void SaysWhyTheRuleBrowserIsNotUsedAndWhatHappensInstead()
	{
		var explanation = new LinkExplanation
		{
			Addresses = [Link],
			Matches = Match(new DefaultSetting(MatchType.Hostname, "example.com", "demo", "work")),
			Browsers = [Demo, Other],
			BrowserKey = "demo",
			BrowserProblem = RuleBrowserProblem.NotRunning,
			Reason = AutomaticLaunchReason.OnlyRunningBrowser,
			Browser = Other,
			AsksForPrivateMode = true,
		};

		GetReasons(explanation)
			.Should()
			.Equal(
				Strings.Explain_OnlyRule,
				string.Format(
					Strings.Explain_BrowserNotRunning,
					"Demo Browser",
					Strings.Config_UseDefaultsWhenNotRunning
				),
				string.Format(Strings.Explain_OnlyRunningBrowser, "Other Browser")
			);
		GetLines(explanation, Strings.Explain_HeadingLaunch)
			.Should()
			.Equal(string.Format(Strings.Explain_LaunchBrowser, "Other Browser"));
	}

	[Fact]
	public void NamesAFallbackBrowserThatCannotBeUsed()
	{
		var explanation = new LinkExplanation
		{
			Addresses = [Link],
			Matches = [],
			Browsers = [Demo],
			BrowserKey = "demo",
			BrowserProblem = RuleBrowserProblem.Disabled,
			Reason = AutomaticLaunchReason.NoBrowserRunning,
		};

		GetReasons(explanation)
			.Should()
			.Equal(
				Strings.Explain_NoRule,
				string.Format(Strings.Explain_Fallback, "Demo Browser"),
				string.Format(Strings.Explain_BrowserDisabled, "Demo Browser"),
				Strings.Explain_NoBrowserRunning
			);
	}

	/// <summary>
	/// The settings store the fallback browser as a rule with an empty pattern, which matches every link.
	/// </summary>
	[Fact]
	public void DoesNotCallTheFallbackBrowserARule()
	{
		var fallback = new DefaultSetting(MatchType.Default, string.Empty, "other");
		var rule = new DefaultSetting(MatchType.Hostname, "example.com", "demo");

		var fallbackOnly = Explain(AutomaticLaunchReason.Rule, fallback);
		var ruleAndFallback = Explain(AutomaticLaunchReason.Rule, rule, fallback);

		GetReasons(fallbackOnly)
			.Should()
			.Equal(Strings.Explain_NoRule, string.Format(Strings.Explain_Fallback, "Other Browser"));
		fallbackOnly.GetSections().Should().NotContain(section => section.Heading == Strings.Explain_HeadingRules);
		GetReasons(ruleAndFallback).Should().Equal(Strings.Explain_OnlyRule);
		GetLines(ruleAndFallback, Strings.Explain_HeadingRules).Should().ContainSingle();
	}

	[Fact]
	public void SaysWhenTheProfileOrPrivateModeOfTheRuleIsNotUsed()
	{
		var explanation = new LinkExplanation
		{
			Addresses = [Link],
			Matches = Match(new DefaultSetting(MatchType.Hostname, "example.com", "other", "gone")),
			Browsers = [Other],
			BrowserKey = "other",
			Reason = AutomaticLaunchReason.Rule,
			Browser = Other,
			AsksForPrivateMode = true,
		};

		GetReasons(explanation)
			.Should()
			.Equal(
				Strings.Explain_OnlyRule,
				string.Format(Strings.Explain_ProfileUnavailable, "gone", "Other Browser"),
				string.Format(Strings.Explain_PrivateModeUnavailable, "Other Browser")
			);
	}

	/// <summary>
	/// A new reason needs words too, unless the lines about the rule or the fallback browser already say it all.
	/// </summary>
	[Fact]
	public void HasWordsForEveryReason()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "example.com", "demo");

		var withoutWords = Enum.GetValues<AutomaticLaunchReason>()
			.Where(reason => GetReasons(Explain(reason, rule)).SequenceEqual([Strings.Explain_OnlyRule]));

		withoutWords
			.Should()
			.Equal(AutomaticLaunchReason.None, AutomaticLaunchReason.Rule, AutomaticLaunchReason.Fallback);
	}

	[Fact]
	public void ShowsTheFinalLaunchTarget()
	{
		var explanation = new LinkExplanation
		{
			Addresses = [Link],
			Matches = Match(new DefaultSetting(MatchType.Hostname, "example.com", "demo", "work")),
			Browsers = [Demo],
			BrowserKey = "demo",
			Reason = AutomaticLaunchReason.Rule,
			Browser = Demo,
			Profile = Demo.Profiles[0],
			PrivateMode = true,
			AsksForPrivateMode = true,
			Arguments = "--app=",
		};

		GetReasons(explanation).Should().Equal(Strings.Explain_OnlyRule);
		GetLines(explanation, Strings.Explain_HeadingLaunch)
			.Should()
			.Equal(
				string.Format(Strings.Explain_LaunchBrowser, "Demo Browser"),
				string.Format(Strings.Explain_LaunchProfile, "Work"),
				Strings.Explain_LaunchPrivate,
				string.Format(Strings.Explain_LaunchArguments, "--app=")
			);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void ShowsEachAddressAndWhatHappensToAShortLink(bool expandsShortLinks)
	{
		var explanation = new LinkExplanation
		{
			Addresses = ["https://jump.example/?url=x", "https://short.example/x"],
			IsShortLink = true,
			ExpandsShortLinks = expandsShortLinks,
			SourceApp = "ms-teams",
			Matches = [],
			Browsers = [],
		};

		GetLines(explanation, Strings.Explain_HeadingLink)
			.Should()
			.Equal(
				string.Format(Strings.Explain_Address, "https://jump.example/?url=x"),
				string.Format(Strings.Explain_Unwrapped, "https://short.example/x"),
				expandsShortLinks
					? Strings.Explain_ShortLink
					: string.Format(Strings.Explain_ShortLinkNotExpanded, Strings.Security_ProbeShorteners),
				string.Format(Strings.Explain_SourceApp, "ms-teams")
			);
	}

	[Fact]
	public void SaysWhatHappensToALinkThatMayRedirectAndToASafeLink()
	{
		var explanation = new LinkExplanation
		{
			Addresses = ["https://safe.example/?url=x", Link],
			ExpandsShortLinks = true,
			MayRedirect = true,
			OpensOriginalSafeLink = true,
			SourceApp = "ms-teams",
			Matches = [],
			Browsers = [],
		};

		GetLines(explanation, Strings.Explain_HeadingLink)
			.Should()
			.Equal(
				string.Format(Strings.Explain_Address, "https://safe.example/?url=x"),
				string.Format(Strings.Explain_Unwrapped, Link),
				string.Format(Strings.Explain_OpensOriginalSafeLink, Strings.Security_OpenOriginalSafeLinks),
				string.Format(Strings.Explain_MayRedirect, Strings.Security_OnlyKnownShorteners),
				string.Format(Strings.Explain_SourceApp, "ms-teams")
			);
	}

	[Fact]
	public void SaysWhenTheAddressIsIncomplete()
	{
		var explanation = new LinkExplanation
		{
			Addresses = ["example.com"],
			Matches = [],
			Browsers = [],
			Reason = AutomaticLaunchReason.SeveralBrowsersRunning,
		};

		GetReasons(explanation).Should().Equal(Strings.Explain_InvalidAddress, Strings.Explain_SeveralBrowsersRunning);
	}

	private static LinkExplanation Explain(AutomaticLaunchReason reason, params DefaultSetting[] rules) =>
		new()
		{
			Addresses = [Link],
			Matches = Match(rules),
			Browsers = [Demo, Other],
			BrowserKey = rules[0].Browser,
			Reason = reason,
		};

	private static List<(DefaultSetting, int)> Match(params DefaultSetting[] rules) =>
		[.. rules.Select(rule => (rule, rule.MatchLength(new Uri(Link), "ms-teams")))];

	private static string[] GetReasonsForFirstRule(params DefaultSetting[] rules) =>
		GetReasons(Explain(AutomaticLaunchReason.Rule, rules));

	private static string[] GetReasons(LinkExplanation explanation) =>
		GetLines(explanation, Strings.Explain_HeadingWhy);

	private static string[] GetLines(LinkExplanation explanation, string heading) =>
		explanation.GetSections().Single(section => section.Heading == heading).Text.Split(Environment.NewLine);

	private static BrowserModel CreateBrowser(string id, string name) =>
		new()
		{
			Id = id,
			Name = name,
			Profiles = { new BrowserProfile("Work", "Work", null) },
		};
}
