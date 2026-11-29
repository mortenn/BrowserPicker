using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BrowserPicker.Windows.VirtualDesktop;

/// <summary>
/// Lists the visible top-level windows on the user's screen, grouped by the process that owns them.
/// </summary>
/// <remarks>
/// A browser can have several windows, and <see cref="System.Diagnostics.Process.MainWindowHandle"/> names only one of them.
/// Owned windows (dialogs, popups) and hidden helper windows are left out.
/// </remarks>
public static partial class TopLevelWindows
{
	private const uint GW_OWNER = 4;

	/// <summary>
	/// Visible, owner-less top-level windows, keyed by process id.
	/// </summary>
	public static Dictionary<int, List<nint>> VisibleByProcess()
	{
		var result = new Dictionary<int, List<nint>>();
		var handle = GCHandle.Alloc(result);
		try
		{
			unsafe
			{
				EnumWindows(&Collect, GCHandle.ToIntPtr(handle));
			}
		}
		finally
		{
			handle.Free();
		}
		return result;
	}

	[UnmanagedCallersOnly]
	private static int Collect(nint window, nint state)
	{
		if (!IsWindowVisible(window) || GetWindow(window, GW_OWNER) != 0)
		{
			return 1;
		}

		if (GetWindowThreadProcessId(window, out var processId) == 0)
		{
			return 1;
		}

		var result = (Dictionary<int, List<nint>>)GCHandle.FromIntPtr(state).Target!;
		if (!result.TryGetValue((int)processId, out var windows))
		{
			windows = [];
			result[(int)processId] = windows;
		}
		windows.Add(window);
		return 1;
	}

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static unsafe partial bool EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint state);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool IsWindowVisible(nint window);

	[LibraryImport("user32.dll")]
	private static partial nint GetWindow(nint window, uint command);

	[LibraryImport("user32.dll")]
	private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
}
