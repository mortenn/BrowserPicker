using System.Diagnostics;
using System.Text.Json;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// An invalid or slow regular expression in a rule counts as no match, so it can't stop links from opening (issue #437).
/// </summary>
public class RegexRuleTests
{
	/// <summary>Backtracks exponentially on a long host name that has no <c>!</c> after it.</summary>
	private const string SlowPattern = "^https://([a-z]+\\.?)+!$";

	private static readonly Uri SlowUrl = new($"https://{new string('a', 40)}.example.com/");

	private static DefaultSetting Rule(string pattern) => new(MatchType.Regex, pattern, "firefox");

	[Theory]
	[InlineData("^https://[a-z]+\\.example\\.com/", "https://dev.example.com/app", 24)]
	[InlineData("app$", "https://dev.example.com/app", 3)]
	[InlineData("^https://[a-z]+\\.example\\.com/", "https://example.org/", 0)]
	public void ValidPatternReturnsTheMatchLength(string pattern, string url, int expected)
	{
		var rule = Rule(pattern);

		rule.MatchLength(new Uri(url)).Should().Be(expected);
		rule.PatternError.Should().BeNull();
		rule.TakeRegexProblem().Should().BeNull();
	}

	[Fact]
	public void InvalidPatternDoesNotMatchAndIsReportedOnce()
	{
		var rule = Rule("(unclosed");

		rule.MatchLength(SlowUrl).Should().Be(0);
		rule.MatchLength(SlowUrl).Should().Be(0);

		rule.PatternError.Should().Contain("(unclosed");
		rule.TakeRegexProblem().Should().Be(rule.PatternError);
		rule.TakeRegexProblem().Should().BeNull();
	}

	[Fact]
	public void SlowPatternDelaysALinkOnceAndIsReportedOnce()
	{
		var rule = Rule(SlowPattern);

		var watch = Stopwatch.StartNew();
		rule.MatchLength(SlowUrl).Should().Be(0);
		watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2), "the match has a 100 ms timeout");

		watch.Restart();
		for (var i = 0; i < 100; i++)
		{
			rule.MatchLength(SlowUrl).Should().Be(0);
		}
		watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2), "the same link isn't tried again");

		rule.PatternError.Should().BeNull("the pattern itself is valid");
		rule.TakeRegexProblem().Should().Contain("100 ms");
		rule.TakeRegexProblem().Should().BeNull();
	}

	[Fact]
	public void SlowPatternIsStillTriedOnOtherLinks()
	{
		var rule = Rule("^https://([a-z]+\\.?)+/$");
		rule.MatchLength(new Uri(SlowUrl, "path/1")).Should().Be(0);

		rule.MatchLength(new Uri("https://example.com/")).Should().Be("https://example.com/".Length);
	}

	[Fact]
	public void CorrectingThePatternMakesTheRuleMatchAgain()
	{
		var rule = Rule("(example");
		rule.MatchLength(SlowUrl).Should().Be(0);
		using var monitor = rule.Monitor();

		rule.Pattern = "(example)";

		rule.PatternError.Should().BeNull();
		rule.MatchLength(SlowUrl).Should().Be("example".Length);
		monitor.Should().RaisePropertyChangeFor(r => r.PatternError);
	}

	[Fact]
	public void OnlyRegexRulesHaveAPatternError()
	{
		var rule = new DefaultSetting(MatchType.Contains, "(unclosed", "firefox");
		rule.PatternError.Should().BeNull();

		rule.Type = MatchType.Regex;

		rule.PatternError.Should().NotBeNull();
	}

	[Fact]
	public void InvalidPatternFromTheSettingsFileIsKept()
	{
		const string json = """{"Type":"Regex","Pattern":"(unclosed","Browser":"firefox"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json)!;

		rule.PatternError.Should().NotBeNull();
		JsonSerializer.Serialize(rule).Should().Be(json);
	}

	[Theory]
	[InlineData("(unclosed", false)]
	[InlineData("[a-z", false)]
	[InlineData("^https://", true)]
	public void NewPatternsCanBeCheckedBeforeTheRuleIsAdded(string pattern, bool valid)
	{
		(DefaultSetting.GetRegexError(pattern) == null).Should().Be(valid);
	}
}
