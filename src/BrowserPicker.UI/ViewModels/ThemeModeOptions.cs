using System.Collections.Generic;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

public sealed record ThemeModeOption(string Label, ThemeMode Mode)
{
	public override string ToString() => Label;
}

public static class ThemeModeOptions
{
	public static IReadOnlyList<ThemeModeOption> All { get; } =
	[
		new(Strings.Theme_System, ThemeMode.System),
		new(Strings.Theme_Light, ThemeMode.Light),
		new(Strings.Theme_Dark, ThemeMode.Dark),
	];
}
