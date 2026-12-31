using System;
using System.Windows;
using System.Windows.Input;
using BrowserPicker.Windows;

namespace BrowserPicker.UI.Views;

/// <summary>
/// The settings window. The picker opens it from "Configure browser list" and "Feedback", and it is the
/// only window when BrowserPicker starts without a URL.
/// </summary>
public partial class ConfigurationWindow
{
	/// <summary>Height at which the Feedback tab has room for the log below its other options.</summary>
	private const double HeightWithLog = 800;

	/// <summary>False when the window opened at a size the user didn't choose, which should not be remembered.</summary>
	private readonly bool remember_size;

	/// <summary>Opens at the size it had last time.</summary>
	/// <param name="roomForLog">
	/// Open tall enough to show the log on the Feedback tab, which the default size has no room for.
	/// </param>
	public ConfigurationWindow(bool roomForLog = false)
	{
		InitializeComponent();
		remember_size = !roomForLog;
		if (App.Settings is not { } settings)
			return;
		if (settings.ConfigWindowWidth > 0)
			Width = Math.Max(MinWidth, settings.ConfigWindowWidth);
		if (settings.ConfigWindowHeight > 0)
			Height = Math.Max(MinHeight, settings.ConfigWindowHeight);
		if (roomForLog)
			Height = Math.Max(Height, Math.Min(HeightWithLog, SystemParameters.WorkArea.Height));
	}

	/// <summary>
	/// Reload the settings file while this window is open, so a hand edit shows up here and is not
	/// overwritten by the next change made in the window.
	/// </summary>
	private void Window_Loaded(object sender, RoutedEventArgs e)
	{
		if (App.Settings is JsonAppSettings settings)
			settings.StartWatchingFile();
	}

	private void Window_Closed(object? sender, EventArgs e)
	{
		if (App.Settings is JsonAppSettings settings)
			settings.StopWatchingFile();
	}

	private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		// Remember the size for next time, but not a maximized or minimized one.
		if (!remember_size || WindowState != WindowState.Normal || App.Settings is not { } settings)
			return;
		settings.ConfigWindowWidth = Math.Max(MinWidth, e.NewSize.Width);
		settings.ConfigWindowHeight = Math.Max(MinHeight, e.NewSize.Height);
	}

	private void Window_PreviewKeyUp(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Escape)
			return;
		e.Handled = true;
		Close();
	}
}
