using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using BrowserPicker.Common.Framework;

namespace BrowserPicker.Common;

/// <summary>
/// Represents a per-URL default browser rule: when a URL matches the pattern, the associated browser is preferred.
/// </summary>
[JsonConverter(typeof(DefaultSettingJsonConverter))]
public sealed class DefaultSetting(
	MatchType initialType,
	string? initialPattern,
	string? initialBrowser,
	string? initialProfile = null,
	string? initialSourceApp = null
) : ModelBase, INotifyPropertyChanging
{
	private readonly Guid id = Guid.NewGuid();
	private MatchType type = initialType;
	private string? pattern = initialPattern;
	private string? browser = initialBrowser;
	private string? profile = initialProfile;
	private string? source_app = Common.SourceApp.Normalize(initialSourceApp);
	private bool enabled = true;
	private IReadOnlyDictionary<string, bool>? schedules;
	private bool private_mode;
	private RuleAction action;
	private string? arguments;
	private bool deleted;

	/// <summary>
	/// Parses a registry or encoded rule string into a <see cref="DefaultSetting"/>.
	/// </summary>
	/// <param name="rule">The rule string (e.g. hostname, or "|MatchType|pattern"). Use null for a new rule with no pattern.</param>
	/// <param name="browser">The browser id or display name to assign to the decoded rule.</param>
	/// <returns>A new <see cref="DefaultSetting"/>, or null if the format is unsupported.</returns>
	public static DefaultSetting? Decode(string? rule, string browser)
	{
		if (rule == null)
		{
			return new DefaultSetting(MatchType.Hostname, null, browser);
		}
		var config = rule.Split('|');
		return config.Length switch
		{
			// Default browser choice
			1 when rule == string.Empty => new DefaultSetting(MatchType.Default, string.Empty, browser),

			// Original hostname match type
			<= 1 => new DefaultSetting(MatchType.Hostname, rule, browser),

			// New configuration format using MatchType
			3 when Enum.TryParse<MatchType>(rule[1..rule.IndexOf('|', 1)], true, out var matchType) =>
				new DefaultSetting(matchType, config[2], browser),

			// Unsupported format, ignore
			_ => null,
		};
	}

	/// <summary>
	/// Gets or sets how the URL is matched: hostname suffix, prefix, regex, contains, file folder, or default (fallback).
	/// </summary>
	public MatchType Type
	{
		get => type;
		set
		{
			if (type == value)
			{
				return;
			}
			OnPropertyChanging(nameof(SettingKey));
			type = value;
			OnPropertyChanged();
			OnPropertyChanged(nameof(SettingKey));
		}
	}

	/// <summary>
	/// Registry key for this rule; derived from <see cref="Type"/> and <see cref="Pattern"/>.
	/// </summary>
	[JsonIgnore]
	public string? SettingKey => ToString();

	/// <summary>
	/// Registry value for this rule; the browser id or name stored for this default.
	/// </summary>
	[JsonIgnore]
	public string? SettingValue => Browser;

	/// <summary>
	/// When true, this rule is marked for removal (e.g. deleted in the UI).
	/// </summary>
	[JsonIgnore]
	public bool Deleted
	{
		get => deleted;
		set
		{
			deleted = value;
			OnPropertyChanged();
		}
	}

	/// <summary>
	/// False when the rule is turned off: it is kept in the settings but never matches a link.
	/// While one of its <see cref="Schedules"/> is active, that decides instead.
	/// </summary>
	public bool Enabled
	{
		get => enabled;
		set => SetProperty(ref enabled, value);
	}

	/// <summary>
	/// The schedules that control this rule, by <see cref="RuleSchedule.Id"/>: true when the rule is on while the
	/// schedule is active, false when it is off. Null when no schedule controls the rule.
	/// </summary>
	public IReadOnlyDictionary<string, bool>? Schedules
	{
		get => schedules;
		set => SetProperty(ref schedules, value is { Count: 0 } ? null : value);
	}

	/// <summary>
	/// Lets a schedule control this rule, or stops it from doing so.
	/// </summary>
	/// <param name="scheduleId">The <see cref="RuleSchedule.Id"/> of the schedule.</param>
	/// <param name="enabledDuring">Whether the rule is on while the schedule is active; null to remove the schedule.</param>
	public void SetSchedule(string scheduleId, bool? enabledDuring)
	{
		var updated = schedules?.ToDictionary() ?? [];
		if (enabledDuring is { } value)
		{
			updated[scheduleId] = value;
		}
		else
		{
			updated.Remove(scheduleId);
		}
		Schedules = updated;
	}

	/// <summary>
	/// The active schedule that decides whether the rule is on, or null when <see cref="Enabled"/> decides.
	/// When active schedules disagree, one that turns the rule off wins.
	/// </summary>
	/// <param name="activeSchedules">The schedules that are active now; see <see cref="RuleSchedule.ActiveAt"/>.</param>
	public RuleSchedule? GetDecidingSchedule(IReadOnlyList<RuleSchedule>? activeSchedules)
	{
		if (schedules == null || activeSchedules == null)
		{
			return null;
		}

		RuleSchedule? turnsOn = null;
		foreach (var schedule in activeSchedules)
		{
			if (!schedules.TryGetValue(schedule.Id, out var enabledDuring))
			{
				continue;
			}
			if (!enabledDuring)
			{
				return schedule;
			}
			turnsOn ??= schedule;
		}
		return turnsOn;
	}

	/// <summary>
	/// Whether the rule is on: what the deciding schedule says, or <see cref="Enabled"/> when there is none.
	/// </summary>
	/// <param name="activeSchedules">The schedules that are active now; see <see cref="RuleSchedule.ActiveAt"/>.</param>
	public bool IsEnabled(IReadOnlyList<RuleSchedule>? activeSchedules) =>
		GetDecidingSchedule(activeSchedules) is { } schedule ? schedules![schedule.Id] : enabled;

	/// <summary>
	/// The URL fragment or pattern to match, depending on <see cref="Type"/>. Empty for <see cref="MatchType.Default"/>.
	/// </summary>
	public string? Pattern
	{
		get => pattern;
		set
		{
			if (pattern == value)
			{
				return;
			}
			// Trigger deletion of old registry key
			OnPropertyChanging(nameof(SettingKey));
			pattern = value;
			OnPropertyChanged();
			OnPropertyChanged(nameof(IsValid));
			OnPropertyChanged(nameof(SettingKey));
		}
	}

	/// <summary>
	/// Gets or sets the browser id (or display name for backward compatibility) for this default rule.
	/// Used to identify which browser to launch when the URL matches.
	/// </summary>
	public string? Browser
	{
		get => browser;
		set
		{
			if (SetProperty(ref browser, value))
			{
				OnPropertyChanged(nameof(SettingValue));
			}
		}
	}

	/// <summary>
	/// Optional profile id to use when launching the browser for this rule.
	/// Null means use the browser's default/preferred profile.
	/// </summary>
	public string? Profile
	{
		get => profile;
		set => SetProperty(ref profile, string.IsNullOrEmpty(value) ? null : value);
	}

	/// <summary>
	/// When true, links matched by this rule open in the browser's private mode.
	/// Browsers without private mode arguments open normally; see <see cref="LaunchesPrivate"/>.
	/// </summary>
	public bool PrivateMode
	{
		get => private_mode;
		set => SetProperty(ref private_mode, value);
	}

	/// <summary>
	/// What the rule does with a link it matches. <see cref="RuleAction.Open"/> opens it in <see cref="Browser"/>;
	/// the other actions ignore the browser and profile.
	/// </summary>
	public RuleAction Action
	{
		get => action;
		set => SetProperty(ref action, value);
	}

	/// <summary>
	/// Optional extra command-line arguments for the browser, added right before the URL, for example
	/// <c>--new-window</c>. An argument ending with <c>=</c>, such as <c>--app=</c>, is joined to the URL.
	/// Null when there are none.
	/// </summary>
	public string? Arguments
	{
		get => arguments;
		set => SetProperty(ref arguments, string.IsNullOrWhiteSpace(value) ? null : value.Trim());
	}

	/// <summary>
	/// Decides whether an automatic launch uses private mode: the rule must ask for it, and the browser must
	/// have private mode arguments. Otherwise the browser opens normally.
	/// </summary>
	/// <param name="privateMode">The <see cref="PrivateMode"/> of the rule that chose the browser.</param>
	/// <param name="browser">The browser that will be launched.</param>
	/// <returns>True when the browser should be launched with its private mode arguments.</returns>
	public static bool LaunchesPrivate(bool privateMode, BrowserModel browser) =>
		privateMode && !string.IsNullOrWhiteSpace(browser.PrivacyArgs);

	/// <summary>
	/// Optional process name of the app that must have opened the link, for example <c>ms-teams</c>.
	/// Null means the rule applies whichever app opened the link. Combined with the URL pattern; when set,
	/// the pattern may be left empty to match every URL from that app.
	/// </summary>
	public string? SourceApp
	{
		get => source_app;
		set
		{
			if (SetProperty(ref source_app, Common.SourceApp.Normalize(value)))
			{
				OnPropertyChanged(nameof(IsValid));
			}
		}
	}

	/// <summary>
	/// True when the rule has a source app condition.
	/// </summary>
	[JsonIgnore]
	public bool HasSourceApp => source_app != null;

	/// <summary>
	/// True when the rule has a valid pattern, is a default (fallback) rule with empty pattern,
	/// or has a source app condition (the pattern may then be empty).
	/// </summary>
	[JsonIgnore]
	public bool IsValid =>
		!string.IsNullOrWhiteSpace(pattern) || pattern == string.Empty && Type == MatchType.Default || HasSourceApp;

	/// <summary>
	/// Command that marks this rule as deleted.
	/// </summary>
	[JsonIgnore]
	public DelegateCommand Remove =>
		new(() =>
		{
			Deleted = true;
		});

	/// <summary>
	/// Returns the length of the match when this rule is applied to the given URL; 0 if no match.
	/// Longer matches take precedence when choosing a default browser.
	/// </summary>
	/// <param name="url">The URL to match.</param>
	/// <param name="sourceApp">
	/// Process name of the app that opened the link, normalised once by <see cref="Common.SourceApp.Normalize"/>,
	/// or null when it is unknown. A rule with a <see cref="SourceApp"/> condition never matches an unknown source app.
	/// The rule's own source app is normalised when it is set, so neither side is normalised again here.
	/// </param>
	/// <param name="activeSchedules">
	/// The schedules that are active now, from <see cref="RuleSchedule.ActiveAt"/>; null to ignore schedules.
	/// </param>
	/// <returns>
	/// Match length, or 0 if the rule does not match or is off (see <see cref="IsEnabled"/>).
	/// A source app rule with an empty pattern returns 1.
	/// </returns>
	public int MatchLength(Uri url, string? sourceApp = null, IReadOnlyList<RuleSchedule>? activeSchedules = null) =>
		IsEnabled(activeSchedules) ? MatchLengthIfEnabled(url, sourceApp) : 0;

	/// <summary>
	/// Sorts matching rules by which one a link follows: rules with a source app come first, because they are more
	/// specific to the link, then the longest match. Use a stable sort, so that equal matches keep the order of the rules.
	/// </summary>
	public static IComparer<(DefaultSetting Rule, int MatchLength)> BestMatchFirst { get; } =
		Comparer<(DefaultSetting Rule, int MatchLength)>.Create(CompareMatches);

	private static int CompareMatches(
		(DefaultSetting Rule, int MatchLength) x,
		(DefaultSetting Rule, int MatchLength) y
	)
	{
		var bySourceApp = y.Rule.HasSourceApp.CompareTo(x.Rule.HasSourceApp);
		return bySourceApp != 0 ? bySourceApp : y.MatchLength.CompareTo(x.MatchLength);
	}

	/// <summary>
	/// Finds the disabled rule that fits a link best, so the user can be told why it doesn't apply.
	/// A rule turned off by a schedule counts as disabled; one turned on by a schedule doesn't.
	/// </summary>
	/// <param name="rules">The configured rules.</param>
	/// <param name="url">The URL to match.</param>
	/// <param name="sourceApp">Normalised process name of the app that opened the link, or null when it is unknown.</param>
	/// <param name="activeSchedules">The schedules that are active now; null to ignore schedules.</param>
	/// <returns>
	/// The disabled rule that would come first if all disabled rules were enabled, by <see cref="BestMatchFirst"/>.
	/// Null when no disabled rule matches.
	/// </returns>
	public static DefaultSetting? FindDisabledMatch(
		IEnumerable<DefaultSetting> rules,
		Uri url,
		string? sourceApp,
		IReadOnlyList<RuleSchedule>? activeSchedules = null
	) => FindMatch(rules, url, sourceApp, activeSchedules, enabled: false);

	/// <summary>
	/// Finds the rule that a link follows, so the user can be told when a schedule turned it on.
	/// </summary>
	/// <param name="rules">The configured rules.</param>
	/// <param name="url">The URL to match.</param>
	/// <param name="sourceApp">Normalised process name of the app that opened the link, or null when it is unknown.</param>
	/// <param name="activeSchedules">The schedules that are active now; null to ignore schedules.</param>
	/// <returns>The enabled rule that comes first, or null when no enabled rule matches.</returns>
	public static DefaultSetting? FindEnabledMatch(
		IEnumerable<DefaultSetting> rules,
		Uri url,
		string? sourceApp,
		IReadOnlyList<RuleSchedule>? activeSchedules
	) => FindMatch(rules, url, sourceApp, activeSchedules, enabled: true);

	private static DefaultSetting? FindMatch(
		IEnumerable<DefaultSetting> rules,
		Uri url,
		string? sourceApp,
		IReadOnlyList<RuleSchedule>? activeSchedules,
		bool enabled
	) =>
		rules
			.Where(rule => !rule.Deleted && rule.IsEnabled(activeSchedules) == enabled)
			.Select(rule => (Rule: rule, MatchLength: rule.MatchLengthIfEnabled(url, sourceApp)))
			.Where(match => match.MatchLength > 0)
			.Order(BestMatchFirst)
			.Select(match => match.Rule)
			.FirstOrDefault();

	private int MatchLengthIfEnabled(Uri url, string? sourceApp)
	{
		if (!IsValid)
		{
			return 0;
		}
		if (HasSourceApp)
		{
			if (sourceApp == null || !string.Equals(source_app, sourceApp, StringComparison.OrdinalIgnoreCase))
			{
				return 0;
			}
			if (string.IsNullOrWhiteSpace(pattern))
			{
				return 1;
			}
		}
		return Type switch
		{
			MatchType.Default => 1,
			MatchType.Hostname when pattern is not null && !url.IsFile => HostnameMatches(url.Host, pattern)
				? pattern.Length
				: 0,
			MatchType.Prefix when pattern is not null => url.OriginalString.StartsWith(pattern) ? pattern.Length : 0,
			MatchType.Regex when pattern is not null => Regex.Match(url.OriginalString, pattern).Length,
			MatchType.Contains when pattern is not null => url.OriginalString.Contains(pattern) ? pattern.Length : 0,
			MatchType.Folder when pattern is not null => FileFolder.MatchLength(url, pattern),
			_ => 0,
		};
	}

	/// <summary>
	/// True when <paramref name="pattern"/> is the whole host or a dot-separated end of it, ignoring case.
	/// A pattern starting with a dot matches only subdomains.
	/// </summary>
	private static bool HostnameMatches(string host, string pattern)
	{
		if (!host.EndsWith(pattern, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return host.Length == pattern.Length || pattern[0] == '.' || host[^(pattern.Length + 1)] == '.';
	}

	/// <inheritdoc />
	public override string? ToString() =>
		Type switch
		{
			MatchType.Hostname => pattern,
			MatchType.Default => string.Empty,
			_ => $"|{Type}|{pattern}",
		};

	/// <inheritdoc />
	public override int GetHashCode() => Type.GetHashCode() ^ id.GetHashCode();

	private void OnPropertyChanging([CallerMemberName] string? propertyName = null)
	{
		PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
	}

	/// <summary>
	/// Raised before a property value changes.
	/// </summary>
	public event PropertyChangingEventHandler? PropertyChanging;
}
