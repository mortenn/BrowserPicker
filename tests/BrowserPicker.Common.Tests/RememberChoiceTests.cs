using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public class RememberChoiceTests
{
	private const string Page = "https://www.example.com/wiki/Home?edit=1#top";

	[Fact]
	public void OffersTheHostTheDomainAndThePath()
	{
		var remember = Open(Page);

		remember
			.Scopes.Select(scope => (scope.Type, scope.Pattern))
			.Should()
			.Equal(
				(MatchType.Hostname, "www.example.com"),
				(MatchType.Hostname, "example.com"),
				(MatchType.Prefix, "https://www.example.com/wiki/")
			);
	}

	[Theory]
	[InlineData("https://example.com/wiki/Home", "https://example.com/wiki/")]
	[InlineData("https://example.com/wiki/", "https://example.com/wiki/")]
	[InlineData("https://example.com/wiki/en/Home?next=/a/b/", "https://example.com/wiki/en/")]
	[InlineData("https://example.com/wiki/Home#/a/b/", "https://example.com/wiki/")]
	[InlineData("HTTPS://Example.COM:8443/Wiki/a%20b/Home", "HTTPS://Example.COM:8443/Wiki/a%20b/")]
	[InlineData("https://example.com/user@example.org/page", "https://example.com/user@example.org/")]
	public void PathIsTheDirectoryOfTheLinkAsWritten(string url, string expected)
	{
		Open(url)
			.Scopes.Should()
			.ContainSingle(scope => scope.Type == MatchType.Prefix)
			.Which.Pattern.Should()
			.Be(expected);
	}

	[Theory]
	[InlineData("https://example.com")]
	[InlineData("https://example.com/")]
	[InlineData("https://example.com/page")]
	[InlineData("https://example.com?next=/a/b/")]
	[InlineData("https://example.com#/a/b/")]
	[InlineData("https://user:secret@example.com/wiki/Home")]
	[InlineData("https://user@example.com/wiki/Home")]
	[InlineData("mailto:user@example.com?body=https://example.com/a/b/")]
	public void PathIsNotOfferedWhenItAddsNothingOrTheLinkHasUserInfo(string url)
	{
		Open(url)
			.Scopes.Select(scope => (scope.Type, scope.Pattern))
			.Should()
			.Equal((MatchType.Hostname, "example.com"));
	}

	[Theory]
	[InlineData("https://127.0.0.1/a/b", "127.0.0.1")]
	[InlineData("http://localhost:8080/a/b", "localhost")]
	[InlineData("https://www.bücher.example/", "www.bücher.example", "bücher.example")]
	[InlineData("https://www.xn--bcher-kva.example/", "www.xn--bcher-kva.example", "xn--bcher-kva.example")]
	[InlineData("https://a.b.example.co.uk/", "a.b.example.co.uk", "example.co.uk")]
	[InlineData("https://www.example.com./", "www.example.com.", "example.com.")]
	public void HostnamesComeFromTheHostOfTheLink(string url, params string[] expected)
	{
		Open(url)
			.Scopes.Where(scope => scope.Type == MatchType.Hostname)
			.Select(scope => scope.Pattern)
			.Should()
			.Equal(expected);
	}

	[Theory]
	[InlineData(@"C:\Reports\today.html", @"C:\Reports\")]
	[InlineData("file:///C:/Reports/today.html", @"C:\Reports\")]
	[InlineData(@"\\server\share\reports\today.html", @"\\server\share\reports\")]
	public void FilesOfferOnlyTheirFolder(string url, string folder)
	{
		var remember = Open(url);

		remember.Scopes.Select(scope => (scope.Type, scope.Pattern)).Should().Equal((MatchType.Folder, folder));
		remember.IsFolder.Should().BeTrue();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("not a url")]
	[InlineData("about:blank")]
	public void OffersNothingWithoutAHost(string? url)
	{
		var remember = Open(url);

		remember.CanRemember.Should().BeFalse();
		remember.Enabled = true;
		remember.CreateRule("browser").Should().BeNull();
	}

	[Theory]
	[InlineData(Page)]
	[InlineData("HTTPS://WWW.Example.COM:8443/Wiki/a%20b/Home?x=/y/")]
	[InlineData("https://www.bücher.example/ä/ö")]
	[InlineData("https://www.example.com./wiki/Home")]
	[InlineData("file:///C:/Reports/today.html")]
	public void EveryRuleMatchesTheLinkItWasMadeFor(string url)
	{
		var remember = Open(url, "ms-teams");
		remember.OnlyFromSourceApp = true;

		foreach (var scope in remember.Scopes)
		{
			remember.SelectedScope = scope;

			var rule = remember.CreateRule("browser")!;

			rule.MatchLength(new Uri(url), "ms-teams").Should().BePositive();
			rule.MatchLength(new Uri(url), "olk").Should().Be(0);
		}
	}

	[Fact]
	public void UntouchedCreatesNoRule()
	{
		Open(Page, "ms-teams").CreateRule("browser").Should().BeNull();
	}

	[Fact]
	public void TickingRememberCreatesAPlainHostRule()
	{
		var remember = Open(Page, "ms-teams");

		remember.Enabled = true;

		remember
			.CreateRule("browser")
			.Should()
			.BeEquivalentTo(new DefaultSetting(MatchType.Hostname, "www.example.com", "browser"));
	}

	[Fact]
	public void ChoosingAnotherScopeTurnsRememberOn()
	{
		var remember = Open(Page);

		remember.SelectedScope = remember.Scopes[2];

		remember.Enabled.Should().BeTrue();
		remember.CreateRule("browser")!.SettingKey.Should().Be("|Prefix|https://www.example.com/wiki/");
	}

	[Fact]
	public void ClearedSelectionIsIgnored()
	{
		var remember = Open(Page);

		remember.SelectedScope = null;

		remember.SelectedScope.Should().Be(remember.Scopes[0]);
		remember.Enabled.Should().BeFalse();
	}

	[Fact]
	public void OnlyFromSourceAppFollowsRemember()
	{
		var remember = Open(Page, "ms-teams");

		remember.OnlyFromSourceApp = true;

		remember.Enabled.Should().BeTrue();
		remember.CreateRule("browser")!.SourceApp.Should().Be("ms-teams");

		remember.Enabled = false;

		remember.OnlyFromSourceApp.Should().BeFalse();
	}

	[Fact]
	public void EditedLinkKeepsTheChosenKindOfScope()
	{
		var url = Handler(Page);
		var remember = new RememberChoice(url, "ms-teams") { OnlyFromSourceApp = true };
		remember.SelectedScope = remember.Scopes[2];

		url.UnderlyingTargetURL = "https://docs.example.net/guide/intro";

		remember.Enabled.Should().BeTrue();
		remember.OnlyFromSourceApp.Should().BeTrue();
		remember.SelectedScope!.Pattern.Should().Be("https://docs.example.net/guide/");
	}

	[Fact]
	public void DomainIsKeptWhenItIsTheHostOfTheEditedLink()
	{
		var url = Handler(Page);
		var remember = new RememberChoice(url, null);
		remember.SelectedScope = remember.Scopes[1];

		url.UnderlyingTargetURL = "https://example.com/";

		remember.Enabled.Should().BeTrue();
		remember.SelectedScope!.Pattern.Should().Be("example.com");
	}

	[Theory]
	[InlineData("https://docs.example.net/")]
	[InlineData(@"C:\Reports\today.html")]
	[InlineData("not a url")]
	public void RememberIsClearedWhenTheChosenScopeIsGone(string edited)
	{
		var url = Handler(Page);
		var remember = new RememberChoice(url, null);
		remember.SelectedScope = remember.Scopes[2];

		url.UnderlyingTargetURL = edited;

		remember.Enabled.Should().BeFalse();
		remember.SelectedScope.Should().Be(remember.Scopes.FirstOrDefault());
	}

	private static RememberChoice Open(string? url, string? sourceApp = null) => new(Handler(url), sourceApp);

	private static UrlHandler Handler(string? url) =>
		new(
			NullLogger<UrlHandler>.Instance,
			url,
			new SerializableSettings { ProbeRedirects = false, ProbeFavicons = false }
		);
}
