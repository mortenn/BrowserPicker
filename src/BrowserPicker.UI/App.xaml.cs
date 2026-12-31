using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;
using BrowserPicker.UI.ViewModels;
using BrowserPicker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

namespace BrowserPicker.UI;

public partial class App
{
	private static ILogger<App> Logger => Services?.GetService<ILogger<App>>() ?? NullLogger<App>.Instance;

	private const int LoadingWindowDelayMilliseconds = 300;

	/// <summary>How long shutdown waits for background work to observe cancellation before closing anyway.</summary>
	private static readonly TimeSpan ShutdownGracePeriod = TimeSpan.FromSeconds(2);

	/// <summary>If the process is still alive this long after shutdown was requested, end it.</summary>
	private static readonly TimeSpan ShutdownWatchdogTimeout = TimeSpan.FromSeconds(10);

	/// <summary>
	/// This CancellationToken gets cancelled when the application exits
	/// </summary>
	private static CancellationTokenSource ApplicationCancellationToken { get; } = new();

	public static IBrowserPickerConfiguration? Settings { get; set; }

	/// <summary>
	/// Process name of the app that owned the foreground window when Browser Picker started, or null when unknown.
	/// </summary>
	public static string? SourceApp { get; set; }

	/// <summary>Content area brushes updated when ThemeMode changes so inherited text/background are readable (avoids white-on-white).</summary>
	public const string ContentBackgroundBrushKey = "ContentBackgroundBrush";

	/// <summary>Semi-transparent content background used when transparency is enabled (DisableTransparency = false).</summary>
	public const string ContentBackgroundSemiTransparentBrushKey = "ContentBackgroundSemiTransparentBrush";
	public const string ContentForegroundBrushKey = "ContentForegroundBrush";

	/// <summary>Address-bar strip behind favicon + URL (browser-like; stays light in both themes so dark favicons read clearly).</summary>
	public const string UrlBarBackgroundBrushKey = "UrlBarBackgroundBrush";
	public const string UrlBarForegroundBrushKey = "UrlBarForegroundBrush";
	public const string UrlBarBorderBrushKey = "UrlBarBorderBrush";

	/// <summary>Highlight color for injected values in application log messages; needs contrast on both themes.</summary>
	public const string LogValueHighlightBrushKey = "LogValueHighlightBrush";

	private class InvalidUTF8Patch : EncodingProvider
	{
		public override Encoding? GetEncoding(int codepage)
		{
			return null;
		}

		public override Encoding? GetEncoding(string name)
		{
			return name.ToLowerInvariant().Replace("-", "") switch
			{
				"utf8" => Encoding.UTF8,
				_ => null,
			};
		}
	}

	public App()
	{
		Encoding.RegisterProvider(new InvalidUTF8Patch());
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		if (Settings != null)
			BackgroundTasks.Add(Settings);

		// Basic unhandled exception catchment
		AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;
		DispatcherUnhandledException += OnDispatcherUnhandledException;

		// Get command line arguments and initialize ViewModel
		var arguments = Environment.GetCommandLineArgs().Skip(1).ToList();
		ApplicationViewModel? viewModel = null;
		try
		{
			if (Settings != null)
			{
				viewModel = new ApplicationViewModel(arguments, Settings);
				if (viewModel.Url.TargetURL != null)
					BackgroundTasks.Add(viewModel.Url);
			}
		}
		catch (Exception exception)
		{
			ShowExceptionReport(exception);
		}

		ViewModel = viewModel;
	}

	private static bool theme_resources_loaded;

