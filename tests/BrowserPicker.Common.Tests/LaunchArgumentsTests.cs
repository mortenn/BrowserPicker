using System.Runtime.InteropServices;

namespace BrowserPicker.Common.Tests;

public class LaunchArgumentsTests
{
	private const string Url = "https://example.com/";

	[Theory]
	[InlineData(null, "\"https://example.com/\"")]
	[InlineData("", "\"https://example.com/\"")]
	[InlineData("--incognito ", "--incognito \"https://example.com/\"")]
	[InlineData("--incognito", "--incognito \"https://example.com/\"")]
	[InlineData("-private-window", "-private-window \"https://example.com/\"")]
	[InlineData("--app=", "--app=\"https://example.com/\"")]
	public void SeparatesPrivacyArgumentsFromTheUrl(string? privacyArgs, string expected)
	{
		Assert.Equal(expected, LaunchArguments.Build(null, null, privacyArgs, Url));
	}

	[Fact]
	public void PutsBrowserThenProfileThenPrivacyArgumentsBeforeTheUrl()
	{
		var args = LaunchArguments.Build("--new-window", "--profile-directory=\"Profile 1\"", "--incognito", Url);

		Assert.Equal("--new-window --profile-directory=\"Profile 1\" --incognito \"https://example.com/\"", args);
	}

	[Fact]
	public void SkipsEmptyBrowserAndProfileArguments()
	{
		Assert.Equal("\"https://example.com/\"", LaunchArguments.Build("", "", null, Url));
	}

	[Theory]
	[InlineData("https://example.com/with space", "https://example.com/with space")]
	[InlineData("https://example.com/\" --injected \"", "https://example.com/%22 --injected %22")]
	[InlineData("https://example.com/a\\\" --injected", "https://example.com/a\\%22 --injected")]
	[InlineData("https://example.com/a\\\\", "https://example.com/a\\\\")]
	[InlineData(@"C:\Users\me\Some Folder\", @"C:\Users\me\Some Folder\")]
	[InlineData(@"\\server\share\file.html", @"\\server\share\file.html")]
	public void KeepsTheUrlAsOneArgument(string url, string expected)
	{
		var args = LaunchArguments.Build("--new-window", null, "--incognito", url);

		Assert.Equal(["browser.exe", "--new-window", "--incognito", expected], SplitLikeWindows("browser.exe " + args));
	}

	[Theory]
	[InlineData("https://example.com/\" & calc & \"")]
	[InlineData("https://example.com/a\\\"b\\")]
	[InlineData(@"C:\Some Folder\")]
	public void PutsNoQuoteInsideTheUrl(string url)
	{
		// cmd.exe, which runs .bat and .cmd browsers, ignores backslash escapes, so only the outer quotes may appear.
		var args = LaunchArguments.Build(null, null, null, url);

		Assert.Equal(2, args.Count(c => c == '"'));
		Assert.StartsWith("\"", args);
		Assert.EndsWith("\"", args);
	}

	[Theory]
	[InlineData("--injected")]
	[InlineData("-profile")]
	[InlineData("/flag")]
	[InlineData("  --injected")]
	[InlineData("\t-profile")]
	[InlineData(" https://example.com/")]
	[InlineData("https://example.com/ ")]
	[InlineData("https://example.com/\n--injected")]
	[InlineData("https://example.com/\0")]
	public void RejectsUrlsThatLookLikeSwitchesOrHaveControlCharacters(string url)
	{
		var exception = Assert.Throws<ArgumentException>(() => LaunchArguments.Build(null, null, null, url));

		Assert.Equal("url", exception.ParamName);
	}

	/// <summary>
	/// Splits a command line with the same Windows API that Chromium uses to read its arguments.
	/// </summary>
	private static string[] SplitLikeWindows(string commandLine)
	{
		var argv = CommandLineToArgvW(commandLine, out var count);
		try
		{
			var result = new string[count];
			for (var i = 0; i < count; i++)
			{
				result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size))!;
			}
			return result;
		}
		finally
		{
			LocalFree(argv);
		}
	}

	[DllImport("shell32.dll", SetLastError = true)]
	private static extern IntPtr CommandLineToArgvW(
		[MarshalAs(UnmanagedType.LPWStr)] string commandLine,
		out int count
	);

	[DllImport("kernel32.dll")]
	private static extern IntPtr LocalFree(IntPtr memory);
}
