using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace BrowserPicker.UI;

/// <summary>
/// A native Windows notification that says where a link opened. It goes through the shell's notification area API,
/// which needs no app registration, so it also works for the portable version. Windows decides how it looks and how
/// long it stays, and it never takes the focus. An icon is in the notification area for as long as it is up.
/// </summary>
internal sealed unsafe partial class LaunchNotification : IDisposable
{
	/// <summary>
	/// Extra time on top of the display time set in Windows before giving up on hearing from the shell. It sends
	/// nothing when it doesn't show the notification, for example while Do not disturb is on. It also leaves room for
	/// the notification to stay up while the mouse is over it.
	/// </summary>
	private static readonly TimeSpan TimeoutMargin = TimeSpan.FromSeconds(10);

	private readonly HwndSource window;
	private readonly DispatcherTimer timeout;
	private IntPtr small_icon;
	private IntPtr large_icon;
	private bool closed;

	/// <summary>Raised once when the user clicks the notification or its icon. It has been removed by then.</summary>
	public event EventHandler? Clicked;

	/// <summary>Raised once when the notification goes away without being clicked.</summary>
	public event EventHandler? Expired;

	/// <summary>Shows the notification.</summary>
	/// <exception cref="InvalidOperationException">Windows did not accept the notification.</exception>
	public LaunchNotification(string title, string text)
	{
		// The default style includes WS_VISIBLE, and creating the window would then take the focus from the browser.
		window = new HwndSource(
			new HwndSourceParameters("BrowserPicker notification")
			{
				ParentWindow = HWND_MESSAGE,
				WindowStyle = 0,
				ExtendedWindowStyle = WS_EX_NOACTIVATE,
			}
		);
		window.AddHook(WindowProc);
		timeout = new DispatcherTimer { Interval = GetDisplayTime() + TimeoutMargin };
		timeout.Tick += OnTimeout;

		small_icon = LoadAppIcon(SM_CXSMICON, SM_CYSMICON);
		large_icon = LoadAppIcon(SM_CXICON, SM_CYICON);
		var data = CreateData();
		data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP;
		data.uCallbackMessage = CallbackMessage;
		data.hIcon = small_icon;
		CopyText(title, new Span<char>(data.szTip, 128));
		if (!Shell_NotifyIcon(NIM_ADD, &data))
		{
			Dispose();
			throw new InvalidOperationException("The notification area did not accept the icon.");
		}
		data.uVersion = NOTIFYICON_VERSION_4;
		_ = Shell_NotifyIcon(NIM_SETVERSION, &data);

		// Realtime: drop it rather than queue it, since it means nothing once the user has moved on.
		data.uFlags = NIF_INFO | NIF_REALTIME;
		data.dwInfoFlags = NIIF_USER | NIIF_LARGE_ICON | NIIF_NOSOUND | NIIF_RESPECT_QUIET_TIME;
		data.hBalloonIcon = large_icon;
		CopyText(title, new Span<char>(data.szInfoTitle, 64));
		CopyText(text, new Span<char>(data.szInfo, 256));
		if (!Shell_NotifyIcon(NIM_MODIFY, &data))
		{
			Dispose();
			throw new InvalidOperationException("The notification area did not accept the notification.");
		}
		timeout.Start();
	}

	/// <summary>Removes the notification and its icon without raising an event.</summary>
	public void Dispose()
	{
		if (closed)
			return;
		closed = true;
		timeout.Stop();
		var data = CreateData();
		_ = Shell_NotifyIcon(NIM_DELETE, &data);
		window.Dispose();
		_ = DestroyIcon(small_icon);
		_ = DestroyIcon(large_icon);
	}

	private void OnTimeout(object? sender, EventArgs e) => Close(Expired);

	private void Close(EventHandler? reason)
	{
		if (closed)
			return;
		Dispose();
		reason?.Invoke(this, EventArgs.Empty);
	}

	private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
	{
		if (message != CallbackMessage)
			return IntPtr.Zero;
		handled = true;
		var reason = (int)(lParam.ToInt64() & 0xFFFF) switch
		{
			NIN_BALLOONUSERCLICK or NIN_SELECT or NIN_KEYSELECT => Clicked,
			NIN_BALLOONTIMEOUT or NIN_BALLOONHIDE => Expired,
			_ => null,
		};
		// Leave the window procedure before destroying its window.
		if (reason != null)
			window.Dispatcher.BeginInvoke(() => Close(reason));
		return IntPtr.Zero;
	}

