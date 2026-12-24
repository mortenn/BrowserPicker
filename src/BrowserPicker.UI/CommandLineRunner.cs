using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;
using BrowserPicker.UI.ViewModels;
using ConsoleAppFramework;

namespace BrowserPicker.UI;

/// <summary>
/// Runs the command-line commands with ConsoleAppFramework and prints their result to the console that started
/// Browser Picker.
/// </summary>
internal static partial class CommandLineRunner
{
	private static readonly string[] CommandNames = ["list", "test", "default", "--help", "-h"];

	/// <summary>
	/// True when the arguments are a command, not a link to open, <c>/choose</c> or no arguments at all.
	/// </summary>
	public static bool IsCommand(string[] args) =>
		args.Length > 0 && CommandNames.Contains(args[0], StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Runs the command and returns the process exit code: 0 on success, 1 otherwise.
	/// </summary>
	public static int Run(string[] args, IBrowserPickerConfiguration settings)
	{
		AttachToParentConsole();
		var output = Console.Out;
		// The shell may already have printed its next prompt.
		output.WriteLine();
		ConsoleApp.Log = output.WriteLine;
		ConsoleApp.LogError = output.WriteLine;
		ConsoleApp.ServiceProvider = new Services(settings, output);

		var app = ConsoleApp.Create();
		app.Add<CommandLineCommands>();
		app.Run([args[0].ToLowerInvariant(), .. args.Skip(1)]);
		return Environment.ExitCode;
	}

	/// <summary>
	/// Browser Picker is a windowed app, so it has no console of its own. This sends its output to the console of the
	/// shell that started it, or to the file or pipe it was redirected to. <see cref="Console"/> then uses the code
	/// page of that console, so it must not be used earlier.
	/// </summary>
	private static void AttachToParentConsole()
	{
		// When the shell is cmd, attaching replaces a redirected output with the console, so put it back.
		var output = GetStdHandle(StandardOutput);
		var isUsable = GetFileType(output) != FileTypeUnknown;
		AttachConsole(AttachParentProcess);
		if (isUsable)
		{
			SetStdHandle(StandardOutput, output);
		}
	}

	private const int AttachParentProcess = -1;
	private const int StandardOutput = -11;
	private const int FileTypeUnknown = 0;

	[LibraryImport("kernel32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool AttachConsole(int processId);

	[LibraryImport("kernel32.dll")]
	private static partial nint GetStdHandle(int standardHandle);

	[LibraryImport("kernel32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetStdHandle(int standardHandle, nint handle);

	[LibraryImport("kernel32.dll")]
	private static partial int GetFileType(nint handle);

	private sealed class Services(IBrowserPickerConfiguration settings, TextWriter output) : IServiceProvider
	{
		public object? GetService(Type serviceType) =>
			serviceType == typeof(IBrowserPickerConfiguration) ? settings
			: serviceType == typeof(TextWriter) ? output
			: null;
	}
}

/// <summary>
/// The command-line commands. ConsoleAppFramework builds the parsing and the help text from these methods.
/// </summary>
internal sealed class CommandLineCommands(IBrowserPickerConfiguration settings, TextWriter output)
{
	/// <summary>
	/// List the browsers and their profiles, with ids, and mark which are disabled, running or the fallback.
	/// </summary>
	[Command("list")]
	public int List()
	{
		var viewModel = CreateViewModel();
		output.Write(
			CommandLineOutput.FormatList(
				settings.BrowserList,
				browser => viewModel.Choices.FirstOrDefault(c => c.Model == browser)?.IsRunning == true,
				settings.UseFallbackDefault ? settings.DefaultBrowser : null
			)
		);
		return 0;
	}

	/// <summary>
	/// Show which rule matches a link and what would happen to it, without opening anything.
	/// </summary>
	/// <param name="url">The link to test.</param>
	/// <param name="source">The app the link comes from, to test a source-app rule.</param>
	[Command("test")]
	public int Test([Argument] string url, string? source = null)
	{
		var viewModel = CreateViewModel();
		var sourceApp = SourceApp.Normalize(source);
		var (matchedKey, matchedProfileId, matchedPrivate, action) = viewModel.GetMatchedBrowserKeyForUrl(
			url,
			sourceApp
		);
		var (browser, profile, privateMode, reason, _) = viewModel.GetBrowserToLaunch(url, sourceApp);

		output.WriteLine(Label(Strings.CommandLine_Url) + url);
		output.WriteLine(Label(Strings.CommandLine_SourceApp) + (sourceApp ?? Strings.CommandLine_Unknown));
		output.WriteLine(
			Label(Strings.CommandLine_RuleMatch)
				+ action switch
				{
					RuleAction.DoNothing => Strings.RuleAction_DoNothing,
					RuleAction.ShowPicker => Strings.RuleAction_ShowPicker,
					_ when matchedKey == null => Strings.CommandLine_None,
					_ => DescribeMatch(matchedKey, matchedProfileId, matchedPrivate),
				}
		);
		output.WriteLine(
			Label(Strings.CommandLine_WouldOpen)
				+ reason switch
				{
					AutomaticLaunchReason.DoNothing => Strings.TestDefaults_DoNothing,
					_ when browser == null => Strings.CommandLine_ThePicker,
					_ => string.Format(
						Strings.CommandLine_WouldOpenBecause,
						Describe(browser.Model, profile, privateMode),
						Reason(reason)
					),
				}
		);
		return 0;
	}

	/// <summary>
	/// Show the fallback browser, set it by name or id, or turn it off with "off".
	/// </summary>
	/// <param name="browser">A browser name or id to use as the fallback, or "off". Leave it out to show the current one.</param>
	[Command("default")]
	public int Default([Argument] string? browser = null)
	{
		if (browser == null)
		{
			output.WriteLine(DescribeFallback());
			return 0;
		}

		if (string.Equals(browser, "off", StringComparison.OrdinalIgnoreCase))
		{
			settings.UseFallbackDefault = false;
			output.WriteLine(Strings.CommandLine_FallbackOff);
			return 0;
		}

		var found = CommandLineOutput.FindBrowser(settings.BrowserList, browser);
		if (found == null)
		{
			output.WriteLine(string.Format(Strings.CommandLine_NoBrowserCalled, browser));
			return 1;
		}

		settings.UseFallbackDefault = true;
		settings.DefaultBrowser = found.Id;
		output.WriteLine(DescribeFallback());
		return 0;
	}

	/// <summary>The app's own decision code. Without a link, it only reads the settings and opens nothing.</summary>
	private ApplicationViewModel CreateViewModel() => new(["/choose"], settings);

	private string DescribeMatch(string browserKey, string? profileId, bool privateMode)
	{
		var browser = CommandLineOutput.FindBrowser(settings.BrowserList, browserKey);
		if (browser == null)
		{
			return browserKey;
		}
		var profile = profileId == null ? null : CommandLineOutput.FindProfile(browser, profileId);
		return Describe(browser, profile, privateMode);
	}

	private static string Describe(BrowserModel browser, BrowserProfile? profile, bool privateMode)
	{
		var description = CommandLineOutput.Describe(browser, profile);
		return privateMode ? string.Format(Strings.TestDefaults_PrivateMode, description) : description;
	}

	private string DescribeFallback()
	{
		var key = settings.UseFallbackDefault ? settings.DefaultBrowser : null;
		if (string.IsNullOrEmpty(key))
		{
			return Strings.CommandLine_FallbackOff;
		}

		var browser = CommandLineOutput.FindBrowser(settings.BrowserList, key);
		return browser == null
			? string.Format(Strings.CommandLine_FallbackNotFound, key)
			: string.Format(Strings.CommandLine_Fallback, browser.Name);
	}

	private static readonly int LabelWidth =
		new[]
		{
			Strings.CommandLine_Url,
			Strings.CommandLine_SourceApp,
			Strings.CommandLine_RuleMatch,
			Strings.CommandLine_WouldOpen,
		}.Max(label => label.Length) + 2;

	/// <summary>A label padded so the values of <c>test</c> line up.</summary>
	private static string Label(string label) => label.PadRight(LabelWidth);

	private static string Reason(AutomaticLaunchReason reason) =>
		reason switch
		{
			AutomaticLaunchReason.Rule => Strings.CommandLine_ReasonRule,
			AutomaticLaunchReason.Fallback => Strings.CommandLine_ReasonFallback,
			AutomaticLaunchReason.OnlyRunningBrowser => Strings.CommandLine_ReasonOnlyRunning,
			_ => ApplicationViewModel.Describe(reason),
		};
}
