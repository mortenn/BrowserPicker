using System.Text.Json;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// Rules and the fallback browser can open their links in private mode (issue #384).
/// </summary>
public class RulePrivateModeTests
{
	[Fact]
	public void RuleWithoutPrivateModeInJsonLoadsAsNormalMode()
	{
		const string json = """{"Type":"Hostname","Pattern":"example.com","Browser":"firefox"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.PrivateMode.Should().BeFalse();
		rule.Browser.Should().Be("firefox");
	}

	[Fact]
	public void PrivateModeSurvivesJsonRoundTrip()
	{
		var original = new DefaultSetting(MatchType.Prefix, "https://example.com/", "chrome", "Profile 1")
		{
			PrivateMode = true,
		};

		var json = JsonSerializer.Serialize(original);
		var restored = JsonSerializer.Deserialize<DefaultSetting>(json);

		restored!.PrivateMode.Should().BeTrue();
		restored.Type.Should().Be(MatchType.Prefix);
		restored.Pattern.Should().Be("https://example.com/");
		restored.Browser.Should().Be("chrome");
		restored.Profile.Should().Be("Profile 1");
	}

	[Fact]
	public void PrivateModeAndSourceAppSurviveJsonRoundTripTogether()
	{
		var original = new DefaultSetting(MatchType.Hostname, string.Empty, "chrome", initialSourceApp: "ms-teams")
		{
			PrivateMode = true,
		};

		var restored = JsonSerializer.Deserialize<DefaultSetting>(JsonSerializer.Serialize(original));

		restored!.PrivateMode.Should().BeTrue();
		restored.SourceApp.Should().Be("ms-teams");
	}

	[Fact]
	public void NormalModeRuleIsWrittenWithoutPrivateMode()
	{
		var rule = new DefaultSetting(MatchType.Hostname, "example.com", "firefox");

		JsonSerializer.Serialize(rule).Should().NotContain("PrivateMode");
	}

	[Fact]
	public void NonBooleanPrivateModeIsIgnored()
	{
		const string json =
			"""{"Type":"Hostname","PrivateMode":{"x":true},"Pattern":"example.com","Browser":"firefox"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.PrivateMode.Should().BeFalse();
		rule.Pattern.Should().Be("example.com");
		rule.Browser.Should().Be("firefox");
	}

	[Fact]
	public void FallbackPrivateModeSurvivesSettingsRoundTrip()
	{
		var settings = new SerializableSettings
		{
			Defaults =
			[
				new DefaultSetting(MatchType.Default, string.Empty, "firefox") { PrivateMode = true },
				new DefaultSetting(MatchType.Hostname, "example.com", "chrome"),
			],
		};

		var json = JsonSerializer.Serialize(settings);
		var restored = JsonSerializer.Deserialize<SerializableSettings>(json);

		restored!.Defaults.Should().HaveCount(2);
		restored.Defaults[0].Type.Should().Be(MatchType.Default);
		restored.Defaults[0].PrivateMode.Should().BeTrue();
		restored.Defaults[1].PrivateMode.Should().BeFalse();
	}

	[Theory]
	[InlineData(true, "--incognito ", true)]
	[InlineData(false, "--incognito ", false)]
	[InlineData(true, null, false)]
	[InlineData(true, "", false)]
	[InlineData(true, "  ", false)]
	public void LaunchesPrivateOnlyWhenRuleAsksAndBrowserSupportsIt(
		bool privateMode,
		string? privacyArgs,
		bool expected
	)
	{
		var browser = new BrowserModel("Example", null, "example.exe") { PrivacyArgs = privacyArgs };

		DefaultSetting.LaunchesPrivate(privateMode, browser).Should().Be(expected);
	}
}
