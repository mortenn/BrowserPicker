using System.Globalization;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// Notes in the picker's URL tooltip about link shapes that can disguise where a link leads.
/// </summary>
public sealed class DeceptiveLinkHintTests
{
	private const string NoNetworkRequest = "No network request was made.";

	public DeceptiveLinkHintTests()
	{
		CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
	}

	[Theory]
	[InlineData("https://www.example.com/path?user=someone@example.net#@fragment")]
	[InlineData("https://example.com/@someone")]
	[InlineData("https://example.com:443/")]
	[InlineData("http://example.com:80/")]
	[InlineData("ftp://example.com:21/file.txt")]
	[InlineData("mailto:someone@example.com")]
	[InlineData("custom://example.com:1234/")]
	[InlineData("https://1.2.3.4.example/")]
	[InlineData("https://xn--bcher-kva.example/")]
	[InlineData("file:///c:/folder/file.txt")]
	public void OrdinaryLinksHaveNoExtraNotes(string url)
	{
		Notes(url).Should().BeEmpty();
	}

	[Theory]
	[InlineData("https://bank.example@other.example/", "bank.example@")]
	[InlineData("https://bank.example:secret@other.example/", "bank.example:secret@")]
	[InlineData("https://bank.example%2Flogin@other.example/", "bank.example%2Flogin@")]
	public void UserInfoIsSeparatedFromTheHost(string url, string userInfo)
	{
		var presentation = UrlSecurityPresentation.FromDisplayUrl(url);

		presentation
			.Segments.Should()
			.Equal(
				new UrlDisplaySegment("https://", UrlDisplaySegmentKind.Scheme),
				new UrlDisplaySegment(userInfo, UrlDisplaySegmentKind.UserInfo),
				new UrlDisplaySegment("other", UrlDisplaySegmentKind.RegistrableDomain),
				new UrlDisplaySegment(".", UrlDisplaySegmentKind.RegistrableDomain),
				new UrlDisplaySegment("example", UrlDisplaySegmentKind.RegistrableDomain),
				new UrlDisplaySegment("/", UrlDisplaySegmentKind.Path)
			);
		Notes(url).Should().Equal("This link opens other.example. The text before the @ is not the host.");
	}

	[Theory]
	[InlineData("https://192.0.2.1/", "192.0.2.1")]
	[InlineData("https://192.0.2.1./", "192.0.2.1")]
	[InlineData("https://3221225985/", "192.0.2.1")]
	[InlineData("https://0xC0.0.2.1/", "192.0.2.1")]
	[InlineData("https://[2001:db8::1]/", "2001:db8::1")]
	public void IpAddressHostsAreNoted(string url, string address)
	{
		Notes(url).Should().Equal($"The host is an IP address ({address}), not a domain name.");
	}

	[Theory]
	[InlineData("https://example.com:8443/", "Port 8443 is not the default for HTTPS.")]
	[InlineData("https://example.com:80/", "Port 80 is not the default for HTTPS.")]
	[InlineData("http://example.com:443/", "Port 443 is not the default for HTTP.")]
	public void PortsOtherThanTheDefaultAreNoted(string url, string note)
	{
		Notes(url).Should().Equal(note);
	}

	// The look-alike letters are written as escapes, because they cannot be told apart in an editor.
	[Theory]
	[InlineData("https://\u0440\u0430ypal.example/", "\u0440\u0430ypal")] // Cyrillic er and a
	[InlineData("https://xn--ypal-43d9g.example/", "\u0440\u0430ypal")] // the same label as punycode
	[InlineData("https://www.g\u03BFod.example/", "g\u03BFod")] // Greek omicron
	[InlineData("https://\u0585pen.example/", "\u0585pen")] // Armenian oh
	[InlineData("https://\u30AB\u0430.example/", "\u30AB\u0430")] // katakana with Cyrillic
	[InlineData("https://\u3042\uD55C.example/", "\u3042\uD55C")] // hiragana with Hangul
	[InlineData("https://a\uA9B2.example/", "a\uA9B2")] // Javanese ha, a less common script
	public void LabelsMixingScriptsAreNoted(string url, string label)
	{
		Notes(url).Should().Equal(MixedScriptNote(label));
	}

	[Theory]
	[InlineData("https://пример.example/")] // one script per label
	[InlineData("https://пример-24.example/")] // digits and hyphens belong to every script
	[InlineData("https://ελλάδα.example/")]
	[InlineData("https://größe.example/")]
	[InlineData("https://tiếngviệt.example/")]
	[InlineData("https://例え.example/")] // kanji and hiragana
	[InlineData("https://日本のサーバーabc.example/")] // kanji, hiragana, katakana and Latin
	[InlineData("https://佐々木abc.example/")]
	[InlineData("https://中文abc.example/")]
	[InlineData("https://中文ㄅㄆabc.example/")] // Chinese with Bopomofo
	[InlineData("https://한국abc-漢字1.example/")]
	[InlineData("https://ไทย.example/")]
	[InlineData("https://हिन्दी.example/")]
	[InlineData("https://مثال.example/")]
	[InlineData("https://e\u0301te\u0301.example/")] // combining accents
	public void UsualScriptMixesAreNotNoted(string url)
	{
		Notes(url).Should().BeEmpty();
		Notes($"https://{new Uri(url).IdnHost}/").Should().BeEmpty();
	}

	[Fact]
	public void EachDeceptiveShapeOfALinkIsNoted()
	{
		Notes("https://bank.example@192.0.2.1:8443/")
			.Should()
			.Equal(
				"This link opens 192.0.2.1. The text before the @ is not the host.",
				"The host is an IP address (192.0.2.1), not a domain name.",
				"Port 8443 is not the default for HTTPS."
			);
		Notes("https://\u0430b.\u043Ed.example/")
			.Should()
			.Equal(MixedScriptNote("\u0430b"), MixedScriptNote("\u043Ed"));
	}

	private static string MixedScriptNote(string label) =>
		$"“{label}” mixes letters from different alphabets, which can imitate another name.";

	/// <summary>The notes in the tooltip, without the one every link has.</summary>
	private static List<string> Notes(string url)
	{
		var notes = UrlSecurityPresentation
			.FromDisplayUrl(url)
			.ToolTipLines.Where(line => line.Label == "Note")
			.Select(line => line.Value)
			.ToList();
		notes.Should().EndWith(NoNetworkRequest);
		return notes[..^1];
	}
}
