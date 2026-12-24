using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

/// <summary>
/// Builds the text the command-line commands print, and finds browsers and profiles by name or id.
/// </summary>
public static class CommandLineOutput
{
	/// <summary>
	/// One line per browser (name, id and state), followed by an indented line per profile.
	/// Removed browsers are left out, as they are in the settings window.
	/// </summary>
	/// <param name="browsers">The configured browsers, in the order to print.</param>
	/// <param name="isRunning">Whether a browser is running now.</param>
	/// <param name="fallbackBrowser">The fallback browser's id or name, or null when there is none.</param>
	public static string FormatList(
		IEnumerable<BrowserModel> browsers,
		Func<BrowserModel, bool> isRunning,
		string? fallbackBrowser
	)
	{
		var text = new StringBuilder();
		foreach (var browser in browsers.Where(b => !b.Removed))
		{
			var state = new List<string>();
			if (browser.Disabled)
				state.Add(Strings.CommandLine_StateDisabled);
			if (isRunning(browser))
				state.Add(Strings.CommandLine_StateRunning);
			if (fallbackBrowser != null && Matches(browser, fallbackBrowser))
				state.Add(Strings.CommandLine_StateFallback);

			text.Append(browser.Name)
				.Append("  [")
				.Append(Strings.CommandLine_Id)
				.Append(": ")
				.Append(browser.Id)
				.Append(']');
			if (state.Count > 0)
				text.Append("  (").Append(string.Join(", ", state)).Append(')');
			text.AppendLine();

			foreach (var profile in browser.Profiles)
			{
				text.Append("    ")
					.Append(profile.Name)
					.Append("  [")
					.Append(Strings.CommandLine_ProfileId)
					.Append(": ")
					.Append(profile.Id)
					.Append(']');
				if (profile.Disabled)
					text.Append("  (").Append(Strings.CommandLine_StateDisabled).Append(')');
				text.AppendLine();
			}
		}

		return text.Length == 0 ? Strings.CommandLine_NoBrowsers + Environment.NewLine : text.ToString();
	}

	/// <summary>
	/// Finds a browser by id (exact) or by name (ignoring case). Removed browsers are never found.
	/// </summary>
	public static BrowserModel? FindBrowser(IEnumerable<BrowserModel> browsers, string key)
	{
		var candidates = browsers.Where(b => !b.Removed).ToList();
		return candidates.FirstOrDefault(b => b.Id == key)
			?? candidates.FirstOrDefault(b => string.Equals(b.Name, key, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Finds one of <paramref name="browser"/>'s profiles by id or name, ignoring case.
	/// </summary>
	public static BrowserProfile? FindProfile(BrowserModel browser, string key) =>
		browser.Profiles.FirstOrDefault(p => string.Equals(p.Id, key, StringComparison.OrdinalIgnoreCase))
		?? browser.Profiles.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// The browser name and, when there is one, its profile name, for example <c>Firefox (profile: Work)</c>.
	/// </summary>
	public static string Describe(BrowserModel browser, BrowserProfile? profile) =>
		profile == null
			? browser.Name
			: string.Format(Strings.CommandLine_BrowserWithProfile, browser.Name, profile.Name);

	private static bool Matches(BrowserModel browser, string key) =>
		browser.Id == key || string.Equals(browser.Name, key, StringComparison.OrdinalIgnoreCase);
}
