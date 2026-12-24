using System.IO;
using AwesomeAssertions;
using BrowserPicker.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// Hand edits to settings.json are picked up without a restart, and a reload never writes the file:
/// not when it applies the edit, and not while the file has errors (see issue #331 for why that matters).
/// </summary>
public sealed class SettingsFileReloadTests : IDisposable
{
	private const string Schema =
		"https://raw.githubusercontent.com/mortenn/BrowserPicker/main/schemas/browserpicker-settings.schema.json";

	private readonly string directory = Path.Combine(
		Path.GetTempPath(),
		"BrowserPickerTests",
		Guid.NewGuid().ToString("N")
	);
	private readonly string path;

	public SettingsFileReloadTests()
	{
		Directory.CreateDirectory(directory);
		path = Path.Combine(directory, "settings.json");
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

	private static string SettingsJson(bool alwaysPrompt, string rulePattern = "github.com") =>
		$$"""
			{
			  // comments are allowed when editing by hand
			  "$schema": "{{Schema}}",
			  "AlwaysPrompt": {{(alwaysPrompt ? "true" : "false")}},
			  "BrowserList": [
			    { "Name": "Firefox", "Id": "firefox", "Executable": "firefox.exe", "Profiles": [] }
			  ],
			  "Defaults": [
			    { "Type": "Hostname", "Pattern": "{{rulePattern}}", "Browser": "firefox" }
			  ]
			}
			""";

	private JsonAppSettings CreateSettings() => new(NullLogger<JsonAppSettings>.Instance, path, null);

	[Fact]
	public void ReloadAppliesAHandEditWithoutWritingTheFile()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var edited = SettingsJson(alwaysPrompt: true, rulePattern: "gitlab.com");
		File.WriteAllText(path, edited);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Reloaded);

