namespace BrowserPicker.Common;

/// <summary>
/// Why Browser Picker opened a link in a browser without showing the picker, or why it didn't.
/// </summary>
public enum AutomaticLaunchReason
{
	/// <summary>Nothing was decided.</summary>
	None,

	/// <summary>A rule on the Defaults tab matched the URL.</summary>
	Rule,

	/// <summary>No rule matched, and the fallback browser from Behaviour was used.</summary>
	Fallback,

	/// <summary>No rule or fallback browser could be used, and exactly one enabled browser was running.</summary>
	OnlyRunningBrowser,

	/// <summary>A rule matched the URL and is set to do nothing, so the link is ignored.</summary>
	DoNothing,

	/// <summary>The picker is shown because <see cref="IApplicationSettings.AlwaysPrompt"/> is on.</summary>
	AlwaysPrompt,

	/// <summary>The picker is shown because rules tie and <see cref="IApplicationSettings.AskOnRuleTie"/> is on.</summary>
	RulesTie,

	/// <summary>A rule matched the URL and is set to show the picker.</summary>
	RuleShowsPicker,

	/// <summary>
	/// The picker is shown because no rule or fallback gave an enabled browser and
	/// <see cref="IApplicationSettings.AlwaysAskWithoutDefault"/> is on.
	/// </summary>
	AskWithoutDefault,

	/// <summary>The picker is shown because no enabled browser was running.</summary>
	NoBrowserRunning,

	/// <summary>The picker is shown because several enabled browsers were running.</summary>
	SeveralBrowsersRunning,
}
