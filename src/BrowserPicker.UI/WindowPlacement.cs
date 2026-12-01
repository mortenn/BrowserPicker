using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BrowserPicker.UI;

/// <summary>
/// Places windows on the right monitor in multi-monitor setups.
/// WPF's <see cref="SystemParameters.PrimaryScreenWidth"/> only describes the primary monitor, and
/// <see cref="WindowStartupLocation.CenterScreen"/> uses the monitor under the mouse, so mixing them
/// shows the window on one monitor and then moves it to another.
/// </summary>
internal static partial class WindowPlacement
{
	/// <summary>Windows that have been rendered at least once; later re-centering follows the window's own monitor.</summary>
	private static readonly ConditionalWeakTable<Window, object> rendered_windows = new();

	/// <summary>
	/// Positions <paramref name="window"/> on its target monitor before it is first shown, so it never
	/// appears on one monitor and then jumps to another. Call from the constructor, after InitializeComponent.
	/// </summary>
	public static void Attach(Window window)
	{
		window.WindowStartupLocation = WindowStartupLocation.Manual;
		window.SourceInitialized += (_, _) => Center(window, EstimateSize(window));
		window.ContentRendered += (_, _) => rendered_windows.AddOrUpdate(window, rendered_windows);
	}

	/// <summary>
	/// Centers <paramref name="window"/> within the work area of its target monitor. The target is the
	/// primary monitor when <see cref="Common.IApplicationSettings.CenterOnPrimaryMonitor"/> is set. Otherwise
	/// it is the monitor the window is on once shown, or the monitor under the mouse cursor before that.
	/// </summary>
	public static void Center(Window window, Size size)
	{
		var hwnd = new WindowInteropHelper(window).Handle;
		var monitor = IntPtr.Zero;
		if (App.Settings?.CenterOnPrimaryMonitor == true)
			monitor = MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);
		else if (hwnd != IntPtr.Zero && rendered_windows.TryGetValue(window, out _))
			monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
		if (monitor == IntPtr.Zero && GetCursorPos(out var cursor))
			monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);

		if (GetWorkArea(window, monitor) is not { } area)
		{
			CenterOnPrimary(window, size);
			return;
		}

		window.Left = area.Left + Math.Max(0, (area.Width - size.Width) / 2);
		window.Top = area.Top + Math.Max(0, (area.Height - size.Height) / 2);
	}

	/// <summary>
	/// Places <paramref name="window"/> in the bottom-right corner of the work area of the monitor under the mouse
	/// cursor, <paramref name="margin"/> away from its edges, where Windows shows its own notifications.
	/// </summary>
	public static void PlaceAtBottomRight(Window window, Size size, double margin)
	{
		var monitor = GetCursorPos(out var cursor) ? MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST) : IntPtr.Zero;
		var area = GetWorkArea(window, monitor) ?? SystemParameters.WorkArea;
		window.Left = area.Right - size.Width - margin;
		window.Top = area.Bottom - size.Height - margin;
	}

	/// <summary>
	/// The work area of <paramref name="monitor"/> in the DIP coordinates WPF uses for Left/Top, or null when it is
	/// not known.
	/// </summary>
	private static Rect? GetWorkArea(Window window, IntPtr monitor)
	{
		var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
		if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
			return null;

		// Work area is in physical pixels; convert to the DIP coordinate space WPF uses for Left/Top.
		var hwnd = new WindowInteropHelper(window).Handle;
		var source = hwnd != IntPtr.Zero ? HwndSource.FromHwnd(hwnd) : null;
		var fromDevice = source?.CompositionTarget?.TransformFromDevice;
		var scaleX = fromDevice?.M11 ?? 96.0 / GetSystemDpi();
		var scaleY = fromDevice?.M22 ?? scaleX;

		var work = info.rcWork;
		return new Rect(
			work.Left * scaleX,
			work.Top * scaleY,
			(work.Right - work.Left) * scaleX,
			(work.Bottom - work.Top) * scaleY
		);
	}

	private static Size EstimateSize(Window window)
	{
		if (!double.IsNaN(window.Width) && !double.IsNaN(window.Height))
			return new Size(window.Width, window.Height);
		window.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		var desired = window.DesiredSize;
		return new Size(
			double.IsNaN(window.Width) ? desired.Width : window.Width,
			double.IsNaN(window.Height) ? desired.Height : window.Height
		);
	}

	private static void CenterOnPrimary(Window window, Size size)
	{
		var area = SystemParameters.WorkArea;
		window.Left = area.Left + Math.Max(0, (area.Width - size.Width) / 2);
		window.Top = area.Top + Math.Max(0, (area.Height - size.Height) / 2);
	}

	private static double GetSystemDpi()
	{
		var dpi = GetDpiForSystem();
		return dpi > 0 ? dpi : 96.0;
	}

	private const uint MONITOR_DEFAULTTOPRIMARY = 1;
	private const uint MONITOR_DEFAULTTONEAREST = 2;

	[StructLayout(LayoutKind.Sequential)]
	private struct POINT
	{
		public int X;
		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct RECT
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MONITORINFO
	{
		public int cbSize;
		public RECT rcMonitor;
		public RECT rcWork;
		public uint dwFlags;
	}

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool GetCursorPos(out POINT point);

	[LibraryImport("user32.dll")]
	private static partial IntPtr MonitorFromPoint(POINT point, uint flags);

	[LibraryImport("user32.dll")]
	private static partial IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

	[LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

	[LibraryImport("user32.dll")]
	private static partial uint GetDpiForSystem();
}