	private NOTIFYICONDATA CreateData() =>
		new()
		{
			cbSize = sizeof(NOTIFYICONDATA),
			hWnd = window.Handle,
			uID = 1,
		};

	/// <summary>Copies <paramref name="text"/> with a terminating null, shortened with an ellipsis if needed.</summary>
	private static void CopyText(string text, Span<char> target)
	{
		target.Clear();
		if (text.Length < target.Length)
		{
			text.CopyTo(target);
			return;
		}
		text.AsSpan(0, target.Length - 2).CopyTo(target);
		target[^2] = '…';
	}

	/// <summary>How long Windows shows notifications, from its accessibility settings.</summary>
	private static TimeSpan GetDisplayTime()
	{
		uint seconds;
		return TimeSpan.FromSeconds(SystemParametersInfo(SPI_GETMESSAGEDURATION, 0, &seconds, 0) ? seconds : 5);
	}

	/// <summary>The icon the compiler embeds in the executable, or zero when there is none.</summary>
	private static IntPtr LoadAppIcon(int widthMetric, int heightMetric) =>
		LoadImage(
			GetModuleHandle(null),
			IDI_APPLICATION,
			IMAGE_ICON,
			GetSystemMetrics(widthMetric),
			GetSystemMetrics(heightMetric),
			0
		);

	private const int CallbackMessage = 0x8000 + 1; // WM_APP + 1
	private static readonly IntPtr HWND_MESSAGE = -3;
	private static readonly IntPtr IDI_APPLICATION = 32512;

	private const int WS_EX_NOACTIVATE = 0x08000000;

	private const uint NIM_ADD = 0;
	private const uint NIM_MODIFY = 1;
	private const uint NIM_DELETE = 2;
	private const uint NIM_SETVERSION = 4;
	private const uint NOTIFYICON_VERSION_4 = 4;

	private const uint NIF_MESSAGE = 0x01;
	private const uint NIF_ICON = 0x02;
	private const uint NIF_TIP = 0x04;
	private const uint NIF_INFO = 0x10;
	private const uint NIF_REALTIME = 0x40;
	private const uint NIF_SHOWTIP = 0x80;

	private const uint NIIF_USER = 0x04;
	private const uint NIIF_NOSOUND = 0x10;
	private const uint NIIF_LARGE_ICON = 0x20;
	private const uint NIIF_RESPECT_QUIET_TIME = 0x80;

	private const int NIN_SELECT = 0x400;
	private const int NIN_KEYSELECT = 0x401;
	private const int NIN_BALLOONHIDE = 0x403;
	private const int NIN_BALLOONTIMEOUT = 0x404;
	private const int NIN_BALLOONUSERCLICK = 0x405;

	private const int SM_CXICON = 11;
	private const int SM_CYICON = 12;
	private const int SM_CXSMICON = 49;
	private const int SM_CYSMICON = 50;
	private const uint IMAGE_ICON = 1;
	private const uint SPI_GETMESSAGEDURATION = 0x2016;

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct NOTIFYICONDATA
	{
		public int cbSize;
		public IntPtr hWnd;
		public uint uID;
		public uint uFlags;
		public uint uCallbackMessage;
		public IntPtr hIcon;
		public fixed char szTip[128];
		public uint dwState;
		public uint dwStateMask;
		public fixed char szInfo[256];
		public uint uVersion;
		public fixed char szInfoTitle[64];
		public uint dwInfoFlags;
		public Guid guidItem;
		public IntPtr hBalloonIcon;
	}

	[LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool Shell_NotifyIcon(uint message, NOTIFYICONDATA* data);

	[LibraryImport("user32.dll", EntryPoint = "LoadImageW")]
	private static partial IntPtr LoadImage(IntPtr module, IntPtr name, uint type, int width, int height, uint flags);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool DestroyIcon(IntPtr icon);

	[LibraryImport("user32.dll")]
	private static partial int GetSystemMetrics(int index);

	[LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SystemParametersInfo(uint action, uint parameter, void* value, uint flags);

	[LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial IntPtr GetModuleHandle(string? name);
}
