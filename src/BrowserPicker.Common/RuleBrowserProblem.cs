namespace BrowserPicker.Common;

/// <summary>
/// Why the browser of the matching rule, or the fallback browser, was not used.
/// </summary>
public enum RuleBrowserProblem
{
	/// <summary>It was used, or there was none to use.</summary>
	None,

	/// <summary>It is not in the browser list, or was removed from it.</summary>
	NotListed,

	/// <summary>It is disabled in the browser list.</summary>
	Disabled,

	/// <summary>It is not running, and <see cref="IApplicationSettings.AlwaysUseDefaults"/> is off.</summary>
	NotRunning,
}
