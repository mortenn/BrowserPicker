namespace BrowserPicker.Common.Tests;

public class UserGuideTests
{
	[Theory]
	[InlineData(null, "https://mortenn.github.io/BrowserPicker/")]
	[InlineData("", "https://mortenn.github.io/BrowserPicker/")]
	[InlineData("picker.html", "https://mortenn.github.io/BrowserPicker/picker.html")]
	[InlineData("rules.html#test-your-rules", "https://mortenn.github.io/BrowserPicker/rules.html#test-your-rules")]
	public void PointsAtPagesOfTheGuide(string? page, string expected)
	{
		Assert.Equal(expected, UserGuide.PageUri(page).AbsoluteUri);
	}

	[Theory]
	[InlineData("https://example.com/")]
	[InlineData("../other-repo/")]
	[InlineData("//example.com/BrowserPicker/")]
	public void StaysOnTheGuideSite(string page)
	{
		Assert.Equal(UserGuide.HomeUrl, UserGuide.PageUri(page).AbsoluteUri);
	}
}
