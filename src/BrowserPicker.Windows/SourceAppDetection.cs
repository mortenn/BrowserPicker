using System;
using System.IO;
using System.Runtime.InteropServices;
using BrowserPicker.Common;
using Microsoft.Win32.SafeHandles;

namespace BrowserPicker.Windows;

/// <summary>
/// Finds the app that opened a link. Windows does not say which app started a protocol activation, so this uses
/// the process that owns the foreground window. Call it before Browser Picker shows a window of its own.
/// </summary>
public static partial class SourceAppDetection
{
	/// <summary>
	/// Returns the process name (without <c>.exe</c>) of the app that owns the foreground window,
	/// or null when it can't be found or is Browser Picker itself.
	/// </summary>
	public static string? DetectForegroundApp()
	{
		try
		{
			var window = GetForegroundWindow();
			if (window == IntPtr.Zero)
			{
				return null;
			}

			_ = GetWindowThreadProcessId(window, out var processId);
			if (processId == 0 || processId == Environment.ProcessId)
			{
				return null;
			}

			return SourceApp.Normalize(GetProcessName(processId));
		}
		catch (Exception)
		{
			// Detection is best effort: an unknown source app only means source app rules don't match.
			return null;
		}
	}

	private static string? GetProcessName(uint processId)
	{
		// PROCESS_QUERY_LIMITED_INFORMATION is granted for most processes, including elevated ones.
		using var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
		if (process.IsInvalid)
		{
			return null;
		}

		var buffer = new char[1024];
		var size = (uint)buffer.Length;
		return QueryFullProcessImageName(process, 0, buffer, ref size)
			? Path.GetFileNameWithoutExtension(new string(buffer, 0, (int)size))
			: null;
	}

	private const uint ProcessQueryLimitedInformation = 0x1000;

	[LibraryImport("user32.dll")]
	private static partial IntPtr GetForegroundWindow();

	[LibraryImport("user32.dll")]
	private static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	private static partial SafeProcessHandle OpenProcess(
		uint desiredAccess,
		[MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
		uint processId
	);

	[LibraryImport(
		"kernel32.dll",
		EntryPoint = "QueryFullProcessImageNameW",
		SetLastError = true,
		StringMarshalling = StringMarshalling.Utf16
	)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool QueryFullProcessImageName(
		SafeProcessHandle process,
		uint flags,
		[Out] char[] exeName,
		ref uint size
	);
}
