using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using BrowserPicker.Common.Framework;

namespace BrowserPicker.Common;

/// <summary>
/// A weekly schedule that turns rules on or off. Which rules it controls, and whether they are on or off during the
/// scheduled time, is stored on the rules in <see cref="DefaultSetting.Schedules"/>.
/// </summary>
public sealed class RuleSchedule : ModelBase
{
	private string name = string.Empty;
	private DayOfWeek[] days = [];
	private TimeOnly from;
	private TimeOnly to;

	/// <summary>
	/// Identifies the schedule on the rules it controls. It stays the same when the schedule is renamed.
	/// </summary>
	public string Id { get; set; } = string.Empty;

	/// <summary>
	/// The name shown to the user. Blank names are ignored.
	/// </summary>
	public string Name
	{
		get => name;
		set
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				SetProperty(ref name, value.Trim());
			}
		}
	}

	/// <summary>
	/// The days the schedule starts on. A schedule that ends the next day still belongs to the day it starts on.
	/// A schedule without days is never active.
	/// </summary>
	public DayOfWeek[] Days
	{
		get => days;
		set => SetProperty(ref days, [.. (value ?? []).Distinct().Order()]);
	}

	/// <summary>
	/// The local time the schedule starts at.
	/// </summary>
	public TimeOnly From
	{
		get => from;
		set
		{
			if (SetProperty(ref from, value))
			{
				OnPropertyChanged(nameof(EndsNextDay));
			}
		}
	}

	/// <summary>
	/// The local time the schedule ends at; it is no longer active at this time.
	/// </summary>
	public TimeOnly To
	{
		get => to;
		set
		{
			if (SetProperty(ref to, value))
			{
				OnPropertyChanged(nameof(EndsNextDay));
			}
		}
	}

	/// <summary>
	/// True when <see cref="To"/> is not later than <see cref="From"/>, so the schedule runs past midnight.
	/// Equal times make it last 24 hours.
	/// </summary>
	[JsonIgnore]
	public bool EndsNextDay => to <= from;

	/// <summary>
	/// Whether the schedule is active when the clock on the wall shows <paramref name="now"/>. Only the clock counts,
	/// so an hour skipped when daylight saving time starts never comes, and an hour repeated when it ends counts twice.
	/// </summary>
	/// <param name="now">The local date and time.</param>
	public bool IsActive(DateTime now)
	{
		var time = TimeOnly.FromDateTime(now);
		var startsToday = days.Contains(now.DayOfWeek) && time >= from;
		return EndsNextDay
			? startsToday || days.Contains(now.AddDays(-1).DayOfWeek) && time < to
			: startsToday && time < to;
	}

	/// <summary>
	/// The schedules that are active at <paramref name="now"/>. Get them once per link, so every rule is judged at the
	/// same moment.
	/// </summary>
	/// <param name="schedules">The configured schedules.</param>
	/// <param name="now">The local date and time.</param>
	public static IReadOnlyList<RuleSchedule> ActiveAt(IEnumerable<RuleSchedule> schedules, DateTime now) =>
		[.. schedules.Where(schedule => schedule.IsActive(now))];
}