	/// <summary>
	/// Loads the Fluent theme, app resources and content theme brushes the first time a window is about to open.
	/// Deferred so an automatic launch (a rule picks the browser, no window is shown) skips the cost.
	/// </summary>
	private static void EnsureThemeResources()
	{
		if (theme_resources_loaded || Current is not App app)
			return;
		theme_resources_loaded = true;

		// Fluent theme (Windows 10/11) first, then app resources
		app.Resources.MergedDictionaries.Add(
			new ResourceDictionary
			{
				Source = new Uri(
					"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml",
					UriKind.Absolute
				),
			}
		);
		app.Resources.MergedDictionaries.Add(
			new ResourceDictionary
			{
				Source = new Uri(
					"pack://application:,,,/BrowserPicker;component/Resources/ResourceDictionary.xaml",
					UriKind.Absolute
				),
			}
		);
		if (Settings == null)
			return;
		// Content theme brushes before the window loads so DynamicResource resolves.
		app.AddContentThemeDictionary(Settings.ThemeMode);
		ApplyThemeMode(Settings.ThemeMode);
		Settings.PropertyChanged += app.Settings_PropertyChanged;
	}

	/// <summary>Add content theme brushes to app resources.</summary>
	internal void AddContentThemeDictionary(Common.ThemeMode mode)
	{
		var useLight = mode switch
		{
			Common.ThemeMode.Light => true,
			Common.ThemeMode.Dark => false,
			_ => IsSystemUsingLightTheme(),
		};
		Resources.MergedDictionaries.Add(CreateContentThemeDictionary(useLight));
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		var worker = StartupBackgroundTasks();
		worker.ContinueWith(CheckBackgroundTasks);
	}