		settings.AlwaysPrompt.Should().BeTrue();
		settings.Defaults.Should().ContainSingle(d => d.Pattern == "gitlab.com" && d.Browser == "firefox");
		settings.BrowserList.Should().ContainSingle(b => b.Id == "firefox");
		File.ReadAllText(path).Should().Be(edited, "a reload must not rewrite the user's file or drop its comments");
		settings.SettingsFileError.Should().BeNull();
	}

	[Theory]
	[InlineData("rule")]
	[InlineData("browser")]
	[InlineData("profile")]
	public void AChangeAfterLoadingIsSavedOncePerNotification(string changedItem)
	{
		var json = SettingsJson(alwaysPrompt: false)
			.Replace("\"Profiles\": []", "\"Profiles\": [{ \"Id\": \"work\", \"Name\": \"Work\" }]");
		File.WriteAllText(path, json);
		var logger = new SkippedSaveCounter();
		var settings = new JsonAppSettings(logger, path, null);
		// Saving stops while the file has errors, and each save that is skipped is logged, so they can be counted.
		File.WriteAllText(path, "{ not json");
		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Invalid);
		var rule = settings.Defaults.Single();
		var browser = settings.BrowserList.Single();
		var profile = browser.Profiles.Single();
		var notifications = 0;
		rule.PropertyChanged += (_, _) => notifications++;
		browser.PropertyChanged += (_, _) => notifications++;
		profile.PropertyChanged += (_, _) => notifications++;

		switch (changedItem)
		{
			case "rule":
				rule.Pattern = "gitlab.com";
				break;
			case "browser":
				browser.Usage++;
				break;
			case "profile":
				profile.Usage++;
				break;
		}

		notifications.Should().BePositive();
		logger.Count.Should().Be(notifications);
	}

	private sealed class SkippedSaveCounter : ILogger<JsonAppSettings>
	{
		public int Count { get; private set; }

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(
			LogLevel logLevel,
			EventId eventId,
			TState state,
			Exception? exception,
			Func<TState, Exception?, string> formatter
		)
		{
			if (eventId.Name == nameof(LoggingExtensions.LogSettingsSaveSkipped))
			{
				Count++;
			}
		}
	}

	[Fact]
	public void ReloadAppliesRuleOptionsAndRaisesChangeNotifications()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var changed = new List<string?>();
		settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
		File.WriteAllText(
			path,
			$$"""
			{
			  "$schema": "{{Schema}}",
			  "AlwaysAskWithoutDefault": true,
			  "OnlyCountBrowsersOnCurrentDesktop": true,
			  "BrowserList": [
			    { "Name": "Firefox", "Id": "firefox", "Executable": "firefox.exe", "Profiles": [] }
			  ],
			  "Defaults": [
			    { "Type": "Default", "Pattern": "", "Browser": "firefox" },
			    { "Type": "Hostname", "Pattern": "", "Browser": "firefox", "SourceApp": "ms-teams" }
			  ]
			}
			"""
		);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Reloaded);

		settings.AlwaysAskWithoutDefault.Should().BeTrue();
		settings.OnlyCountBrowsersOnCurrentDesktop.Should().BeTrue();
		settings.DefaultBrowser.Should().Be("firefox");
		settings.Defaults.Should().ContainSingle(d => d.Type == MatchType.Hostname && d.SourceApp == "ms-teams");
		changed
			.Should()
			.Contain([
				nameof(settings.AlwaysAskWithoutDefault),
				nameof(settings.OnlyCountBrowsersOnCurrentDesktop),
				nameof(settings.DefaultBrowser),
				nameof(settings.Defaults),
			]);
	}

	[Fact]
	public void ReloadIgnoresTheAppsOwnSave()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();

		settings.AlwaysPrompt = true;

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Unchanged);
	}

	[Fact]
	public void ReloadRaisesReloadedOnlyWhenSomethingWasApplied()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var reloads = 0;
		settings.SettingsFileReloaded += (_, _) => reloads++;

		settings.ReloadFromFile();
		File.WriteAllText(path, SettingsJson(alwaysPrompt: true));
		settings.ReloadFromFile();

		reloads.Should().Be(1);
	}

	[Fact]
	public void InvalidEditKeepsCurrentSettingsReportsTheErrorAndIsNotOverwritten()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		const string broken = """{ "AlwaysPrompt": true, "BrowserList": [ """;
		File.WriteAllText(path, broken);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Invalid);

		settings.SettingsFileError.Should().NotBeNullOrWhiteSpace().And.Contain(path);
		settings.AlwaysPrompt.Should().BeFalse();
		settings.BrowserList.Should().ContainSingle(b => b.Id == "firefox");

		// A change made in the settings window while the file is broken must not replace the user's edit.
		settings.FontSize = 20;
		File.ReadAllText(path).Should().Be(broken);
	}

	[Fact]
	public void FixingTheFileClearsTheErrorAndResumesSaving()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		File.WriteAllText(path, "{ not json");
		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Invalid);

		File.WriteAllText(path, SettingsJson(alwaysPrompt: true));
		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Reloaded);

		settings.SettingsFileError.Should().BeNull();
		settings.AlwaysPrompt.Should().BeTrue();
		settings.FontSize = 20;
		File.ReadAllText(path).Should().Contain("\"FontSize\": 20");
	}

	[Fact]
	public void WrongValueTypeIsReportedAsAnError()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		File.WriteAllText(
			path,
			SettingsJson(alwaysPrompt: false).Replace("\"AlwaysPrompt\": false", "\"AlwaysPrompt\": \"yes\"")
		);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Invalid);

		settings.SettingsFileError.Should().Contain("AlwaysPrompt");
	}

	[Fact]
	public void InvalidFileAtStartupIsReported()
	{
		File.WriteAllText(path, "{ not json");

		var settings = CreateSettings();

		settings.SettingsFileError.Should().NotBeNullOrWhiteSpace();
		File.ReadAllText(path).Should().Be("{ not json");
	}

	[Fact]
	public void LockedFileIsRetriedLaterAndChangesNothing()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var edited = SettingsJson(alwaysPrompt: true);
		File.WriteAllText(path, edited);

		using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Unavailable);
		}

		settings.AlwaysPrompt.Should().BeFalse();
		settings.SettingsFileError.Should().BeNull();
		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Reloaded);
		File.ReadAllText(path).Should().Be(edited);
	}

	[Fact]
	public void DeletedFileIsNotReloaded()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: true));
		var settings = CreateSettings();
		File.Delete(path);

		settings.ReloadFromFile().Should().Be(SettingsFileReloadResult.Unchanged);

		settings.AlwaysPrompt.Should().BeTrue();
		settings.BrowserList.Should().ContainSingle();
	}

	[Fact]
	public async Task WatcherReloadsAfterAnExternalChange()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var reloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		settings.SettingsFileReloaded += (_, _) => reloaded.TrySetResult();
		settings.StartWatchingFile();
		try
		{
			File.WriteAllText(path, SettingsJson(alwaysPrompt: true));

			await reloaded.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

			settings.AlwaysPrompt.Should().BeTrue();
		}
		finally
		{
			settings.StopWatchingFile();
		}
	}

	[Fact]
	public async Task WatcherDoesNotReloadTheAppsOwnSave()
	{
		File.WriteAllText(path, SettingsJson(alwaysPrompt: false));
		var settings = CreateSettings();
		var reloads = 0;
		settings.SettingsFileReloaded += (_, _) => Interlocked.Increment(ref reloads);
		settings.StartWatchingFile();
		try
		{
			settings.AlwaysPrompt = true;

			// Longer than the debounce, so a reload of our own save would have happened by now.
			await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

			reloads.Should().Be(0);
		}
		finally
		{
			settings.StopWatchingFile();
		}
	}
}
