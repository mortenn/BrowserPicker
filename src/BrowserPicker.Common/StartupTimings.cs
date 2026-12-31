using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Common;

/// <summary>
/// The steps from opening a link to the end of the process, in the order they usually happen.
/// </summary>
public enum StartupMilestone
{
	/// <summary>The settings are read and applied.</summary>
	SettingsLoaded,

	/// <summary>The installed browsers and their profiles are found.</summary>
	BrowsersDiscovered,

	/// <summary>The user chooses the browser.</summary>
	DecidedToShowPicker,

	/// <summary>The link opens without asking.</summary>
	DecidedToLaunchBrowser,

	/// <summary>A rule says to do nothing with the link.</summary>
	DecidedToIgnoreLink,

	/// <summary>The picker has drawn its content for the first time.</summary>
	PickerRendered,

	/// <summary>Windows has started the browser's process.</summary>
	BrowserStarted,

	/// <summary>Browser Picker is about to close.</summary>
	ExitRequested,
}

/// <summary>
/// Records how long after the start of the process each <see cref="StartupMilestone"/> was reached.
/// </summary>
/// <remarks>
/// Each milestone is an <see cref="Activity"/> that runs from the start of the process until the milestone, so any
/// <see cref="ActivityListener"/> can collect them; here one writes them to the log. They end as soon as they start:
/// an activity left running would make HttpClient add a traceparent header to the requests that look up links.
/// </remarks>
public sealed class StartupTimings
{
	/// <summary>Name of the <see cref="ActivitySource"/> the milestones are recorded with.</summary>
	public const string SourceName = "BrowserPicker.Startup";

	private readonly ActivitySource source = new(SourceName);

	// The start of the process is only known as a time of day. Later times are measured from here with Stopwatch, so
	// setting the computer's clock while the picker is open does not change them.
	private readonly Lazy<(DateTime ProcessStart, DateTime Now, long Timestamp)> clock;
	private int recorded;

	/// <summary>
	/// Writes the milestones to <paramref name="logger"/> if it accepts Debug entries now. Turning on Debug logging
	/// later has no effect, because the milestones reached by then would be missing.
	/// </summary>
	/// <param name="logger">Receives one line for each milestone.</param>
	/// <param name="getProcessStart">Returns when the process started, in UTC; null asks Windows.</param>
	public StartupTimings(ILogger logger, Func<DateTime>? getProcessStart = null)
	{
		clock = new(() => ((getProcessStart ?? GetProcessStart)(), DateTime.UtcNow, Stopwatch.GetTimestamp()));
		if (!logger.IsEnabled(LogLevel.Debug))
		{
			return;
		}
		ActivitySource.AddActivityListener(
			new ActivityListener
			{
				ShouldListenTo = candidate => candidate == source,
				Sample = (ref _) => ActivitySamplingResult.AllData,
				ActivityStopped = activity =>
					logger.LogStartupMilestone(activity.OperationName, (long)activity.Duration.TotalMilliseconds),
			}
		);
	}

	/// <summary>
	/// Records that a milestone was reached. Only the first time counts, and nothing is measured without a listener.
	/// </summary>
	public void Mark(StartupMilestone milestone)
	{
		var flag = 1 << (int)milestone;
		if (!source.HasListeners() || (Interlocked.Or(ref recorded, flag) & flag) != 0)
		{
			return;
		}
		var (processStart, now, timestamp) = clock.Value;
		using var activity = source.StartActivity(
			ActivityKind.Internal,
			startTime: processStart,
			name: milestone.ToString()
		);
		activity?.SetEndTime(now + Stopwatch.GetElapsedTime(timestamp));
	}

	/// <summary>
	/// Ignores every later milestone, for a process that opens the settings instead of handling a link.
	/// </summary>
	public void Stop() => Interlocked.Exchange(ref recorded, -1);

	private static DateTime GetProcessStart()
	{
		using var process = Process.GetCurrentProcess();
		return process.StartTime.ToUniversalTime();
	}
}
