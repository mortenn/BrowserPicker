using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public class UrlShortenerListTests
{
	[Fact]
	public void AddsNewDefaultShortenersToSavedList()
	{
		var settings = new SerializableSettings
		{
			DisableNetworkAccess = true,
			ProbeRedirects = false,
			ProbeFavicons = false,
			UrlShorteners = ["bit.ly", "example.com"],
		};

		_ = new UrlHandler(NullLogger<UrlHandler>.Instance, "https://www.github.com/", settings);

		settings.UrlShorteners.Should().Contain(["linkprotect.cudasvc.com", "dub.sh", "shorturl.at", "example.com"]);
		settings.UrlShorteners.Should().OnlyHaveUniqueItems();
	}
}
