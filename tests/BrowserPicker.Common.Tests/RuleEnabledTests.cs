using System.IO;
using System.Text.Json;
using AwesomeAssertions;
using BrowserPicker.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// A rule can be turned off without deleting it: it stays in the settings but never matches (issue #431).
/// </summary>
public sealed class RuleEnabledTests : IDisposable
{
	private static readonly Uri Url = new("https://www.example.com/wiki/Home");

	private readonly string directory = Path.Combine(
		Path.GetTempPath(),
		"BrowserPickerTests",
		Guid.NewGuid().ToString("N")
	);

	public void Dispose()
	{
		try
		{
			Directory.Delete(directory, recursive: true);
		}
		catch (IOException)
		{
			// best effort; also covers tests that never created the folder
		}
	}

	private static DefaultSetting Rule(
		string pattern,
		bool enabled,
		MatchType type = MatchType.Hostname,
		string? sourceApp = null
	) => new(type, pattern, "firefox", initialSourceApp: sourceApp) { Enabled = enabled };

	[Theory]
	[InlineData(MatchType.Hostname, "example.com")]
	[InlineData(MatchType.Prefix, "https://www.example.com/")]
	[InlineData(MatchType.Regex, "^https://www")]
	[InlineData(MatchType.Contains, "/wiki/")]
	public void DisabledRuleDoesNotMatchUntilItIsEnabledAgain(MatchType type, string pattern)
	{
		var rule = Rule(pattern, enabled: false, type);
		rule.MatchLength(Url).Should().Be(0);

		rule.Enabled = true;

		rule.MatchLength(Url).Should().BePositive();
	}

	[Fact]
	public void DisabledSourceAppRuleWithoutPatternDoesNotMatch()
	{
		Rule("", enabled: false, sourceApp: "ms-teams").MatchLength(Url, "ms-teams").Should().Be(0);
	}

	[Fact]
	public void DisabledFolderRuleDoesNotMatch()
	{
		Rule(@"C:\Reports", enabled: false, MatchType.Folder)
			.MatchLength(new Uri("file:///C:/Reports/q1.html"))
			.Should()
			.Be(0);
	}

	[Fact]
	public void ChangingEnabledIsAnnouncedSoItIsSaved()
	{
		var rule = Rule("example.com", enabled: true);
		using var monitor = rule.Monitor();

		rule.Enabled = false;

		monitor.Should().RaisePropertyChangeFor(r => r.Enabled);
	}

	[Theory]
	[InlineData("""{"Type":"Hostname","Pattern":"example.com","Browser":"firefox"}""", true)]
	[InlineData("""{"Type":"Hostname","Pattern":"example.com","Browser":"firefox","Enabled":true}""", true)]
	[InlineData("""{"Type":"Hostname","Pattern":"example.com","Browser":"firefox","Enabled":false}""", false)]
	[InlineData("""{"Type":"Hostname","Pattern":"example.com","Browser":"firefox","Enabled":null}""", true)]
	public void EnabledIsReadFromJsonAndDefaultsToTrue(string json, bool expected)
	{
		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.Enabled.Should().Be(expected);
		rule.Pattern.Should().Be("example.com");
	}

	[Fact]
	public void EnabledIsOnlyWrittenWhenFalse()
	{
		JsonSerializer.Serialize(Rule("example.com", enabled: true)).Should().NotContain("Enabled");
		JsonSerializer.Serialize(Rule("example.com", enabled: false)).Should().Contain("\"Enabled\":false");
	}

	[Fact]
	public void DisabledRuleSurvivesSavingAndLoadingTheSettingsFile()
	{
		Directory.CreateDirectory(directory);
		var path = Path.Combine(directory, "settings.json");
		File.WriteAllText(
			path,
			"""
			{
			  "BrowserList": [
			    { "Name": "Firefox", "Id": "firefox", "Executable": "firefox.exe", "Profiles": [] }
			  ],
			  "Defaults": [
			    { "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Arguments": "--new-window" }
			  ]
			}
			"""
		);
		var settings = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, path, null);

		settings.Defaults.Single().Enabled = false;
		var reloaded = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, path, null);

		var rule = reloaded.Defaults.Should().ContainSingle().Subject;
		rule.Enabled.Should().BeFalse();
		rule.Browser.Should().Be("firefox");
		rule.Arguments.Should().Be("--new-window");
	}

	[Fact]
	public void FindDisabledMatchIgnoresEnabledDeletedAndOtherRules()
	{
		var deleted = Rule("example.com", enabled: false);
		deleted.Deleted = true;
		DefaultSetting[] rules = [Rule("example.com", enabled: true), deleted, Rule("example.org", enabled: false)];

		DefaultSetting.FindDisabledMatch(rules, Url, null).Should().BeNull();
	}

	[Fact]
	public void FindDisabledMatchReturnsTheLongestMatch()
	{
		var longest = Rule("www.example.com", enabled: false);
		DefaultSetting[] rules = [Rule("example.com", enabled: false), longest];

		DefaultSetting.FindDisabledMatch(rules, Url, null).Should().BeSameAs(longest);
	}

	[Fact]
	public void FindDisabledMatchPrefersARuleForTheSourceApp()
	{
		var forTeams = Rule("", enabled: false, sourceApp: "ms-teams");
		DefaultSetting[] rules = [Rule("www.example.com", enabled: false), forTeams];

		DefaultSetting.FindDisabledMatch(rules, Url, "ms-teams").Should().BeSameAs(forTeams);
		DefaultSetting.FindDisabledMatch(rules, Url, "outlook").Should().BeSameAs(rules[0]);
	}

	[Fact]
	public void BestMatchFirstPrefersTheSourceAppThenTheLongestMatchThenTheOrderOfTheRules()
	{
		var forTeams = Rule("", enabled: true, sourceApp: "ms-teams");
		var longest = Rule("www.example.com", enabled: true);
		var first = Rule("example.com", enabled: true);
		var second = Rule("example.com", enabled: true, MatchType.Contains);
		DefaultSetting[] rules = [first, second, longest, forTeams];

		var ordered = rules
			.Select(rule => (Rule: rule, MatchLength: rule.MatchLength(Url, "ms-teams")))
			.Order(DefaultSetting.BestMatchFirst)
			.Select(match => match.Rule);

		ordered.Should().Equal(forTeams, longest, first, second);
	}
}
