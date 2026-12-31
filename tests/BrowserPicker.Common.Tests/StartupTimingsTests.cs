using System.Diagnostics;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Common.Tests;

public class StartupTimingsTests
{
	[Fact]
	public void LogsEachMilestoneAtDebugWithTheTimeSinceTheProcessStarted()
	{
		var logger = new RecordingLogger();
		var timings = new StartupTimings(logger, () => DateTime.UtcNow.AddSeconds(-5));

		timings.Mark(StartupMilestone.SettingsLoaded);
		timings.Mark(StartupMilestone.PickerRendered);

		logger.Entries.Select(e => e.Milestone).Should().Equal("SettingsLoaded", "PickerRendered");
		logger.Entries.Should().OnlyContain(e => e.Level == LogLevel.Debug);
		logger.Entries.Should().OnlyContain(e => e.Elapsed >= 5000 && e.Elapsed < 60_000);
		logger.Entries[1].Elapsed.Should().BeGreaterThanOrEqualTo(logger.Entries[0].Elapsed);
	}

	[Fact]
	public void MeasuresFromTheStartOfThisProcessByDefault()
	{
		using var process = Process.GetCurrentProcess();
		var logger = new RecordingLogger();
		var timings = new StartupTimings(logger);

		var before = (DateTime.Now - process.StartTime).TotalMilliseconds;
		timings.Mark(StartupMilestone.SettingsLoaded);
		var after = (DateTime.Now - process.StartTime).TotalMilliseconds;

		logger.Entries.Should().ContainSingle().Which.Elapsed.Should().BeInRange((long)before - 1, (long)after + 1);
	}

	[Fact]
	public void LogsAMilestoneOnlyTheFirstTime()
	{
		var logger = new RecordingLogger();
		var timings = new StartupTimings(logger);

		timings.Mark(StartupMilestone.PickerRendered);
		timings.Mark(StartupMilestone.PickerRendered);

		logger.Entries.Should().ContainSingle();
	}

	[Fact]
	public void LogsNothingAfterStop()
	{
		var logger = new RecordingLogger();
		var timings = new StartupTimings(logger);

		timings.Mark(StartupMilestone.SettingsLoaded);
		timings.Stop();
		timings.Mark(StartupMilestone.ExitRequested);

		logger.Entries.Select(e => e.Milestone).Should().Equal("SettingsLoaded");
	}

	[Fact]
	public void MeasuresAndLogsNothingWhenDebugIsOffAtStartup()
	{
		var logger = new RecordingLogger { Minimum = LogLevel.Information };
		var measured = false;
		var timings = new StartupTimings(
			logger,
			() =>
			{
				measured = true;
				return DateTime.UtcNow;
			}
		);

		timings.Mark(StartupMilestone.SettingsLoaded);
		// Turned on in the settings window, long after startup.
		logger.Minimum = LogLevel.Debug;
		timings.Mark(StartupMilestone.PickerRendered);

		measured.Should().BeFalse();
		logger.Entries.Should().BeEmpty();
	}

	[Fact]
	public void LeavesNoActivityRunningThatHttpRequestsWouldSendToServers()
	{
		var logger = new RecordingLogger();
		var timings = new StartupTimings(logger);

		timings.Mark(StartupMilestone.SettingsLoaded);

		logger.Entries.Should().ContainSingle();
		Activity.Current.Should().BeNull();
	}

	private sealed class RecordingLogger : ILogger
	{
		public LogLevel Minimum { get; set; } = LogLevel.Debug;
		public List<(LogLevel Level, string Milestone, long Elapsed)> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => logLevel >= Minimum;

		public void Log<TState>(
			LogLevel logLevel,
			EventId eventId,
			TState state,
			Exception? exception,
			Func<TState, Exception?, string> formatter
		)
		{
			var values = ((IEnumerable<KeyValuePair<string, object?>>)state!).ToDictionary(v => v.Key, v => v.Value);
			Entries.Add((logLevel, (string)values["Milestone"]!, (long)values["ElapsedMilliseconds"]!));
		}
	}
}
