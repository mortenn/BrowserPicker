using System;
using System.Collections.Generic;

namespace BrowserPicker.Windows.VirtualDesktop;

/// <summary>
/// Decides whether a browser counts as running when the user only wants browsers on the current virtual desktop.
/// </summary>
public static class CurrentDesktopFilter
{
	/// <summary>
	/// True when the browser counts as running.
	/// </summary>
	/// <param name="onlyCurrentDesktop">The user's setting. When false, only <paramref name="runningInSession"/> is asked.</param>
	/// <param name="runningInSession">The check used when the setting is off: the browser has a main window in this session.</param>
	/// <param name="windows">The browser's visible top-level windows. Only enumerated when the setting is on.</param>
	/// <param name="desktop">Asks Windows which desktop a window is on.</param>
	/// <remarks>
	/// The browser counts if any of its windows is on the current desktop. If Windows cannot answer,
	/// the result is the same as with the setting off, so a broken check never hides a running browser.
	/// </remarks>
	public static bool IsRunning(
		bool onlyCurrentDesktop,
		Func<bool> runningInSession,
		Func<IEnumerable<nint>> windows,
		ICurrentDesktopCheck desktop
	)
	{
		if (!onlyCurrentDesktop || !desktop.IsAvailable)
		{
			return runningInSession();
		}

		foreach (var window in windows())
		{
			switch (desktop.IsOnCurrentDesktop(window))
			{
				case true:
					return true;
				case null:
					return runningInSession();
			}
		}

		return false;
	}
}
