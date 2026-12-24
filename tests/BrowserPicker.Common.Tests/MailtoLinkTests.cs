using System.IO;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MatchType = BrowserPicker.Common.MatchType;

namespace BrowserPicker.Common.Tests;

public sealed class MailtoLinkTests : IDisposable
{
	private const string Link = "mailto:alice@contoso.com?subject=Hello";
	private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

	// A folder that doesn't exist yet, as on a first start.
	private readonly string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

	private string RecordFile => Path.Combine(folder, "mailto-last-launch.txt");

	public void Dispose()
	{
		if (Directory.Exists(folder))
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[Theory]
	[InlineData("mailto:alice@contoso.com")]
	[InlineData("mailto:Alice@Mail.Contoso.com?subject=Hello%20there")]
	public void HostnameRuleMatchesTheRecipientDomain(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "contoso.com", "Edge");

		rule.MatchLength(new Uri(url)).Should().Be("contoso.com".Length);
	}

	[Theory]
	[InlineData("mailto:alice@fabrikam.com")]
	[InlineData("mailto:?subject=No%20recipient")]
	public void HostnameRuleDoesNotMatchOtherRecipients(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "contoso.com", "Edge");

		rule.MatchLength(new Uri(url)).Should().Be(0);
	}

	[Fact]
	public async Task MailtoLinkKeepsItsRecipientDomainAsHostName()
	{
		const string url = "mailto:alice@contoso.com?subject=Hello";
		var handler = new UrlHandler(
			NullLogger<UrlHandler>.Instance,
			url,
			new SerializableSettings
			{
				DisableNetworkAccess = true,
				ProbeRedirects = false,
				ProbeFavicons = false,
			}
		);

		await handler.Start(CancellationToken.None);

		handler.HostName.Should().Be("contoso.com");
		handler.GetTargetUrl(expandFileUrls: false).Should().Be(url);
	}

	[Fact]
	public async Task MailtoLinkIsNotProbedForRedirects()
	{
		var handler = CreateHandler(Link, probeRedirects: true);

		await handler.Start(CancellationToken.None);

		handler.UnderlyingTargetURL.Should().Be(Link);
	}

	[Theory]
	[InlineData(0, false)]
	[InlineData(4.9, false)]
	[InlineData(5, true)]
	[InlineData(-1, true)] // The clock was set back.
	public void SameLinkIsOnlyRecordedAgainAfterFiveSeconds(double secondsLater, bool expected)
	{
		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();

		// Each link starts a new process, so nothing is kept in the handler.
		CreateHandler(Link).TryRecordMailtoLaunch(Now.AddSeconds(secondsLater), RecordFile).Should().Be(expected);
	}

	[Fact]
	public void AnotherLinkIsRecordedRightAway()
	{
		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile);

		CreateHandler("mailto:bob@contoso.com").TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();
	}

	[Fact]
	public void WebLinksAreNotRecorded()
	{
		var handler = CreateHandler("https://contoso.com/");

		handler.TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();
		handler.TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();

		File.Exists(RecordFile).Should().BeFalse();
	}

	[Fact]
	public void TheLinkItselfIsNotWrittenToTheFile()
	{
		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile);

		File.ReadAllText(RecordFile).Should().NotContainAny("alice", "contoso", "Hello");
	}

	[Theory]
	[InlineData("")]
	[InlineData("not a record")]
	[InlineData("yesterday 00")]
	public void DamagedRecordIsReplaced(string content)
	{
		Directory.CreateDirectory(folder);
		File.WriteAllText(RecordFile, content);

		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();
		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile).Should().BeFalse();
	}

	[Fact]
	public void LinkOpensWhenTheRecordCannotBeRead()
	{
		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile);
		using var locked = new FileStream(RecordFile, FileMode.Open, FileAccess.Read, FileShare.None);

		CreateHandler(Link).TryRecordMailtoLaunch(Now, RecordFile).Should().BeTrue();
	}

	private static UrlHandler CreateHandler(string url, bool probeRedirects = false) =>
		new(
			NullLogger<UrlHandler>.Instance,
			url,
			new SerializableSettings
			{
				ProbeRedirects = probeRedirects,
				RedirectsKnownOnly = false,
				ProbeFavicons = false,
			}
		);
}
