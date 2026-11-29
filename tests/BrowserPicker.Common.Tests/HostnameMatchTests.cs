namespace BrowserPicker.Common.Tests;

public class HostnameMatchTests
{
	[Theory]
	[InlineData("https://hub.com/")]
	[InlineData("https://www.hub.com/")]
	[InlineData("https://a.b.hub.com/path")]
	public void MatchesTheWholeHostOrItsSubdomains(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "hub.com", "Edge");

		Assert.Equal("hub.com".Length, rule.MatchLength(new Uri(url)));
	}

	[Theory]
	[InlineData("https://github.com/")]
	[InlineData("https://www.github.com/")]
	[InlineData("https://example.com/hub.com")]
	public void DoesNotMatchInsideAHostLabel(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "hub.com", "Edge");

		Assert.Equal(0, rule.MatchLength(new Uri(url)));
	}

	[Theory]
	[InlineData("Example.com", "https://example.com/")]
	[InlineData("EXAMPLE.COM", "https://www.example.com/")]
	[InlineData("example.com", "https://WWW.EXAMPLE.COM/")]
	public void IgnoresCase(string pattern, string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, pattern, "Edge");

		Assert.Equal(pattern.Length, rule.MatchLength(new Uri(url)));
	}

	[Fact]
	public void PatternStartingWithADotMatchesOnlySubdomains()
	{
		var rule = new DefaultSetting(MatchType.Hostname, ".example.com", "Edge");

		Assert.Equal(".example.com".Length, rule.MatchLength(new Uri("https://www.example.com/")));
		Assert.Equal(0, rule.MatchLength(new Uri("https://example.com/")));
		Assert.Equal(0, rule.MatchLength(new Uri("https://myexample.com/")));
	}
}
