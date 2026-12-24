using System.Text.Json;
using AwesomeAssertions;

namespace BrowserPicker.Common.Tests;

public sealed class ForcePickerKeysTests
{
	[Fact]
	public void SettingsWithoutTheKeysDefaultToAlt()
	{
		var settings = JsonSerializer.Deserialize<SerializableSettings>("""{ "AlwaysPrompt": false }""");

		settings!.ForcePickerKeys.Should().Be(ForcePickerKeys.Alt);
	}

	[Fact]
	public void ChosenKeysSurviveASettingsRoundTrip()
	{
		var original = new SerializableSettings { ForcePickerKeys = ForcePickerKeys.CtrlShift };

		var json = JsonSerializer.Serialize(new SerializableSettings(original));
		var restored = JsonSerializer.Deserialize<SerializableSettings>(json);

		restored!.ForcePickerKeys.Should().Be(ForcePickerKeys.CtrlShift);
	}
}
