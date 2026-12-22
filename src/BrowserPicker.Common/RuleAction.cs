namespace BrowserPicker.Common;

/// <summary>
/// What a rule does with a link it matches.
/// </summary>
public enum RuleAction
{
	/// <summary>Open the link in the rule's browser (the default).</summary>
	Open,

	/// <summary>Show the picker, even when the fallback browser or the only running browser would open the link.</summary>
	ShowPicker,

	/// <summary>Ignore the link: no browser opens and the picker is not shown.</summary>
	DoNothing,
}
