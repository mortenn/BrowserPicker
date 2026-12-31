using System.Diagnostics;
using System.IO;
using BrowserPicker.Windows;

namespace BrowserPicker.Common.Tests;

public class SourceAppDetectionTests
{
	[Theory]
	[InlineData("slack")]
	[InlineData("cmd")]
	[InlineData("WindowsTerminal")]
	public void AnAppInTheForegroundWinsWithoutReadingTheParent(string foreground)
	{
		var detected = SourceAppDetection.Choose(
			foreground,
			() => throw new InvalidOperationException("The parent should not be read.")
		);

		Assert.Equal((foreground, SourceAppSignal.ForegroundWindow), detected);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("explorer")]
	[InlineData("Explorer")]
	[InlineData("ShellExperienceHost")]
	[InlineData("ShellHost")]
	[InlineData("StartMenuExperienceHost")]
	[InlineData("SearchHost")]
	[InlineData("SearchApp")]
	[InlineData("LockApp")]
	[InlineData("ApplicationFrameHost")]
	[InlineData("BrowserPicker")]
	public void TheParentIsUsedWhenNoAppIsInTheForeground(string? foreground)
	{
		var detected = SourceAppDetection.Choose(foreground, () => "slack");

		Assert.Equal(("slack", SourceAppSignal.ParentProcess), detected);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("explorer")]
	[InlineData("rundll32")]
	[InlineData("svchost")]
	[InlineData("RuntimeBroker")]
	[InlineData("sihost")]
	[InlineData("dllhost")]
	[InlineData("OpenWith")]
	[InlineData("LaunchWinApp")]
	[InlineData("conhost")]
	[InlineData("OpenConsole")]
	[InlineData("cmd")]
	[InlineData("CMD")]
	[InlineData("powershell")]
	[InlineData("pwsh")]
	[InlineData("bash")]
	[InlineData("sh")]
	[InlineData("wscript")]
	[InlineData("cscript")]
	[InlineData("mshta")]
	[InlineData("BrowserPicker")]
	public void AParentThatOnlyPassesLinksOnIsNotASourceApp(string? parent)
	{
		Assert.Equal((null, SourceAppSignal.None), SourceAppDetection.Choose(null, () => parent));
	}

	[Theory]
	[InlineData("explorer", "explorer")]
	[InlineData("explorer", null)]
	[InlineData("ApplicationFrameHost", "RuntimeBroker")]
	public void AShellWindowStillCountsWhenTheParentIsNoApp(string foreground, string? parent)
	{
		Assert.Equal(
			(foreground, SourceAppSignal.ForegroundWindow),
			SourceAppDetection.Choose(foreground, () => parent)
		);
	}

	[Fact]
	public void ReadsTheProcessThatStartedAnother()
	{
		using var child = StartChild();
		try
		{
			Assert.Equal(
				SourceApp.Normalize(Path.GetFileName(Environment.ProcessPath)),
				SourceAppDetection.GetParentProcessName(child.Id)
			);
		}
		finally
		{
			child.Kill();
		}
	}

	[Fact]
	public void AProcessThatStartedLaterIsNotTheParent()
	{
		using var current = Process.GetCurrentProcess();
		var started = current.StartTime.ToFileTimeUtc();

		Assert.NotNull(SourceAppDetection.GetProcessName((uint)current.Id, startedBy: started));
		Assert.Null(SourceAppDetection.GetProcessName((uint)current.Id, startedBy: started - 1));
	}

	[Theory]
	[InlineData(0)] // Idle process: can't be opened
	[InlineData(-4)] // No such process
	public void AProcessThatCannotBeOpenedIsUnknown(int processId)
	{
		Assert.Null(SourceAppDetection.GetParentProcessName(processId));
		Assert.Null(SourceAppDetection.GetProcessName((uint)processId));
	}

	[Fact]
	public void DetectionNamesAnAppExactlyWhenASignalFoundOne()
	{
		var (name, signal) = SourceAppDetection.Detect();

		Assert.Equal(name == null, signal == SourceAppSignal.None);
	}

	/// <summary>Starts a process without a window that waits for input until it is killed.</summary>
	private static Process StartChild() =>
		Process.Start(
			new ProcessStartInfo("cmd.exe")
			{
				CreateNoWindow = true,
				RedirectStandardInput = true,
				RedirectStandardOutput = true,
			}
		)!;
}
