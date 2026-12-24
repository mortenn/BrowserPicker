namespace BrowserPicker.Common.Tests;

public class CommandLineTests
{
	[Fact]
	public void ListShowsStateAndProfilesAndSkipsRemovedBrowsers()
	{
		var firefox = new BrowserModel { Id = "firefox-id", Name = "Firefox" };
		firefox.Profiles.Add(new BrowserProfile("work", "Work", "-P Work"));
		var edge = new BrowserModel
		{
			Id = "edge-id",
			Name = "Edge",
			Disabled = true,
		};
		var removed = new BrowserModel
		{
			Id = "old-id",
			Name = "Old browser",
			Removed = true,
		};

		var text = CommandLineOutput.FormatList([firefox, edge, removed], b => b == firefox, "firefox");

		Assert.Contains($"Firefox  [id: {firefox.Id}]  (running, fallback)", text);
		Assert.Contains("    Work  [profile id: work]", text);
		Assert.Contains($"Edge  [id: {edge.Id}]  (disabled)", text);
		Assert.DoesNotContain("Old browser", text);
	}

	[Fact]
	public void FindsBrowsersByIdOrNameAndProfilesByIdOrName()
	{
		var firefox = new BrowserModel { Id = "firefox-id", Name = "Firefox" };
		var work = new BrowserProfile("work-id", "Work", "-P Work");
		firefox.Profiles.Add(work);
		var removed = new BrowserModel
		{
			Id = "removed-id",
			Name = "Removed",
			Removed = true,
		};
		BrowserModel[] browsers = [firefox, removed];

		Assert.Same(firefox, CommandLineOutput.FindBrowser(browsers, firefox.Id));
		Assert.Same(firefox, CommandLineOutput.FindBrowser(browsers, "firefox"));
		Assert.Null(CommandLineOutput.FindBrowser(browsers, "Removed"));
		Assert.Same(work, CommandLineOutput.FindProfile(firefox, "WORK-ID"));
		Assert.Same(work, CommandLineOutput.FindProfile(firefox, "work"));
		Assert.Null(CommandLineOutput.FindProfile(firefox, "Home"));
		Assert.Equal("Firefox (profile: Work)", CommandLineOutput.Describe(firefox, work));
	}
}
