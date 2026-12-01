using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace BrowserPicker.UI.Views;

/// <summary>
/// A small notification in the corner of the screen that names the browser a link opened in. It never takes the
/// focus from that browser, stays off the taskbar and Alt+Tab, and closes after a few seconds or when clicked.
/// </summary>
public partial class LaunchNotificationWindow
{
	private static readonly TimeSpan DisplayTime = TimeSpan.FromSeconds(3);

	/// <summary>Distance from the edges of the work area, in DIPs.</summary>
	private const double ScreenMargin = 12;

	public LaunchNotificationWindow()
	{
		InitializeComponent();
		SourceInitialized += (_, _) => KeepFromActivating();

		var timer = new DispatcherTimer { Interval = DisplayTime };
		timer.Tick += (_, _) => Close();
		Loaded += (_, _) => timer.Start();
		Closed += (_, _) => timer.Stop();
	}

	private void Window_SizeChanged(object sender, SizeChangedEventArgs e) =>
		WindowPlacement.PlaceAtBottomRight(this, e.NewSize, ScreenMargin);

	private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Close();

	/// <summary>
	/// <see cref="Window.ShowActivated"/> only covers showing the window; without WS_EX_NOACTIVATE a click on it would
	/// still take the focus from the browser. WS_EX_TOOLWINDOW keeps it out of Alt+Tab.
	/// </summary>
	private void KeepFromActivating()
	{
		var hwnd = new WindowInteropHelper(this).Handle;
		var style = GetWindowLong(hwnd, GWL_EXSTYLE);
		_ = SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
	}

	private const int GWL_EXSTYLE = -20;
	private const int WS_EX_TOOLWINDOW = 0x00000080;
	private const int WS_EX_NOACTIVATE = 0x08000000;

	[LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
	private static partial int GetWindowLong(IntPtr hwnd, int index);

	[LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
	private static partial int SetWindowLong(IntPtr hwnd, int index, int value);
}
