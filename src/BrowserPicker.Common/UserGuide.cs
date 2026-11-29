using System;
using System.Diagnostics;
using BrowserPicker.Common.Framework;

namespace BrowserPicker.Common;

/// <summary>
/// Opens the user guide published from <c>docs/</c> to GitHub Pages, which F1 and the "User guide" links use.
/// </summary>
public static class UserGuide
{
	/// <summary>
	/// The home page of the user guide.
	/// </summary>
	public const string HomeUrl = "https://mortenn.github.io/BrowserPicker/";

	/// <summary>
	/// Calls <see cref="Open"/> with the command parameter as the page, for links and key bindings in XAML.
	/// </summary>
	public static DelegateCommand<string> OpenCommand { get; } = new(Open);

	/// <summary>
	/// The address of a page of the guide, such as <c>rules.html</c> or <c>rules.html#match-types</c>, or of
	/// the home page when <paramref name="page"/> is empty. Absolute URLs and paths that leave the guide are
	/// ignored, so the result is always on the guide's site.
	/// </summary>
	/// <param name="page">The page, relative to the guide's home page.</param>
	public static Uri PageUri(string? page)
	{
		var home = new Uri(HomeUrl);
		if (string.IsNullOrWhiteSpace(page) || !Uri.TryCreate(home, page.Trim(), out var uri))
		{
			return home;
		}

		return uri.Host == home.Host && uri.AbsolutePath.StartsWith(home.AbsolutePath, StringComparison.Ordinal)
			? uri
			: home;
	}

	/// <summary>
	/// Opens a page of the guide with the default browser, which is usually Browser Picker itself.
	/// </summary>
	/// <param name="page">The page, relative to the guide's home page; empty for the home page.</param>
	public static void Open(string? page)
	{
		try
		{
			_ = Process.Start(new ProcessStartInfo(PageUri(page).AbsoluteUri) { UseShellExecute = true });
		}
		catch
		{
			// Nothing useful to do when no browser can be started.
		}
	}
}
