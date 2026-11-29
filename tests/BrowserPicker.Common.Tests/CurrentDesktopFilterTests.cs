using BrowserPicker.Windows.VirtualDesktop;

namespace BrowserPicker.Common.Tests;

public class CurrentDesktopFilterTests
{
	private const nint Here = 1;
	private const nint Elsewhere = 2;
	private const nint Unknown = 3;

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void SettingOffUsesTheSessionCheckAndNeverAsksAboutDesktops(bool runningInSession)
	{
		var desktop = new FakeDesktop();
		var listed = false;

		var running = CurrentDesktopFilter.IsRunning(
			false,
			() => runningInSession,
			() =>
			{
				listed = true;
				return [Here];
			},
			desktop
		);

		Assert.Equal(runningInSession, running);
		Assert.False(listed);
		Assert.Equal(0, desktop.Calls);
	}

	[Fact]
	public void CountsWhenAnyWindowIsOnTheCurrentDesktop()
	{
		var running = CurrentDesktopFilter.IsRunning(true, () => false, () => [Elsewhere, Here], new FakeDesktop());

		Assert.True(running);
	}

	[Fact]
	public void DoesNotCountWhenEveryWindowIsOnAnotherDesktop()
	{
		var running = CurrentDesktopFilter.IsRunning(true, () => true, () => [Elsewhere, Elsewhere], new FakeDesktop());

		Assert.False(running);
	}

	[Fact]
	public void DoesNotCountWithoutWindows()
	{
		var running = CurrentDesktopFilter.IsRunning(true, () => true, () => [], new FakeDesktop());

		Assert.False(running);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void FallsBackToTheSessionCheckWhenTheDesktopCheckIsUnavailable(bool runningInSession)
	{
		var desktop = new FakeDesktop { IsAvailable = false };

		var running = CurrentDesktopFilter.IsRunning(true, () => runningInSession, () => [Elsewhere], desktop);

		Assert.Equal(runningInSession, running);
		Assert.Equal(0, desktop.Calls);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void FallsBackToTheSessionCheckWhenACallFails(bool runningInSession)
	{
		var running = CurrentDesktopFilter.IsRunning(
			true,
			() => runningInSession,
			() => [Elsewhere, Unknown, Here],
			new FakeDesktop()
		);

		Assert.Equal(runningInSession, running);
	}

	[Fact]
	public void StopsAskingOnceAWindowIsFound()
	{
		var desktop = new FakeDesktop();

		CurrentDesktopFilter.IsRunning(true, () => false, () => [Here, Elsewhere, Elsewhere], desktop);

		Assert.Equal(1, desktop.Calls);
	}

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

	private sealed class FakeDesktop : ICurrentDesktopCheck
	{
		public int Calls { get; private set; }

		public bool IsAvailable { get; init; } = true;

		public bool? IsOnCurrentDesktop(nint window)
		{
			Calls++;
			return window switch
			{
				Here => true,
				Elsewhere => false,
				_ => null,
			};
		}
	}
}
