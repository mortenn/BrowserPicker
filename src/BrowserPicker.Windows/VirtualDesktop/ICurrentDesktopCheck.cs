namespace BrowserPicker.Windows.VirtualDesktop;

/// <summary>
/// Tells whether a top-level window is on the virtual desktop the user is looking at.
/// </summary>
public interface ICurrentDesktopCheck
{
	/// <summary>
	/// False when Windows cannot answer at all (no virtual desktop support, or the check failed before).
	/// </summary>
	bool IsAvailable { get; }

	/// <summary>
	/// True when <paramref name="window"/> is on the current virtual desktop, false when it is on another one,
	/// and null when Windows could not answer for this window.
	/// </summary>
	bool? IsOnCurrentDesktop(nint window);
}
