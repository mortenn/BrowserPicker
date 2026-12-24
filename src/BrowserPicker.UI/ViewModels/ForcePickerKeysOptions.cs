using System.Collections.Generic;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

public sealed record ForcePickerKeysOption(string Label, ForcePickerKeys Keys);

public static class ForcePickerKeysOptions
{
	public static IReadOnlyList<ForcePickerKeysOption> All { get; } =
	[
		new(Strings.ForcePickerKeys_Alt, ForcePickerKeys.Alt),
		new(Strings.ForcePickerKeys_CtrlShift, ForcePickerKeys.CtrlShift),
		new(Strings.ForcePickerKeys_CtrlAlt, ForcePickerKeys.CtrlAlt),
		new(Strings.ForcePickerKeys_AltShift, ForcePickerKeys.AltShift),
		new(Strings.ForcePickerKeys_CapsLock, ForcePickerKeys.CapsLock),
		new(Strings.ForcePickerKeys_NumLock, ForcePickerKeys.NumLock),
		new(Strings.ForcePickerKeys_ScrollLock, ForcePickerKeys.ScrollLock),
	];
}
