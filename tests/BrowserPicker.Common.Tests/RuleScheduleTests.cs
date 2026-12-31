using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using BrowserPicker.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

/// <summary>
/// Schedules turn rules on or off on certain days and hours (issue #433).
/// </summary>
public sealed class RuleScheduleTests : IDisposable
{
	private static readonly Uri Url = new("https://www.example.com/wiki/Home");

	private static readonly DayOfWeek[] Workdays =
	[
		DayOfWeek.Monday,
		DayOfWeek.Tuesday,
		DayOfWeek.Wednesday,
		DayOfWeek.Thursday,
		DayOfWeek.Friday,
	];

	private readonly string directory = Path.Combine(
		Path.GetTempPath(),
		"BrowserPickerTests",
		Guid.NewGuid().ToString("N")
	);

	private string SettingsPath => Path.Combine(directory, "settings.json");

	public void Dispose()
	{
		try
		{
			Directory.Delete(directory, recursive: true);
		}
		catch (IOException)
		{
			// best effort; also covers tests that never created the folder
		}
	}

	private static RuleSchedule Schedule(string id, string from, string to, params DayOfWeek[] days) =>
		new()
		{
			Id = id,
			Name = id,
			Days = days,
			From = TimeOnly.Parse(from, CultureInfo.InvariantCulture),
			To = TimeOnly.Parse(to, CultureInfo.InvariantCulture),
		};

	private static DateTime At(string local) => DateTime.Parse(local, CultureInfo.InvariantCulture);

	private static DefaultSetting Rule(
		bool enabled,
		Dictionary<string, bool>? schedules = null,
		string pattern = "example.com"
	) => new(MatchType.Hostname, pattern, "firefox") { Enabled = enabled, Schedules = schedules };

	// 2026-03-02 is a Monday.
	[Theory]
	[InlineData("2026-03-02 08:59:59.9999999", false)]
	[InlineData("2026-03-02 09:00", true)]
	[InlineData("2026-03-02 16:59:59.9999999", true)]
	[InlineData("2026-03-02 17:00", false)]
	[InlineData("2026-03-06 12:00", true)]
	[InlineData("2026-03-07 12:00", false)]
	[InlineData("2026-03-08 12:00", false)]
	public void ScheduleStartsAtFromAndEndsBeforeToOnItsDays(string now, bool expected)
	{
		Schedule("office", "09:00", "17:00", Workdays).IsActive(At(now)).Should().Be(expected);
	}

	[Theory]
	[InlineData("2026-03-06 21:59", false)]
	[InlineData("2026-03-06 22:00", true)]
	[InlineData("2026-03-07 00:00", true)]
	[InlineData("2026-03-07 05:59:59", true)]
	[InlineData("2026-03-07 06:00", false)]
	[InlineData("2026-03-07 22:00", false)]
	[InlineData("2026-03-06 05:00", false)]
	public void ScheduleAcrossMidnightBelongsToTheDayItStarts(string now, bool expected)
	{
		Schedule("friday-night", "22:00", "06:00", DayOfWeek.Friday).IsActive(At(now)).Should().Be(expected);
	}

	[Theory]
	[InlineData("2026-03-06 23:59:59", false)]
	[InlineData("2026-03-07 00:00", true)]
	[InlineData("2026-03-08 23:59:59.9999999", true)]
	[InlineData("2026-03-09 00:00", false)]
	public void MidnightToMidnightIsTheWholeDay(string now, bool expected)
	{
		var weekend = Schedule("weekend", "00:00", "00:00", DayOfWeek.Saturday, DayOfWeek.Sunday);

		weekend.IsActive(At(now)).Should().Be(expected);
	}

	[Theory]
	[InlineData("2026-03-02 07:59", false)]
	[InlineData("2026-03-02 08:00", true)]
	[InlineData("2026-03-03 07:59", true)]
	[InlineData("2026-03-03 08:00", false)]
	public void EqualTimesLast24HoursFromTheStartingDay(string now, bool expected)
	{
		Schedule("monday", "08:00", "08:00", DayOfWeek.Monday).IsActive(At(now)).Should().Be(expected);
	}

	[Fact]
	public void ScheduleWithoutDaysIsNeverActive()
	{
		Schedule("none", "00:00", "00:00").IsActive(At("2026-03-02 12:00")).Should().BeFalse();
	}

