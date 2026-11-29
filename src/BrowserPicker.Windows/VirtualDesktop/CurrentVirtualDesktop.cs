using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Threading;
using BrowserPicker.Common;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Windows.VirtualDesktop;

/// <summary>
/// Asks Windows (10 and later) whether a window is on the current virtual desktop,
/// through the documented IVirtualDesktopManager COM interface.
/// </summary>
/// <remarks>
/// If the COM object cannot be created or a call fails, the check reports itself unavailable for the rest
/// of the process and logs the reason once, so callers fall back to ignoring virtual desktops.
/// </remarks>
public sealed partial class CurrentVirtualDesktop(ILogger? logger = null)
{
	private static readonly Guid CLSID_VirtualDesktopManager = new("aa509086-5ca9-4c25-8f95-589d3c07b48a");
	private static readonly Guid IID_IVirtualDesktopManager = new("a5cd92ff-29be-454c-8d04-d82879fb3f1b");
	private const uint CLSCTX_ALL = 0x17;

	private static readonly StrategyBasedComWrappers ComWrappers = new();

	// COM objects belong to the apartment that created them, so each thread gets its own.
	[ThreadStatic]
	private static IVirtualDesktopManager? manager;

	private int failed;

	/// <summary>
	/// False when Windows cannot answer at all (no virtual desktop support, or the check failed before).
	/// </summary>
	public bool IsAvailable => Manager() != null;

	/// <summary>
	/// True when <paramref name="window"/> is on the current virtual desktop, false when it is on another one,
	/// and null when Windows could not answer for this window.
	/// </summary>
	public bool? IsOnCurrentDesktop(nint window)
	{
		var desktop = Manager();
		if (desktop == null)
		{
			return null;
		}

		try
		{
			var hr = desktop.IsWindowOnCurrentVirtualDesktop(window, out var onCurrentDesktop);
			if (hr >= 0)
			{
				return onCurrentDesktop != 0;
			}
			// The window closed since it was listed; that says nothing about the other windows.
			if (hr == E_INVALIDARG || hr == TYPE_E_ELEMENTNOTFOUND)
			{
				return false;
			}
			Fail(Marshal.GetExceptionForHR(hr));
		}
		catch (Exception e)
		{
			Fail(e);
		}
		return null;
	}

	private const int E_INVALIDARG = unchecked((int)0x80070057);
	private const int TYPE_E_ELEMENTNOTFOUND = unchecked((int)0x8002802B);

	private IVirtualDesktopManager? Manager()
	{
		if (Volatile.Read(ref failed) != 0)
		{
			return null;
		}
		if (manager != null)
		{
			return manager;
		}

		try
		{
			var hr = CoCreateInstance(
				CLSID_VirtualDesktopManager,
				0,
				CLSCTX_ALL,
				IID_IVirtualDesktopManager,
				out var pointer
			);
			Marshal.ThrowExceptionForHR(hr);
			try
			{
				manager = (IVirtualDesktopManager)
					ComWrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.None);
			}
			finally
			{
				Marshal.Release(pointer);
			}
			return manager;
		}
		catch (Exception e)
		{
			Fail(e);
			return null;
		}
	}

	private void Fail(Exception? error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0)
		{
			logger?.LogVirtualDesktopCheckUnavailable(error);
		}
	}

	[LibraryImport("ole32.dll")]
	private static partial int CoCreateInstance(
		in Guid clsid,
		nint outer,
		uint context,
		in Guid iid,
		out nint instance
	);

	[GeneratedComInterface]
	[Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b")]
	internal partial interface IVirtualDesktopManager
	{
		[PreserveSig]
		int IsWindowOnCurrentVirtualDesktop(nint topLevelWindow, out int onCurrentDesktop);

		[PreserveSig]
		int GetWindowDesktopId(nint topLevelWindow, out Guid desktopId);

		[PreserveSig]
		int MoveWindowToDesktop(nint topLevelWindow, in Guid desktopId);
	}
}
