using System.IO;
using System.Text.Json;
using AwesomeAssertions;
using BrowserPicker.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// The notification after an automatic launch is off unless the user turns it on, and the choice is saved
/// and picked up from a hand-edited settings.json like the other Behaviour settings.
/// </summary>
public sealed class NotifyAfterAutomaticLaunchTests : IDisposable
{
	private readonly string directory = Path.Combine(
		Path.GetTempPath(),
		"BrowserPickerTests",
		Guid.NewGuid().ToString("N")
	);

	public NotifyAfterAutomaticLaunchTests()
	{
		Directory.CreateDirectory(directory);
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(directory, recursive: true);
		}
		catch (IOException)
		{
			// best effort
		}
	}

	[Fact]
	public void SettingsWithoutTheOptionLeaveItOff()
	{
		var settings = JsonSerializer.Deserialize<SerializableSettings>("""{ "AlwaysPrompt": false }""");

		settings!.NotifyAfterAutomaticLaunch.Should().BeFalse();
	}

	[Fact]
	public void TheOptionSurvivesASettingsRoundTrip()
	{
		var original = new SerializableSettings { NotifyAfterAutomaticLaunch = true };

		var json = JsonSerializer.Serialize(new SerializableSettings(original));
		var restored = JsonSerializer.Deserialize<SerializableSettings>(json);

		restored!.NotifyAfterAutomaticLaunch.Should().BeTrue();
	}

	[Fact]
	public void ReloadAppliesAHandEditAndNotifies()
	{
		var path = Path.Combine(directory, "settings.json");
		File.WriteAllText(path, """{ "AlwaysPrompt": false, "BrowserList": [], "Defaults": [] }""");
		var settings = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, path, null);
		var changed = new List<string?>();
		settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		File.WriteAllText(
			path,
			"""{ "AlwaysPrompt": false, "NotifyAfterAutomaticLaunch": true, "BrowserList": [], "Defaults": [] }"""
		);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Reloaded);
		settings.NotifyAfterAutomaticLaunch.Should().BeTrue();
		changed.Should().Contain(nameof(settings.NotifyAfterAutomaticLaunch));
	}
}