	// In Oslo the clock goes from 02:00 to 03:00 on 2026-03-29, and from 03:00 back to 02:00 on 2026-10-25.
	[Theory]
	[InlineData("2026-03-29T00:59:59Z", false)]
	[InlineData("2026-03-29T01:00:00Z", false)]
	[InlineData("2026-10-25T00:30:00Z", true)]
	[InlineData("2026-10-25T01:30:00Z", true)]
	[InlineData("2026-10-25T02:00:00Z", false)]
	public void ScheduleFollowsTheClockWhenDaylightSavingTimeChanges(string utc, bool expected)
	{
		var oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");
		var now = TimeZoneInfo.ConvertTime(DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture), oslo).DateTime;

		Schedule("skipped-or-repeated", "02:00", "03:00", DayOfWeek.Sunday).IsActive(now).Should().Be(expected);
	}

	[Theory]
	[InlineData(true, false, "2026-03-02 12:00", false)]
	[InlineData(true, false, "2026-03-02 18:00", true)]
	[InlineData(false, true, "2026-03-02 12:00", true)]
	[InlineData(false, true, "2026-03-02 18:00", false)]
	public void ScheduleDecidesWhileActiveAndEnabledOtherwise(
		bool enabled,
		bool enabledDuring,
		string now,
		bool expected
	)
	{
		var active = RuleSchedule.ActiveAt([Schedule("office", "09:00", "17:00", Workdays)], At(now));

		var length = Rule(enabled, new() { ["office"] = enabledDuring }).MatchLength(Url, null, active);

		length.Should().Be(expected ? "example.com".Length : 0);
	}

	[Theory]
	[InlineData(true, false, "second")]
	[InlineData(false, true, "first")]
	public void OffWinsWhenActiveSchedulesDisagree(bool first, bool second, string deciding)
	{
		RuleSchedule[] active = [Schedule("first", "00:00", "00:00"), Schedule("second", "00:00", "00:00")];
		var rule = Rule(enabled: true, new() { ["first"] = first, ["second"] = second });

		rule.IsEnabled(active).Should().BeFalse();
		rule.GetDecidingSchedule(active)!.Id.Should().Be(deciding);
	}

	[Fact]
	public void OtherActiveSchedulesDoNotAffectARule()
	{
		RuleSchedule[] active = [Schedule("other", "00:00", "00:00")];

		Rule(enabled: true, new() { ["office"] = false }).IsEnabled(active).Should().BeTrue();
		Rule(enabled: false).IsEnabled(active).Should().BeFalse();
	}

	[Fact]
	public void MatchesForTestDefaultsFollowTheSchedules()
	{
		RuleSchedule[] active = [Schedule("office", "00:00", "00:00")];
		var turnedOff = Rule(enabled: true, new() { ["office"] = false }, "www.example.com");
		var turnedOn = Rule(enabled: false, new() { ["office"] = true });
		DefaultSetting[] rules = [turnedOff, turnedOn];

		DefaultSetting.FindDisabledMatch(rules, Url, null, active).Should().BeSameAs(turnedOff);
		DefaultSetting.FindEnabledMatch(rules, Url, null, active).Should().BeSameAs(turnedOn);
		DefaultSetting.FindDisabledMatch(rules, Url, null, []).Should().BeSameAs(turnedOn);
		DefaultSetting.FindEnabledMatch(rules, Url, null, []).Should().BeSameAs(turnedOff);
	}

	[Theory]
	[InlineData(12, false)]
	[InlineData(18, true)]
	public async Task FaviconIsNotRequestedForARuleThatIsOff(int hour, bool expected)
	{
		var settings = new SerializableSettings
		{
			// Nothing listens on port 1, so the request fails at once.
			Defaults = [Rule(enabled: true, new() { ["office"] = false }, "127.0.0.1")],
			Schedules = [Schedule("office", "09:00", "17:00", Workdays)],
		};
		var handler = new UrlHandler(
			NullLogger<UrlHandler>.Instance,
			"http://127.0.0.1:1/",
			settings,
			new FixedLocalClock(new DateTime(2026, 3, 2, hour, 0, 0))
		);

		await handler.Start(CancellationToken.None);
		if (!expected)
		{
			// Later settings changes are judged at the time the link was opened as well.
			await handler.RefreshFavicon(settings, CancellationToken.None);
		}

		handler.FavIconProbed.Should().Be(expected);
	}

	[Fact]
	public void SettingsWithoutSchedulesDoNotMentionThem()
	{
		var settings = Load("""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox" }""", "");

		settings.ExportSettingsJson().Should().NotContain("Schedules");
	}

	[Fact]
	public void SchedulesSurviveSavingExportAndImport()
	{
		var settings = Load("""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox" }""", "");
		settings.AddSchedule(Schedule("office", "09:00", "17:30", Workdays));
		settings.Defaults.Single().SetSchedule("office", false);
		settings.Schedules.Single().Name = "Work";

		var reloaded = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, SettingsPath, null);
		var imported = Load("", "");
		imported.TryImportSettingsJson(reloaded.ExportSettingsJson(), "test");

		var schedule = imported.Schedules.Should().ContainSingle().Subject;
		schedule.Id.Should().Be("office");
		schedule.Name.Should().Be("Work");
		schedule.Days.Should().Equal(Workdays);
		schedule.From.Should().Be(new TimeOnly(9, 0));
		schedule.To.Should().Be(new TimeOnly(17, 30));
		imported.Defaults.Single().Schedules.Should().Equal(new Dictionary<string, bool> { ["office"] = false });
		var json = JsonNode.Parse(File.ReadAllText(SettingsPath))!;
		json["Schedules"]![0]!["Days"]![0]!.GetValue<string>().Should().Be("Monday");
		json["Schedules"]![0]!["From"]!.GetValue<string>().Should().Be("09:00:00");
		json["Defaults"]![0]!["Schedules"]!["office"]!.GetValue<bool>().Should().BeFalse();
	}

	[Fact]
	public void LoadingKeepsSchedulesInTheFileWhenThereAreNoRules()
	{
		Load("", """{ "Id": "weekend", "Name": "Weekend", "Days": ["Saturday"], "From": "00:00", "To": "00:00" }""");

		var file = JsonNode.Parse(File.ReadAllText(SettingsPath))!;

		file["Schedules"]!.AsArray().Should().ContainSingle();
	}

	[Fact]
	public void HandWrittenScheduleNeedsOnlyANameAndShortTimes()
	{
		var settings = Load(
			"""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Schedules": { "Lunch": false } }""",
			"""{ "Name": "Lunch", "Days": ["Friday", "Monday"], "From": "11:30", "To": "12:15" }"""
		);

		settings.Schedules.Single().Id.Should().Be("Lunch");
		settings.Schedules.Single().Days.Should().Equal(DayOfWeek.Monday, DayOfWeek.Friday);
		settings.Schedules.Single().IsActive(At("2026-03-02 12:00")).Should().BeTrue();
		settings.Defaults.Single().Schedules.Should().ContainKey("Lunch");
	}

	[Fact]
	public void EditingARuleKeepsItsScheduleAndDeletingItRemovesTheLink()
	{
		var settings = Load("""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox" }""", "");
		settings.AddSchedule(Schedule("office", "09:00", "17:00", Workdays));
		var rule = settings.Defaults.Single();
		rule.SetSchedule("office", true);

		rule.Type = MatchType.Prefix;
		rule.Pattern = "https://example.org/";
		var edited = new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, SettingsPath, null);

		edited.Defaults.Single().Schedules.Should().ContainKey("office");

		rule.Deleted = true;

		File.ReadAllText(SettingsPath).Should().Contain("\"office\"").And.NotContain("\"office\": true");
	}

	[Fact]
	public void RemovingAScheduleRemovesItFromItsRules()
	{
		var settings = Load("""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox" }""", "");
		settings.AddSchedule(Schedule("office", "09:00", "17:00", Workdays));
		settings.Defaults.Single().SetSchedule("office", true);

		settings.RemoveSchedule(settings.Schedules.Single());

		settings.Defaults.Single().Schedules.Should().BeNull();
		File.ReadAllText(SettingsPath).Should().NotContain("Schedules");
	}

	[Fact]
	public void UnknownSchedulesAreDroppedFromRulesOnLoad()
	{
		var settings = Load(
			"""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Schedules": { "gone": false } }""",
			""
		);

		settings.Defaults.Single().Schedules.Should().BeNull();
	}

	[Fact]
	public void AddedSchedulesGetDifferentIds()
	{
		var settings = Load("", "");

		settings.AddSchedule(Schedule("weekend", "00:00", "00:00"));
		settings.AddSchedule(Schedule("weekend", "00:00", "00:00"));
		settings.AddSchedule(Schedule("weekend", "00:00", "00:00"));

		settings.Schedules.Select(s => s.Id).Should().Equal("weekend", "weekend-2", "weekend-3");
	}

	[Theory]
	[InlineData("""{ "Name": "Bad", "Days": ["Mon"], "From": "09:00", "To": "17:00" }""")]
	[InlineData("""{ "Name": "Bad", "Days": ["Monday"], "From": "09:00", "To": "24:00:00" }""")]
	[InlineData("""{ "Name": "Bad", "Days": "Monday", "From": "09:00", "To": "17:00" }""")]
	[InlineData("null")]
	[InlineData("5")]
	public void AnUnreadableScheduleIsSkippedAndTheRestIsKept(string unreadable)
	{
		var settings = Load(
			"""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Schedules": { "Bad": false, "Lunch": false } }""",
			unreadable + """, { "Name": "Lunch", "Days": ["Friday"], "From": "11:30", "To": "12:15" }"""
		);

		settings.Schedules.Select(s => s.Id).Should().Equal("Lunch");
		settings.BrowserList.Should().ContainSingle();
		settings.Defaults.Single().Schedules.Should().Equal(new Dictionary<string, bool> { ["Lunch"] = false });
	}

	[Theory]
	[InlineData("""{ "Lunch": "yes" }""", false)]
	[InlineData("""{ "Lunch": { "During": true } }""", false)]
	[InlineData("""{ "Other": [1, 2], "Lunch": true }""", true)]
	[InlineData("""["Lunch"]""", false)]
	[InlineData("true", false)]
	public void UnreadableSchedulesOfARuleAreLeftOut(string schedules, bool linked)
	{
		var settings = Load(
			$$"""{ "Schedules": {{schedules}}, "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox" }""",
			"""{ "Name": "Lunch", "Days": ["Friday"], "From": "11:30", "To": "12:15" }"""
		);

		var rule = settings.Defaults.Single();
		rule.Pattern.Should().Be("example.com");
		(rule.Schedules?.ContainsKey("Lunch") == true).Should().Be(linked);
	}

	[Fact]
	public void SchedulesWithTheSameIdGetDifferentIdsOnLoad()
	{
		var settings = Load(
			"""{ "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Schedules": { "Lunch": false } }""",
			"""{ "Name": "Lunch", "Days": ["Friday"] }, { "Name": "Lunch", "Days": ["Monday"] }"""
		);

		settings.Schedules.Select(s => s.Id).Should().Equal("Lunch", "Lunch-2");

		settings.RemoveSchedule(settings.Schedules[1]);

		settings.Defaults.Single().Schedules.Should().ContainKey("Lunch");
	}

	[Fact]
	public void ImportingHandlesUnreadableAndRepeatedSchedulesLikeLoading()
	{
		var settings = Load("", "");

		settings.TryImportSettingsJson(
			"""
			{
			  "BrowserList": [{ "Name": "Firefox", "Id": "firefox", "Executable": "firefox.exe", "Profiles": [] }],
			  "Defaults": [
			    { "Type": "Hostname", "Pattern": "example.com", "Browser": "firefox", "Schedules": { "Lunch": false } }
			  ],
			  "Schedules": [
			    { "Name": "Bad", "Days": ["Mon"] },
			    { "Name": "Lunch", "Days": ["Friday"] },
			    { "Name": "Lunch", "Days": ["Monday"] }
			  ]
			}
			""",
			"test"
		);

		settings.Schedules.Select(s => s.Id).Should().Equal("Lunch", "Lunch-2");
		settings.Schedules[0].Days.Should().Equal(DayOfWeek.Friday);
		settings.Defaults.Single().Schedules.Should().Equal(new Dictionary<string, bool> { ["Lunch"] = false });
	}

	private JsonAppSettings Load(string rule, string schedule)
	{
		Directory.CreateDirectory(directory);
		File.WriteAllText(
			SettingsPath,
			$$"""
			{
			  "BrowserList": [
			    { "Name": "Firefox", "Id": "firefox", "Executable": "firefox.exe", "Profiles": [] }
			  ],
			  "Defaults": [{{rule}}]{{(schedule == "" ? "" : $", \"Schedules\": [{schedule}]")}}
			}
			"""
		);
		return new JsonAppSettings(NullLogger<JsonAppSettings>.Instance, SettingsPath, null);
	}

	private sealed class FixedLocalClock(DateTime localNow) : TimeProvider
	{
		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

		public override DateTimeOffset GetUtcNow() => new(localNow, TimeSpan.Zero);
	}
}
