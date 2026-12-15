using System.Text.Json;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

public class BrowserProfileOrderTests
{
	private static List<BrowserProfile> Profiles(params string[] names) =>
		[.. names.Select(name => new BrowserProfile(name, name, null))];

	private static IEnumerable<string> Manual(IEnumerable<BrowserProfile> profiles) =>
		BrowserProfileOrder.Apply(profiles, SerializableSettings.SortOrder.Manual).Select(p => p.Name);

	[Fact]
	public void MovingAProfileChangesOnlyTheManualOrder()
	{
		var profiles = Profiles("A", "B", "C");

		BrowserProfileOrder.Move(profiles, profiles[2], -1);

		Manual(profiles).Should().Equal("A", "C", "B");
		BrowserProfileOrder
			.Apply(profiles, SerializableSettings.SortOrder.Automatic)
			.Select(p => p.Name)
			.Should()
			.Equal("A", "B", "C");
	}

	[Fact]
	public void NewProfilesComeAfterPositionedOnes()
	{
		var profiles = Profiles("A", "B");
		BrowserProfileOrder.Move(profiles, profiles[1], -1);

		profiles.Insert(0, new BrowserProfile("New", "New", null));

		Manual(profiles).Should().Equal("B", "A", "New");
	}

	[Fact]
	public void ProfilesCannotMovePastTheEnds()
	{
		var profiles = Profiles("A", "B");

		BrowserProfileOrder.CanMove(profiles, profiles[0], -1).Should().BeFalse();
		BrowserProfileOrder.CanMove(profiles, profiles[0], 1).Should().BeTrue();
		BrowserProfileOrder.CanMove(profiles, profiles[1], 1).Should().BeFalse();
		BrowserProfileOrder.Move(profiles, profiles[0], -1);

		Manual(profiles).Should().Equal("A", "B");
	}

	[Fact]
	public void ManualOrderSurvivesJsonRoundTrip()
	{
		var browser = new BrowserModel("Chrome", null, "chrome.exe");
		browser.Profiles.AddRange(Profiles("A", "B", "C"));
		BrowserProfileOrder.Move(browser.Profiles, browser.Profiles[0], 1);

		var restored = JsonSerializer.Deserialize<BrowserModel>(JsonSerializer.Serialize(browser))!;

		Manual(restored.Profiles).Should().Equal("B", "A", "C");
	}
}
