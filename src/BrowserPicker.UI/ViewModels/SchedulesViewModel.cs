using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

/// <summary>
/// View model for the Schedules tab: the schedules, and the times and rules of the selected one.
/// </summary>
public sealed class SchedulesViewModel : ModelBase
{
	private readonly IBrowserPickerConfiguration settings;
	private readonly ObservableCollection<BrowserViewModel> browsers;
	private RuleSchedule? selected_schedule;
	private ScheduledRuleViewModel? selected_available_rule;

	/// <summary>
	/// Creates the view model for the schedules in the settings.
	/// </summary>
	/// <param name="settings">The settings that hold the schedules and the rules.</param>
	/// <param name="browsers">The browsers, to show which one a rule opens.</param>
	public SchedulesViewModel(IBrowserPickerConfiguration settings, ObservableCollection<BrowserViewModel> browsers)
	{
		this.settings = settings;
		this.browsers = browsers;
		AddSchedule = new DelegateCommand(AddSelectedPreset);
		RemoveSchedule = new DelegateCommand(RemoveSelectedSchedule);
		AddRule = new DelegateCommand(AddSelectedRule, () => SelectedAvailableRule != null);
		RemoveRule = new DelegateCommand<ScheduledRuleViewModel>(RemoveScheduledRule);
		settings.PropertyChanged += Settings_PropertyChanged;
		UpdateSchedules();
	}

	/// <summary>
	/// A schedule the user can start from.
	/// </summary>
	public sealed record Preset(string Label, string Id, DayOfWeek[] Days, TimeOnly From, TimeOnly To);

	/// <summary>
	/// The schedules offered next to the Add button. Equal times mean the whole day.
	/// </summary>
	public static IReadOnlyList<Preset> Presets { get; } =
	[
		new(
			Strings.Schedules_OfficeHours,
			"office-hours",
			[DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
			new TimeOnly(9, 0),
			new TimeOnly(17, 0)
		),
		new(
			Strings.Schedules_Weekend,
			"weekend",
			[DayOfWeek.Saturday, DayOfWeek.Sunday],
			TimeOnly.MinValue,
			TimeOnly.MinValue
		),
		new(Strings.Schedules_Night, "night", Enum.GetValues<DayOfWeek>(), new TimeOnly(22, 0), new TimeOnly(6, 0)),
		new(Strings.Schedules_Custom, "schedule", Enum.GetValues<DayOfWeek>(), TimeOnly.MinValue, TimeOnly.MinValue),
	];

	/// <summary>
	/// The preset the Add button adds.
	/// </summary>
	public Preset SelectedPreset { get; set; } = Presets[0];

	/// <summary>
	/// The configured schedules.
	/// </summary>
	public ObservableCollection<RuleSchedule> Schedules { get; } = [];

	/// <summary>
	/// The schedule shown next to the list, or null when there is none.
	/// </summary>
	public RuleSchedule? SelectedSchedule
	{
		get => selected_schedule;
		set
		{
			if (!SetProperty(ref selected_schedule, value))
			{
				return;
			}
			OnPropertyChanged(nameof(HasSelectedSchedule));
			OnPropertyChanged(nameof(Days));
			UpdateRules();
		}
	}

	/// <summary>
	/// True when <see cref="SelectedSchedule"/> is set.
	/// </summary>
	public bool HasSelectedSchedule => selected_schedule != null;

	/// <summary>
	/// The days of the week, for choosing the ones the selected schedule starts on.
	/// </summary>
	public IReadOnlyList<ScheduleDayViewModel> Days
	{
		get
		{
			if (selected_schedule == null)
			{
				return [];
			}
			var first = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
			return
			[
				.. Enumerable
					.Range(first, 7)
					.Select(day => new ScheduleDayViewModel(selected_schedule, (DayOfWeek)(day % 7))),
			];
		}
	}

	/// <summary>
	/// The rules the selected schedule controls.
	/// </summary>
	public ObservableCollection<ScheduledRuleViewModel> Rules { get; } = [];

	/// <summary>
	/// The rules that can still be added to the selected schedule.
	/// </summary>
	public ObservableCollection<ScheduledRuleViewModel> AvailableRules { get; } = [];

	/// <summary>
	/// The rule <see cref="AddRule"/> adds to the selected schedule.
	/// </summary>
	public ScheduledRuleViewModel? SelectedAvailableRule
	{
		get => selected_available_rule;
		set
		{
			if (SetProperty(ref selected_available_rule, value))
			{
				AddRule.RaiseCanExecuteChanged();
			}
		}
	}

	/// <summary>
	/// Adds a schedule based on <see cref="SelectedPreset"/> and selects it.
	/// </summary>
	public ICommand AddSchedule { get; }

	/// <summary>
	/// Removes the selected schedule. Its rules stay.
	/// </summary>
	public ICommand RemoveSchedule { get; }

	/// <summary>
	/// Lets the selected schedule control <see cref="SelectedAvailableRule"/>.
	/// </summary>
	public DelegateCommand AddRule { get; }

	/// <summary>
	/// Stops the selected schedule from controlling the rule given as the command parameter.
	/// </summary>
	public ICommand RemoveRule { get; }

	/// <summary>
	/// Lists the rules again. Call when the tab opens, because rules are edited on another tab.
	/// </summary>
	public void UpdateRules()
	{
		Rules.Clear();
		AvailableRules.Clear();
		if (selected_schedule != null)
		{
			foreach (var rule in settings.Defaults.Where(r => r is { Deleted: false, Type: not MatchType.Default }))
			{
				var browser = browsers.FirstOrDefault(b => b.Model.Id == rule.Browser || b.Model.Name == rule.Browser);
				var isScheduled = rule.Schedules?.ContainsKey(selected_schedule.Id) == true;
				(isScheduled ? Rules : AvailableRules).Add(
					new ScheduledRuleViewModel(selected_schedule, rule, browser)
				);
			}
		}
		SelectedAvailableRule = AvailableRules.FirstOrDefault();
	}

	private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(IApplicationSettings.Schedules):
				UpdateSchedules();
				break;

			case nameof(IApplicationSettings.Defaults):
				UpdateRules();
				break;
		}
	}

	private void UpdateSchedules()
	{
		var selectedId = selected_schedule?.Id;
		Schedules.Clear();
		foreach (var schedule in settings.Schedules)
		{
			Schedules.Add(schedule);
		}
		SelectedSchedule = Schedules.FirstOrDefault(s => s.Id == selectedId) ?? Schedules.FirstOrDefault();
	}

	private void AddSelectedPreset()
	{
		var schedule = new RuleSchedule
		{
			Id = SelectedPreset.Id,
			Name = SelectedPreset.Label,
			Days = SelectedPreset.Days,
			From = SelectedPreset.From,
			To = SelectedPreset.To,
		};
		settings.AddSchedule(schedule);
		SelectedSchedule = schedule;
	}

	private void RemoveSelectedSchedule()
	{
		if (selected_schedule != null)
		{
			settings.RemoveSchedule(selected_schedule);
		}
	}

	private void AddSelectedRule()
	{
		if (selected_schedule == null || SelectedAvailableRule is not { Rule: { } rule })
		{
			return;
		}
		// The opposite of what the rule does otherwise; the same would have no effect.
		rule.SetSchedule(selected_schedule.Id, !rule.Enabled);
		UpdateRules();
	}

	private void RemoveScheduledRule(ScheduledRuleViewModel? scheduled)
	{
		if (selected_schedule == null || scheduled == null)
		{
			return;
		}
		scheduled.Rule.SetSchedule(selected_schedule.Id, null);
		UpdateRules();
	}
}

