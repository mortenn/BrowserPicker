using System.Text.Json;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// Rules can show the picker or ignore a link instead of opening it, and can pass extra arguments (issue #406).
/// </summary>
public class RuleActionTests
{
	[Fact]
	public void RuleWithoutActionOrArgumentsInJsonLoadsAsOpen()
	{
		const string json = """{"Type":"Hostname","Pattern":"example.com","Browser":"firefox"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.Action.Should().Be(RuleAction.Open);
		rule.Arguments.Should().BeNull();
	}

	[Theory]
	[InlineData(RuleAction.ShowPicker)]
	[InlineData(RuleAction.DoNothing)]
	public void ActionSurvivesJsonRoundTrip(RuleAction action)
	{
		var original = new DefaultSetting(MatchType.Hostname, "example.com", "chrome") { Action = action };

		var restored = JsonSerializer.Deserialize<DefaultSetting>(JsonSerializer.Serialize(original));

		restored!.Action.Should().Be(action);
	}

	[Fact]
	public void ArgumentsSurviveJsonRoundTrip()
	{
		var original = new DefaultSetting(MatchType.Hostname, "meet.example.com", "chrome") { Arguments = "--app=" };

		var restored = JsonSerializer.Deserialize<DefaultSetting>(JsonSerializer.Serialize(original));

		restored!.Arguments.Should().Be("--app=");
		restored.Action.Should().Be(RuleAction.Open);
	}

	[Fact]
	public void DefaultActionAndNoArgumentsAreNotWritten()
	{
		var json = JsonSerializer.Serialize(new DefaultSetting(MatchType.Hostname, "example.com", "chrome"));

		json.Should().NotContain("Action").And.NotContain("Arguments");
	}

	[Fact]
	public void UnknownActionInJsonLoadsAsOpen()
	{
		const string json = """{"Type":"Hostname","Pattern":"example.com","Browser":"firefox","Action":"Teleport"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.Action.Should().Be(RuleAction.Open);
	}

	[Fact]
	public void UndefinedNumericActionInJsonLoadsAsOpen()
	{
		const string json = """{"Type":"Hostname","Pattern":"example.com","Browser":"firefox","Action":"5"}""";

		var rule = JsonSerializer.Deserialize<DefaultSetting>(json);

		rule!.Action.Should().Be(RuleAction.Open);
	}

	[Theory]
	[InlineData(null, null)]
	[InlineData("", null)]
	[InlineData("   ", null)]
	[InlineData("  --new-window  ", "--new-window")]
	public void ArgumentsAreTrimmedAndBlankMeansNone(string? input, string? expected)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "example.com", "chrome") { Arguments = input };

		rule.Arguments.Should().Be(expected);
	}
}
