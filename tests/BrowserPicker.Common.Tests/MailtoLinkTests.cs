using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public class MailtoLinkTests
{
	[Theory]
	[InlineData("mailto:alice@contoso.com")]
	[InlineData("mailto:Alice@Mail.Contoso.com?subject=Hello%20there")]
	public void HostnameRuleMatchesTheRecipientDomain(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "contoso.com", "Edge");

		Assert.Equal("contoso.com".Length, rule.MatchLength(new Uri(url)));
	}

	[Theory]
	[InlineData("mailto:alice@fabrikam.com")]
	[InlineData("mailto:?subject=No%20recipient")]
	public void HostnameRuleDoesNotMatchOtherRecipients(string url)
	{
		var rule = new DefaultSetting(MatchType.Hostname, "contoso.com", "Edge");

		Assert.Equal(0, rule.MatchLength(new Uri(url)));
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
}
