using BrowserPicker.Windows.VirtualDesktop;

namespace BrowserPicker.Common.Tests;

public class CurrentVirtualDesktopTests
{
	[Fact]
	public void RealDesktopCheckNeverThrows()
	{
		// Whether Windows can answer depends on the machine (a build agent may have no desktop), so this only
		// checks that the real check either answers for every window or reports itself unavailable.
		var desktop = new CurrentVirtualDesktop();
		var windows = TopLevelWindows.VisibleByProcess().Values.SelectMany(w => w).ToList();

		foreach (var window in windows)
		{
			var answer = desktop.IsOnCurrentDesktop(window);
			if (answer == null)
			{
				Assert.False(desktop.IsAvailable);
				return;
			}
		}
	}
}
