namespace BrowserPicker.Common;

/// <summary>
/// The keys that, held as a link opens, show the picker instead of opening the link automatically.
/// </summary>
public enum ForcePickerKeys
{
	/// <summary>Alt on its own (the default).</summary>
	Alt,

	/// <summary>Ctrl and Shift together.</summary>
	CtrlShift,

	/// <summary>Ctrl and Alt together.</summary>
	CtrlAlt,

	/// <summary>Alt and Shift together.</summary>
	AltShift,

	/// <summary>Caps Lock is on, whatever other keys are held.</summary>
	CapsLock,

	/// <summary>Num Lock is on, whatever other keys are held.</summary>
	NumLock,

	/// <summary>Scroll Lock is on, whatever other keys are held.</summary>
	ScrollLock,
}
