using System;
using System.ComponentModel;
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
	private bool private_mode;
	private RuleAction action;
	private string? arguments;
	private bool deleted;
	private RuleRegex? regex;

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
			OnPropertyChanged(nameof(PatternError));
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
			regex = null;
			OnPropertyChanged();
			OnPropertyChanged(nameof(PatternError));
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
	/// Why the pattern of a <see cref="MatchType.Regex"/> rule is invalid, or null when nothing is wrong with it.
	/// A rule with an invalid pattern never matches.
	/// </summary>
	[JsonIgnore]
	public string? PatternError =>
		Type == MatchType.Regex && !string.IsNullOrWhiteSpace(pattern) ? GetRegex(pattern).Error : null;

	/// <summary>
	/// Checks a pattern for a new <see cref="MatchType.Regex"/> rule.
	/// </summary>
	/// <param name="pattern">The pattern to check.</param>
	/// <returns>Why the pattern is invalid, or null when it is valid.</returns>
	public static string? GetRegexError(string pattern) => new RuleRegex(pattern).Error;

	/// <summary>
	/// Returns why the rule's regular expression was skipped while matching, because it is invalid or too slow.
	/// Each problem is returned once, so that it is logged once.
	/// </summary>
	public string? TakeRegexProblem() => regex?.TakeProblem();

	private RuleRegex GetRegex(string value) => regex ??= new RuleRegex(value);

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
	/// <returns>Match length, or 0 if the rule does not match. A source app rule with an empty pattern returns 1.</returns>
	public int MatchLength(Uri url, string? sourceApp = null)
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
			MatchType.Regex when pattern is not null => GetRegex(pattern).MatchLength(url.OriginalString),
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

	/// <summary>
	/// The regular expression of a <see cref="MatchType.Regex"/> rule. The pattern is parsed once, and neither an invalid
	/// nor a slow one can stop links from opening: both count as no match.
	/// </summary>
	private sealed class RuleRegex
	{
		internal static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

		private readonly Regex? regex;
		private string? timed_out_url;
		private string? unreported_problem;

		internal RuleRegex(string pattern)
		{
			try
			{
				regex = new Regex(pattern, RegexOptions.None, MatchTimeout);
			}
			catch (ArgumentException e)
			{
				Error = e.Message;
				unreported_problem = e.Message;
			}
		}

		/// <summary>
		/// Why the pattern is invalid, or null when it is valid.
		/// </summary>
		internal string? Error { get; }

		/// <summary>
		/// Returns the length of the first match in the URL; 0 when there is none, the pattern is invalid or matching
		/// takes longer than <see cref="MatchTimeout"/>.
		/// </summary>
		internal int MatchLength(string url)
		{
			// Rules are checked several times for one link, and it should only wait for a slow pattern once.
			if (regex == null || url == timed_out_url)
			{
				return 0;
			}

			try
			{
				return regex.Match(url).Length;
			}
			catch (RegexMatchTimeoutException)
			{
				if (timed_out_url == null)
				{
					unreported_problem = $"matching took longer than {MatchTimeout.TotalMilliseconds} ms";
				}
				timed_out_url = url;
				return 0;
			}
		}

		/// <summary>
		/// Returns why the pattern was skipped the first time it is called after a problem, then null, so that it is
		/// logged once.
		/// </summary>
		internal string? TakeProblem()
		{
			var problem = unreported_problem;
			unreported_problem = null;
			return problem;
		}
	}
}
