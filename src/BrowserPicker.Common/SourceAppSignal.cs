namespace BrowserPicker.Common;

/// <summary>
/// What identified the app that opened a link.
/// </summary>
public enum SourceAppSignal
{
	/// <summary>Nothing did; the source app is unknown.</summary>
	None,

	/// <summary>The app owned the foreground window when Browser Picker started.</summary>
	ForegroundWindow,

	/// <summary>The app started Browser Picker itself.</summary>
	ParentProcess,
}
