using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

namespace BrowserPicker.Common;

public interface IBrowserPickerConfiguration : IApplicationSettings, INotifyPropertyChanged, ILongRunningProcess
{
	/// <summary>
	/// When true, only urls matching some <see cref="IApplicationSettings.Defaults"/> record will give the user a choice.
	/// This makes Browser Picker only seemingly apply for certain urls.
	/// </summary>
	public bool UseFallbackDefault { get; set; }

	/// <summary>
	/// The browser id of the fallback default browser when <see cref="UseFallbackDefault"/> is true and no <see cref="IApplicationSettings.Defaults"/> match the url.
	/// </summary>
	public string? DefaultBrowser { get; set; }

	/// <summary>
	/// When true, links that fall through to <see cref="DefaultBrowser"/> open in its private mode.
	/// Stored on the fallback rule, so it has no effect while there is no fallback browser.
	/// </summary>
	public bool DefaultBrowserPrivateMode { get; set; }

	/// <summary>
	/// Add a new browser to the list
	/// </summary>
	void AddBrowser(BrowserModel browser);

	/// <summary>
	/// Writes the current state of an existing browser to the registry.
	/// Use after editing a browser to ensure all properties (e.g. CommandArgs) are persisted.
	/// </summary>
	/// <param name="_">The browser that was edited; some backends persist the full settings document and ignore this reference.</param>
	void PersistBrowser(BrowserModel _);

	/// <summary>
	/// Scan the system for known browsers
	/// </summary>
	void FindBrowsers();

	/// <summary>
	/// Add a default setting rule to the configuration.
	/// </summary>
	/// <param name="matchType">Type of match.</param>
	/// <param name="pattern">The url fragment to match.</param>
	/// <param name="browser">The browser id or display name to use for this rule.</param>
	/// <param name="profile">Optional profile id to target within the browser.</param>
	/// <param name="sourceApp">Optional process name of the app that must have opened the link.</param>
	/// <param name="privateMode">When true, links matched by the rule open in the browser's private mode.</param>
	void AddDefault(
		MatchType matchType,
		string pattern,
		string browser,
		string? profile = null,
		string? sourceApp = null,
		bool privateMode = false
	);

	/// <summary>
	/// Add a schedule to the configuration. A number is added to its <see cref="RuleSchedule.Id"/> when another
	/// schedule already uses it.
	/// </summary>
	/// <param name="schedule">The schedule to add.</param>
	void AddSchedule(RuleSchedule schedule);

	/// <summary>
	/// Remove a schedule from the configuration and from the rules it controls.
	/// </summary>
	/// <param name="schedule">The schedule to remove.</param>
	void RemoveSchedule(RuleSchedule schedule);

	/// <summary>
	/// Exports all the configuration to a json file
	/// </summary>
	/// <param name="fileName">The full path of a json file</param>
	Task SaveAsync(string fileName);

	/// <summary>
	/// Imports all the configuration from a json file
	/// </summary>
	/// <param name="fileName">The full path of a json file</param>
	Task LoadAsync(string fileName);

	/// <summary>
	/// Logs from backup and restore
	/// </summary>
	public string BackupLog { get; }

	/// <summary>
	/// Sorter used to sort browsers
	/// </summary>
	IComparer<BrowserModel>? BrowserSorter { get; }
}