/// <summary>
/// A day of the week that a schedule can start on.
/// </summary>
/// <param name="schedule">The schedule to change.</param>
/// <param name="day">The day.</param>
public sealed class ScheduleDayViewModel(RuleSchedule schedule, DayOfWeek day) : ModelBase
{
	/// <summary>
	/// The short name of the day.
	/// </summary>
	public string Label { get; } = CultureInfo.CurrentUICulture.DateTimeFormat.GetAbbreviatedDayName(day);

	/// <summary>
	/// Whether the schedule starts on this day.
	/// </summary>
	public bool IsSelected
	{
		get => schedule.Days.Contains(day);
		set
		{
			schedule.Days = value ? [.. schedule.Days, day] : [.. schedule.Days.Where(d => d != day)];
			OnPropertyChanged();
		}
	}
}

/// <summary>
/// A rule in the selected schedule, or one that can be added to it.
/// </summary>
/// <param name="schedule">The selected schedule.</param>
/// <param name="rule">The rule.</param>
/// <param name="browser">The browser the rule opens, if it is known.</param>
public sealed class ScheduledRuleViewModel(RuleSchedule schedule, DefaultSetting rule, BrowserViewModel? browser)
	: ModelBase
{
	/// <summary>
	/// The rule itself.
	/// </summary>
	public DefaultSetting Rule { get; } = rule;

	/// <summary>
	/// The browser the rule opens, if it is known.
	/// </summary>
	public BrowserViewModel? Browser { get; } = browser;

	/// <summary>
	/// The pattern and source app of the rule, short enough for a narrow list.
	/// </summary>
	public string Title { get; } =
		string.Join(" · ", new[] { rule.Pattern, rule.SourceApp }.Where(part => !string.IsNullOrWhiteSpace(part)));

	/// <summary>
	/// The match type, pattern and source app of the rule.
	/// </summary>
	public string Description { get; } = MatchTypeOptions.Describe(rule);

	/// <summary>
	/// Whether the rule is on during the scheduled time.
	/// </summary>
	public bool EnabledDuringSchedule
	{
		get => Rule.Schedules?.GetValueOrDefault(schedule.Id) == true;
		set
		{
			Rule.SetSchedule(schedule.Id, value);
			OnPropertyChanged();
		}
	}
}
