using System;
using System.IO;
using System.Runtime.InteropServices;
using BrowserPicker.Common;
using Microsoft.Win32.SafeHandles;

namespace BrowserPicker.Windows;

/// <summary>
/// Finds the app that opened a link. Windows does not say which app started a protocol activation, so this uses
/// the process that owns the foreground window, or else the process that started Browser Picker.
/// Call it before Browser Picker shows a window of its own.
/// </summary>
public static partial class SourceAppDetection
{
	/// <summary>
	/// Returns the process name (without <c>.exe</c>) of the app that opened the link and the signal that
	/// identified it. The name is null when neither signal finds an app.
	/// </summary>
	public static (string? Name, SourceAppSignal Signal) Detect() =>
		Choose(GetForegroundAppName(), () => GetParentProcessName(Environment.ProcessId));

	/// <summary>
	/// Chooses between the two signals. An app in the foreground wins. Otherwise the parent process is read, and
	/// used unless it only passes links on. A shell window counts when there is nothing better, so a rule for
	/// <c>explorer</c> matches links opened from the desktop or a folder.
	/// </summary>
	internal static (string? Name, SourceAppSignal Signal) Choose(string? foreground, Func<string?> readParent)
	{
		if (foreground != null && !IsShell(foreground))
		{
			return (foreground, SourceAppSignal.ForegroundWindow);
		}

		var parent = readParent();
		if (parent != null && !IsShell(parent) && !IsLauncher(parent))
		{
			return (parent, SourceAppSignal.ParentProcess);
		}

		return (foreground, foreground == null ? SourceAppSignal.None : SourceAppSignal.ForegroundWindow);
	}

	/// <summary>
	/// True for the parts of Windows that can have focus while another app opens a link (desktop, taskbar, Start,
	/// search, notifications, lock screen and the frame around Store apps), and for Browser Picker's own windows.
	/// </summary>
	private static bool IsShell(string name) =>
		name.ToLowerInvariant()
			is "explorer"
				or "shellexperiencehost"
				or "shellhost"
				or "startmenuexperiencehost"
				or "searchhost"
				or "searchapp"
				or "lockapp"
				or "applicationframehost"
				or "browserpicker";

	/// <summary>
	/// True for processes that start Browser Picker on behalf of another app: Windows brokers, command shells and
	/// script hosts. They are only ignored as the parent. A console window in the foreground is still a source app.
	/// </summary>
	private static bool IsLauncher(string name) =>
		name.ToLowerInvariant()
			is "rundll32"
				or "svchost"
				or "runtimebroker"
				or "sihost"
				or "dllhost"
				or "openwith"
				or "launchwinapp"
				or "conhost"
				or "openconsole"
				or "cmd"
				or "powershell"
				or "pwsh"
				or "bash"
				or "sh"
				or "wscript"
				or "cscript"
				or "mshta";

	private static string? GetForegroundAppName()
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

			return GetProcessName(processId);
		}
		catch (Exception)
		{
			// Detection is best effort: an unknown source app only means source app rules don't match.
			return null;
		}
	}

	/// <summary>
	/// Returns the name of the process that started <paramref name="processId"/>, or null when it has exited or
	/// can't be read.
	/// </summary>
	internal static string? GetParentProcessName(int processId)
	{
		try
		{
			using var process = OpenProcess(ProcessQueryLimitedInformation, false, (uint)processId);
			if (
				process.IsInvalid
				|| NtQueryInformationProcess(
					process,
					ProcessBasicInformationClass,
					out var information,
					(uint)Marshal.SizeOf<ProcessBasicInformation>(),
					out _
				) != 0
				|| !GetProcessTimes(process, out var started, out _, out _, out _)
			)
			{
				return null;
			}

			return GetProcessName((uint)information.ParentProcessId, startedBy: started);
		}
		catch (Exception)
		{
			// Best effort, as for the foreground window.
			return null;
		}
	}

	/// <summary>
	/// Returns the normalised name of a process, or null when it can't be read.
	/// </summary>
	/// <param name="processId">The process to look up.</param>
	/// <param name="startedBy">
	/// Ignores a process that started after this time (a <c>FILETIME</c>). Windows reuses the id of a parent that
	/// has exited, and a process that started after its supposed child can't be the parent.
	/// </param>
	internal static string? GetProcessName(uint processId, long startedBy = long.MaxValue)
	{
		// PROCESS_QUERY_LIMITED_INFORMATION is granted for most processes, including elevated ones.
		using var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
		if (process.IsInvalid || !GetProcessTimes(process, out var started, out _, out _, out _) || started > startedBy)
		{
			return null;
		}

		var buffer = new char[1024];
		var size = (uint)buffer.Length;
		return QueryFullProcessImageName(process, 0, buffer, ref size)
			? SourceApp.Normalize(Path.GetFileNameWithoutExtension(new string(buffer, 0, (int)size)))
			: null;
	}

	private const uint ProcessQueryLimitedInformation = 0x1000;
	private const int ProcessBasicInformationClass = 0;

	/// <summary>The native <c>PROCESS_BASIC_INFORMATION</c>.</summary>
	[StructLayout(LayoutKind.Sequential)]
	private struct ProcessBasicInformation
	{
		public int ExitStatus;
		public IntPtr PebBaseAddress;
		public UIntPtr AffinityMask;
		public int BasePriority;
		public UIntPtr ProcessId;
		public UIntPtr ParentProcessId;
	}

	[LibraryImport("user32.dll")]
	private static partial IntPtr GetForegroundWindow();

	[LibraryImport("user32.dll")]
	private static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

	[LibraryImport("ntdll.dll")]
	private static partial int NtQueryInformationProcess(
		SafeProcessHandle process,
		int informationClass,
		out ProcessBasicInformation information,
		uint informationLength,
		out uint returnLength
	);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool GetProcessTimes(
		SafeProcessHandle process,
		out long creationTime,
		out long exitTime,
		out long kernelTime,
		out long userTime
	);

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