	private void Settings_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(IApplicationSettings.ThemeMode) || sender is not IApplicationSettings s)
			return;
		var mode = s.ThemeMode;
		// Apply on UI thread so theme and DynamicResource updates take effect immediately.
		Dispatcher.BeginInvoke(() => ApplyThemeMode(mode), DispatcherPriority.Loaded);
	}

	/// <summary>Apply user's theme choice. Fluent theme is designed to follow ThemeMode — no custom brush overrides.</summary>
	private static void ApplyThemeMode(Common.ThemeMode mode)
	{
		var wpfMode = mode switch
		{
			Common.ThemeMode.Light => System.Windows.ThemeMode.Light,
			Common.ThemeMode.Dark => System.Windows.ThemeMode.Dark,
			_ => System.Windows.ThemeMode.System,
		};
#pragma warning disable WPF0001
		var app = Current;
		app.ThemeMode = wpfMode;
		if (app.MainWindow != null)
			app.MainWindow.ThemeMode = wpfMode;
#pragma warning restore WPF0001
		// Content brushes: swap theme dictionary so DynamicResource re-resolves (in-place replace doesn't refresh UI).
		var useLight = mode switch
		{
			Common.ThemeMode.Light => true,
			Common.ThemeMode.Dark => false,
			_ => IsSystemUsingLightTheme(),
		};
		SwapContentThemeDictionary(Current.Resources, useLight);
		// Force visual refresh so updated theme brushes are applied.
		InvalidateContentTheme();
	}

	private static bool IsSystemUsingLightTheme()
	{
		try
		{
			using var key = Registry.CurrentUser.OpenSubKey(
				@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
			);
			var value = key?.GetValue("AppsUseLightTheme");
			return value is int i && i != 0;
		}
		catch
		{
			return true;
		}
	}

	private static void SwapContentThemeDictionary(ResourceDictionary appResources, bool light)
	{
		// Content brushes live only in our theme dict (not in ResourceDictionary.xaml, which keeps only images).
		// Remove previous theme dict if present (last merged), then add current theme.
		var merged = appResources.MergedDictionaries;
		if (merged.Count > 0 && merged[^1].Contains(ContentBackgroundSemiTransparentBrushKey))
			merged.RemoveAt(merged.Count - 1);
		merged.Add(CreateContentThemeDictionary(light));
	}

	private static ResourceDictionary CreateContentThemeDictionary(bool light)
	{
		var d = new ResourceDictionary();
		const byte semiTransparentAlpha = 0xE6; // ~90% opaque for slight see-through
		if (light)
		{
			// Slightly off-white so it's not stark; still clearly light.
			d[ContentBackgroundBrushKey] = new SolidColorBrush(Color.FromRgb(0xEB, 0xEB, 0xEB));
			d[ContentBackgroundSemiTransparentBrushKey] = new SolidColorBrush(
				Color.FromArgb(semiTransparentAlpha, 0xEB, 0xEB, 0xEB)
			);
			d[ContentForegroundBrushKey] = new SolidColorBrush(Colors.Black);
			d[UrlBarBackgroundBrushKey] = new SolidColorBrush(Colors.White);
			d[UrlBarForegroundBrushKey] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
			d[UrlBarBorderBrushKey] = new SolidColorBrush(Color.FromRgb(0xC8, 0xC8, 0xC8));
			// Darker amber so injected log values stay readable on the light gray panel.
			d[LogValueHighlightBrushKey] = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
		}
		else
		{
			d[ContentBackgroundBrushKey] = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x2D));
			d[ContentBackgroundSemiTransparentBrushKey] = new SolidColorBrush(
				Color.FromArgb(semiTransparentAlpha, 0x2D, 0x2D, 0x2D)
			);
			d[ContentForegroundBrushKey] = new SolidColorBrush(Colors.White);
			d[UrlBarBackgroundBrushKey] = new SolidColorBrush(Colors.White);
			d[UrlBarForegroundBrushKey] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
			d[UrlBarBorderBrushKey] = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0));
			// Soft gold reads well on the dark gray panel.
			d[LogValueHighlightBrushKey] = new SolidColorBrush(Color.FromRgb(0xF5, 0xD0, 0x7A));
		}
		return d;
	}

	/// <summary>Returns current content theme brushes (for code-behind so Configuration always gets correct colors at runtime).</summary>
	internal static void GetContentThemeBrushes(out SolidColorBrush background, out SolidColorBrush foreground)
	{
		var useLight = (Settings?.ThemeMode ?? Common.ThemeMode.System) switch
		{
			Common.ThemeMode.Light => true,
			Common.ThemeMode.Dark => false,
			_ => IsSystemUsingLightTheme(),
		};
		background = useLight
			? new SolidColorBrush(Color.FromRgb(0xEB, 0xEB, 0xEB))
			: new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x2D));
		foreground = useLight ? new SolidColorBrush(Colors.Black) : new SolidColorBrush(Colors.White);
	}

	/// <summary>Invalidate visual tree so DynamicResource re-resolves for content theme brushes.</summary>
	private static void InvalidateContentTheme()
	{
		var main = Current.MainWindow;
		if (main == null)
			return;
		main.InvalidateVisual();
		main.UpdateLayout();
		foreach (Window w in Current.Windows)
		{
			if (w == main)
			{
				continue;
			}

			w.InvalidateVisual();
			w.UpdateLayout();
		}
	}

	/// <summary>
	/// This method should never be called, as the StartupBackgroundTasks has robust exception handling
	/// </summary>
	private static void CheckBackgroundTasks(Task task)
	{
		if (task.IsFaulted)
		{
			MessageBox.Show(
				task.Exception?.ToString() ?? string.Empty,
				Strings.Common_Error,
				MessageBoxButton.OK,
				MessageBoxImage.Error
			);
		}
	}

	private async Task StartupBackgroundTasks()
	{
		// Something failed during startup, abort.
		if (ViewModel == null)
		{
			return;
		}
		CancellationTokenSource? urlLookup = null;
		Task<Window?>? loadingWindow = null;
		try
		{
			// Hook up shutdown on the viewmodel to shut down the application
			ViewModel.OnShutdown += ExitApplication;

			// Catch user switching to another window
			Deactivated += (_, _) => ViewModel.OnDeactivated();

			long_running_processes = RunLongRunningProcesses();

			// Open in configuration mode if user started BrowserPicker directly
			if (string.IsNullOrWhiteSpace(ViewModel.Url.TargetURL))
			{
				ShowMainWindow();
				return;
			}

			// Create a CancellationToken that cancels after the lookup timeout
			// to limit the amount of time spent looking up underlying URLs
			urlLookup = ViewModel.Configuration.GetUrlLookupTimeout();
			try
			{
				// Show LoadingWindow after a small delay
				// Goal is to avoid flicker for fast loading sites but to show progress for sites that take longer
				loadingWindow = ShowLoadingWindow(urlLookup.Token);

				// Wait for discovery and URL resolution, but no longer than the URL lookup timeout: a short link whose
				// server never answers would otherwise hold the picker until HttpClient gives up after 100 seconds.
				// The work keeps running after a timeout; the picker shows what is known and updates as it arrives.
				try
				{
					await long_running_processes.WaitAsync(
						ViewModel.Configuration.UrlLookupTimeout,
						ApplicationCancellationToken.Token
					);
				}
				catch (TimeoutException)
				{
					// Show the picker anyway, below.
				}

				// cancel the token to prevent showing LoadingWindow if it is not needed and has not been shown already
				await urlLookup.CancelAsync();

				ShowMainWindow();

				// close loading window if it got opened
				var waited = await loadingWindow;
				waited?.Close();
			}
			catch (OperationCanceledException)
			{
				// Open up the browser picker window
				ShowMainWindow();
			}
		}
		catch (Exception exception)
		{
			try
			{
				if (urlLookup != null)
					await urlLookup.CancelAsync();
			}
			catch
			{ /* ignored */
			}
			try
			{
				if (loadingWindow != null)
					(await loadingWindow)?.Close();
			}
			catch
			{ /* ignored */
			}
			try
			{
				if (ViewModel != null)
					ViewModel.OnShutdown -= ExitApplication;
			}
			catch
			{ /* ignored */
			}
			ShowExceptionReport(exception);
		}
	}

	private static async Task RunLongRunningProcesses()
	{
		try
		{
			var tasks = BackgroundTasks.Select(task => task.Start(ApplicationCancellationToken.Token)).ToArray();
			// ConfigureAwait(false): the continuation must not need the UI thread, which ExitApplication may block.
			await Task.WhenAll(tasks).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			// ignored
		}
	}

	/// <summary>
	/// Tells the ViewModel it can initialize and then show the browser list window
	/// </summary>
	private void ShowMainWindow()
	{
		if (ViewModel == null || !ViewModel.Initialize())
		{
			return;
		}
		ShowWindow(ViewModel);
	}

	/// <summary>
	/// Shows the window for the current mode, and switches windows when the mode changes
	/// </summary>
	/// <param name="viewModel">The view model to show.</param>
	/// <param name="roomForLog">Make the configuration window tall enough to show the log on the Feedback tab.</param>
	private void ShowWindow(ApplicationViewModel viewModel, bool roomForLog = false)
	{
		EnsureThemeResources();
		viewModel.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ApplicationViewModel.ConfigurationMode))
				ShowWindowForMode(viewModel);
		};
		ShowWindowForMode(viewModel, roomForLog);
	}

	/// <summary>
	/// Shows the configuration window in configuration mode and the picker otherwise, then closes the window
	/// that was shown before. The new window opens first, so closing the old one does not end the application.
	/// </summary>
	private void ShowWindowForMode(ApplicationViewModel viewModel, bool roomForLog = false)
	{
		var previous = shown_window;
		shown_window = viewModel.ConfigurationMode
			? new ConfigurationWindow(roomForLog) { DataContext = viewModel.Configuration }
			: new MainWindow { DataContext = viewModel };
		MainWindow = shown_window;
		shown_window.Show();
		shown_window.Focus();
		previous?.Close();
	}

	/// <summary>
	/// Shows the loading message window after a short delay, to let the user know we are in fact working on it
	/// </summary>
	/// <param name="cancellationToken">token that will cancel when the loading is complete or timed out</param>
	/// <returns>The loading message window, so it may be closed.</returns>
	private static async Task<Window?> ShowLoadingWindow(CancellationToken cancellationToken)
	{
		try
		{
			await Task.Delay(LoadingWindowDelayMilliseconds, cancellationToken);
		}
		catch (TaskCanceledException)
		{
			return null;
		}
		EnsureThemeResources();
		var window = new LoadingWindow();
		window.Show();
		return window;
	}

	private static void ShowExceptionReport(Exception exception)
	{
		EnsureThemeResources();
		var viewModel = new ExceptionViewModel(exception);
		var window = new ExceptionReport();
		viewModel.OnWindowClosed += (_, _) => window.Close();
		window.DataContext = viewModel;
		window.Show();
		window.Focus();
	}

	/// <summary>
	/// Bare-bones exception handler
	/// </summary>
	/// <param name="sender"></param>
	/// <param name="unhandledException"></param>
	private static void CurrentDomainOnUnhandledException(object sender, UnhandledExceptionEventArgs unhandledException)
	{
		ApplicationCancellationToken.Cancel();
		_ = MessageBox.Show(unhandledException.ExceptionObject.ToString());
	}

	private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		ApplicationCancellationToken.Cancel();
		_ = MessageBox.Show(e.Exception.ToString());
	}

	private static void ExitApplication(object? sender, EventArgs args)
	{
		// The notification is still up and exits the app itself when it goes away. Without this, the focus moving to
		// the browser that just started would count as leaving the picker and end the app at once.
		if (launch_notification != null)
			return;

		// After an automatic launch the browser has already started; show the notification, and exit when it closes.
		if (Current is App { ViewModel: { LaunchMessage: { } message } viewModel } app)
		{
			viewModel.LaunchMessage = null;
			if (app.ShowLaunchNotification(message))
				return;
		}

		ApplicationCancellationToken.Cancel();
		StartShutdownWatchdog();

		try
		{
			// Bounded wait so a background task that ignores cancellation cannot block the UI thread forever.
			long_running_processes?.Wait(ShutdownGracePeriod);
		}
		catch (AggregateException)
		{
			// Canceled or faulted background work; we are exiting anyway.
		}
		finally
		{
			Current.Shutdown();
		}
	}

	/// <summary>
	/// Shows a Windows notification that says which browser opened the link. The application exits when it goes away,
	/// or shows the log of this launch when it is clicked. Background work is cancelled now, since nothing needs it
	/// once the browser has started, so the exit that follows does not wait for it.
	/// </summary>
	/// <returns><see langword="true"/> when the notification is shown; otherwise exit right away.</returns>
	private bool ShowLaunchNotification(string message)
	{
		ApplicationCancellationToken.Cancel();
		try
		{
			launch_notification = new LaunchNotification(message, Strings.LaunchNotification_ShowLog);
		}
		catch (Exception exception)
		{
			Logger.LogLaunchNotificationFailed(exception);
			return false;
		}

		// There may be no window now, and the loading window, if it was shown, is about to close.
		ShutdownMode = ShutdownMode.OnExplicitShutdown;
		launch_notification.Expired += OnLaunchNotificationExpired;
		launch_notification.Clicked += OnLaunchNotificationClicked;
		return true;
	}

	private static void OnLaunchNotificationExpired(object? sender, EventArgs e)
	{
		launch_notification = null;
		ExitApplication(sender, e);
	}

	private void OnLaunchNotificationClicked(object? sender, EventArgs e)
	{
		launch_notification = null;
		if (ViewModel == null)
		{
			return;
		}
		Logger.LogLaunchNotificationClicked();
		ViewModel.Feedback.Execute(null);
		ShowWindow(ViewModel, roomForLog: true);
		ShutdownMode = ShutdownMode.OnLastWindowClose;
		shown_window?.Activate();
	}

	/// <summary>
	/// Safety net: never leave a BrowserPicker.exe behind after shutdown was requested.
	/// </summary>
	private static async void StartShutdownWatchdog()
	{
		try
		{
			// ConfigureAwait(false): the dispatcher is shut down by then, so resuming on it would never run.
			await Task.Delay(ShutdownWatchdogTimeout).ConfigureAwait(false);
			Environment.Exit(0);
		}
		catch
		{
			// ignored: an exception escaping an async void method would crash the process
		}
	}

	public ApplicationViewModel? ViewModel { get; }

	/// <summary>The picker or configuration window currently shown by <see cref="ShowWindowForMode"/>.</summary>
	private Window? shown_window;

	/// <summary>The notification shown after an automatic launch, while it is up.</summary>
	private static LaunchNotification? launch_notification;

	public static IServiceProvider Services { get; set; } = null!;

	private static readonly List<ILongRunningProcess> BackgroundTasks = [];
	private static Task? long_running_processes;
}
