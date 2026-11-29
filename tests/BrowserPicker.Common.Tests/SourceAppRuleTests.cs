using System.Text.Json;
using BrowserPicker.Windows;

namespace BrowserPicker.Common.Tests;

public class SourceAppRuleTests
{
	private static readonly Uri GitHub = new("https://github.com/mortenn/BrowserPicker");

	[Theory]
	[InlineData("ms-teams", "ms-teams")]
	[InlineData("ms-teams", "MS-Teams")]
	[InlineData("ms-teams.exe", "ms-teams")]
	[InlineData(" Teams.EXE ", "teams")]
	public void MatchesTheProcessNameIgnoringCaseAndExe(string condition, string detected)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "github.com", "Edge", initialSourceApp: condition);

		Assert.Equal("github.com".Length, rule.MatchLength(GitHub, detected));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void NeverMatchesAnUnknownSourceApp(string? detected)
	{
		var withPattern = new DefaultSetting(MatchType.Hostname, "github.com", "Edge", initialSourceApp: "ms-teams");
		var withoutPattern = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", initialSourceApp: "ms-teams");

		Assert.Equal(0, withPattern.MatchLength(GitHub, detected));
		Assert.Equal(0, withoutPattern.MatchLength(GitHub, detected));
		Assert.Equal(0, withPattern.MatchLength(GitHub));
	}

	[Fact]
	public void UnknownIsNotASourceAppName()
	{
		var rule = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", initialSourceApp: "unknown");

		Assert.Equal(0, rule.MatchLength(GitHub, null));
		Assert.Equal(0, rule.MatchLength(GitHub, SourceApp.UnknownDisplayName));
	}

	[Fact]
	public void DoesNotMatchAnotherSourceApp()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "github.com", "Edge", initialSourceApp: "ms-teams");

		Assert.Equal(0, rule.MatchLength(GitHub, "outlook"));
	}

	[Fact]
	public void RequiresTheUrlToMatchToo()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "gitlab.com", "Edge", initialSourceApp: "ms-teams");

		Assert.Equal(0, rule.MatchLength(GitHub, "ms-teams"));
	}

	[Theory]
	[InlineData(MatchType.Hostname, null)]
	[InlineData(MatchType.Hostname, "")]
	[InlineData(MatchType.Prefix, "")]
	[InlineData(MatchType.Regex, "")]
	[InlineData(MatchType.Contains, " ")]
	[InlineData(MatchType.Folder, "")]
	public void AnEmptyPatternMatchesEveryUrlFromTheSourceApp(MatchType type, string? pattern)
	{
		var rule = new DefaultSetting(type, pattern, "Edge", initialSourceApp: "ms-teams");

		Assert.True(rule.IsValid);
		Assert.Equal(1, rule.MatchLength(GitHub, "ms-teams"));
		Assert.Equal(1, rule.MatchLength(new Uri(@"C:\Reports\q1.html"), "ms-teams"));
	}

	[Fact]
	public void AnEmptyPatternWithoutASourceAppStaysInvalid()
	{
		var rule = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge");

		Assert.False(rule.IsValid);
		Assert.Equal(0, rule.MatchLength(GitHub, "ms-teams"));
	}

	[Fact]
	public void RulesWithoutASourceAppIgnoreIt()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "github.com", "Firefox");

		Assert.Equal("github.com".Length, rule.MatchLength(GitHub, "ms-teams"));
		Assert.Equal("github.com".Length, rule.MatchLength(GitHub, null));
	}

	[Fact]
	public void BlankSourceAppMeansNoCondition()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "github.com", "Firefox") { SourceApp = "  " };

		Assert.Null(rule.SourceApp);
		Assert.False(rule.HasSourceApp);
	}

	[Fact]
	public void ASourceAppRuleWithAnEmptyPatternMatchesEveryUrlFromThatApp()
	{
		var fromTeams = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", initialSourceApp: "ms-teams");

		Assert.Equal(1, fromTeams.MatchLength(GitHub, "ms-teams"));
		Assert.Equal(0, fromTeams.MatchLength(GitHub, "slack"));
	}

	[Fact]
	public void ASourceAppRuleWithAPatternNeedsBothToMatch()
	{
		var gitHub = new DefaultSetting(MatchType.Hostname, "github.com", "Firefox", initialSourceApp: "ms-teams");

		Assert.Equal("github.com".Length, gitHub.MatchLength(GitHub, "ms-teams"));
		Assert.Equal(0, gitHub.MatchLength(GitHub, "slack"));
		Assert.Equal(0, gitHub.MatchLength(new Uri("https://example.com/"), "ms-teams"));
	}

	[Fact]
	public void UrlOnlyRulesStillMatchWhenTheSourceAppIsUnknown()
	{
		var urlOnly = new DefaultSetting(MatchType.Hostname, "github.com", "Firefox");
		var fromTeams = new DefaultSetting(MatchType.Hostname, "github.com", "Edge", initialSourceApp: "ms-teams");

		Assert.Equal("github.com".Length, urlOnly.MatchLength(GitHub, null));
		Assert.Equal(0, fromTeams.MatchLength(GitHub, null));
	}

	[Theory]
	[InlineData("Teams.exe")]
	[InlineData("  ms-teams.EXE ")]
	public void TheRulesSourceAppIsNormalisedWhenItIsSet(string written)
	{
		var created = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", initialSourceApp: written);
		var edited = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge") { SourceApp = written };

		Assert.Equal(SourceApp.Normalize(written), created.SourceApp);
		Assert.Equal(SourceApp.Normalize(written), edited.SourceApp);
	}

	[Fact]
	public void MatchingIgnoresCase()
	{
		var rule = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", initialSourceApp: "Teams.exe");

		Assert.Equal(1, rule.MatchLength(GitHub, "teams"));
	}

	[Fact]
	public void SourceAppIsSavedAndLoaded()
	{
		var rule = new DefaultSetting(MatchType.Hostname, string.Empty, "Edge", "Profile 1", "ms-teams");

		var json = JsonSerializer.Serialize(rule);
		var loaded = JsonSerializer.Deserialize<DefaultSetting>(json)!;

		Assert.Contains("\"SourceApp\":\"ms-teams\"", json);
		Assert.Equal("ms-teams", loaded.SourceApp);
		Assert.Equal(string.Empty, loaded.Pattern);
		Assert.Equal("Profile 1", loaded.Profile);
	}

	[Fact]
	public void RulesWithoutASourceAppAreSavedAsBefore()
	{
		var json = JsonSerializer.Serialize(new DefaultSetting(MatchType.Hostname, "github.com", "Firefox"));

		Assert.Equal("""{"Type":"Hostname","Pattern":"github.com","Browser":"Firefox"}""", json);
		Assert.Null(JsonSerializer.Deserialize<DefaultSetting>(json)!.SourceApp);
	}

	[Theory]
	[InlineData("Teams.exe", "Teams")]
	[InlineData("  outlook  ", "outlook")]
	[InlineData(".exe", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void NormalizesProcessNames(string? name, string? expected)
	{
		Assert.Equal(expected, SourceApp.Normalize(name));
	}

	[Fact]
	public void ShowsUnknownForAMissingSourceApp()
	{
		Assert.Equal(SourceApp.UnknownDisplayName, SourceApp.Display(null));
		Assert.Equal("ms-teams", SourceApp.Display("ms-teams"));
	}

	[Fact]
	public void ForegroundDetectionNeverThrows()
	{
		var detected = SourceAppDetection.DetectForegroundApp();

		Assert.True(detected == null || detected.Length > 0);
	}
}
