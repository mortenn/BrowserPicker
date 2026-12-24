using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;
using BrowserPicker.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
#if DEBUG
using JetBrains.Annotations;
#endif

namespace BrowserPicker.UI.ViewModels;

/// <summary>
/// Represents the main view model for the application. Manages application state,
/// configuration, and browser selection behaviour.
/// </summary>
public sealed class ApplicationViewModel : ModelBase
{
	private static ILogger<ApplicationViewModel> Logger =>
		App.Services?.GetService<ILogger<ApplicationViewModel>>() ?? NullLogger<ApplicationViewModel>.Instance;

#if DEBUG
	/// <summary>
	/// Default constructor used for WPF designer support.
	/// Initializes the URL handler, configuration, and sets up default browser choices.
	/// </summary>
	[UsedImplicitly]
	public ApplicationViewModel()
	{
		if (App.Settings is not { } settings)
		{
			var designSettings = ConfigurationViewModel.CreateDesignTimeSettings();
			Url = new UrlHandler(
				NullLogger<UrlHandler>.Instance,
				"https://github.com/mortenn/BrowserPicker",
				designSettings
			);
			force_choice = true;
			Choices = [];
			Configuration = new ConfigurationViewModel(designSettings, this);
			foreach (
				var choice in designSettings
					.BrowserList.OrderBy(b => b, new BrowserSorter(designSettings))
					.Select(b => new BrowserViewModel(b, this))
			)
			{
				Choices.Add(choice);
			}
			designSettings.PropertyChanged += OnSettingsPropertyChanged;
			ApplyAutoCloseOnFocusLostSetting();
			RebuildPickerChoices();
			return;
		}

		Url = new UrlHandler();
		force_choice = true;
		Choices = [];
		Configuration = new ConfigurationViewModel(settings, this);
		settings.PropertyChanged += OnSettingsPropertyChanged;
		foreach (
			var choice in settings
				.BrowserList.OrderBy(b => b, new BrowserSorter(settings))
				.Select(b => new BrowserViewModel(b, this))
		)
		{
			Choices.Add(choice);
		}
		ApplyAutoCloseOnFocusLostSetting();
		RebuildPickerChoices();
	}

	/// <summary>
	/// Alternate constructor primarily meant for WPF designer support.
	/// Initializes URL handler, configuration, and an empty browser choices list.
	/// </summary>
	/// <param name="config">The configuration view model to initialize the application state.</param>
	internal ApplicationViewModel(ConfigurationViewModel config)
	{
		Url = new UrlHandler(
			NullLogger<UrlHandler>.Instance,
			"https://github.com/mortenn/BrowserPicker",
			config.Settings
		);
		force_choice = true;
		Configuration = config;
		Choices = [];
		config.Settings.PropertyChanged += OnSettingsPropertyChanged;
		ApplyAutoCloseOnFocusLostSetting();
		RebuildPickerChoices();
	}
#endif

	/// <summary>
	/// Main constructor for initializing the view model with command-line arguments and application settings.
	/// </summary>
	/// <param name="arguments">Command-line arguments passed to the application.</param>
	/// <param name="settings">Configuration settings for the browser picker.</param>
	public ApplicationViewModel(IReadOnlyCollection<string> arguments, IBrowserPickerConfiguration settings)
	{
		var options = arguments.Where(arg => arg[0] == '/').ToList();
		force_choice = options.Contains("/choose");
		var url = arguments.Except(options).FirstOrDefault();
		// TODO Refactor to use IoC
		Url = new UrlHandler(App.Services.GetRequiredService<ILogger<UrlHandler>>(), url, settings);
		SourceApp = App.SourceApp;
		ConfigurationMode = url == null;
		Choices = [];
		Configuration = new ConfigurationViewModel(settings, this) { ParentViewModel = this };
		settings.PropertyChanged += OnSettingsPropertyChanged;
		var sorter = settings.BrowserSorter ?? new BrowserSorter(settings);
		var choices = settings.BrowserList.OrderBy(m => m, sorter).Select(m => new BrowserViewModel(m, this)).ToList();
		foreach (var choice in choices)
		{
			Choices.Add(choice);
		}
		ApplyAutoCloseOnFocusLostSetting();
		RebuildPickerChoices();
	}

	/// <summary>
	/// Gets the URL handler for the current target URL (resolution, favicon, display).
	/// </summary>
	public UrlHandler Url { get; }

	/// <summary>
	/// Initializes the application state. Handles first-time setup, configuration mode,
	/// and optional automatic browser launch based on URL and settings.
	/// </summary>
	/// <returns><see langword="true"/> when the main window should be shown; otherwise <see langword="false"/>.</returns>
	public bool Initialize()
	{
		// Profile discovery runs as a background task that completes before the picker is shown.
		// Rebuild the picker entries here so profiles discovered after construction appear, notably in
		// flat display mode where the entry list is a flattened snapshot rather than a live binding.
		RefreshDiscoveredProfiles();

		if (Configuration.Settings.FirstTime)
		{
			Configuration.Welcome = true;
			ConfigurationMode = true;
			Configuration.Settings.FirstTime = false;
			return true;
		}

		if (Url.TargetURL == null || Configuration.Settings.AlwaysPrompt || ConfigurationMode || force_choice)
		{
			return true;
		}

		if (IsHeld(Configuration.Settings.ForcePickerKeys))
		{
			Logger.LogForcePickerKeysHeld(Configuration.Settings.ForcePickerKeys);
			return true;
		}

		var (start, profile, privateMode, reason, arguments) = GetBrowserToLaunch(
			Url.UnderlyingTargetURL ?? Url.TargetURL,
			SourceApp
		);
		Logger.LogAutomationChoice(start?.Model.Name);
		Logger.LogUrlDecision(
			Url.TargetURL,
			Common.SourceApp.Display(SourceApp),
			Url.UnderlyingTargetURL ?? Url.TargetURL,
			last_match_description,
			start?.Model.Name
				?? (reason == AutomaticLaunchReason.DoNothing ? "(none, link ignored)" : "(none, picker shown)"),
			profile?.Name ?? "(none)"
		);

#if DEBUG
		if (Debugger.IsAttached && start != null)
		{
			Debug.WriteLine($"Skipping launch of browser {start.Model.Name} due to debugger being attached");
			return true;
		}
#endif
		if (reason == AutomaticLaunchReason.DoNothing)
		{
			// No window and no browser: the link is ignored. A launch ends the app in BrowserViewModel; here
			// nothing else does, so shut down now or the process keeps running without a window.
			OnShutdown?.Invoke(this, EventArgs.Empty);
			return false;
		}
		if (start == null)
		{
			return true;
		}

		// Logged at Information so the Feedback log shows why no picker appeared (see #321).
		Logger.LogOpeningWithoutPicker(start.Model.Name, Describe(reason));
		start.LaunchWithProfile(privateMode, profile, arguments);
		return false;
	}

	/// <summary>
	/// True when the chosen keys are held as the link opens. Key combinations must match exactly, so Alt+Shift
	/// does not count as Alt and holding the Windows key cancels any of them. The lock keys only need to be on.
	/// </summary>
	private static bool IsHeld(ForcePickerKeys keys) =>
		keys switch
		{
			ForcePickerKeys.CapsLock when Keyboard.IsKeyToggled(Key.CapsLock) => true,
			ForcePickerKeys.NumLock when Keyboard.IsKeyToggled(Key.NumLock) => true,
			ForcePickerKeys.ScrollLock when Keyboard.IsKeyToggled(Key.Scroll) => true,
			ForcePickerKeys.Alt when Keyboard.Modifiers == ModifierKeys.Alt => true,
			ForcePickerKeys.CtrlShift when Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) => true,
			ForcePickerKeys.CtrlAlt when Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) => true,
			ForcePickerKeys.AltShift when Keyboard.Modifiers == (ModifierKeys.Alt | ModifierKeys.Shift) => true,
			_ => false,
		};

	/// <summary>
	/// Determines and retrieves the appropriate browser (and optional profile) to launch based on the provided URL.
	/// </summary>
	/// <param name="targetUrl">The URL to match against browser rules and settings.</param>
	/// <param name="sourceApp">Process name of the app that opened the link, or null when it is unknown.</param>
	/// <returns>
	/// The browser view model and optional profile to launch, whether to open it in private mode, why it was chosen
	/// and the rule's extra arguments; or nulls and why the picker should be shown, with
	/// <see cref="AutomaticLaunchReason.DoNothing"/> when the link should be ignored instead.
	/// </returns>
	internal (
		BrowserViewModel? Browser,
		BrowserProfile? Profile,
		bool PrivateMode,
		AutomaticLaunchReason Reason,
		string? Arguments
	) GetBrowserToLaunch(string? targetUrl, string? sourceApp)
	{
		Logger.LogAutomationInputs(
			targetUrl,
			Common.SourceApp.Display(sourceApp),
			Configuration.Settings.AlwaysPrompt,
			Configuration.Settings.AlwaysUseDefaults,
			Configuration.Settings.AlwaysAskWithoutDefault,
			Configuration.Settings.UseFallbackDefault,
			Configuration.Settings.DefaultBrowser
		);
		if (Configuration.Settings.AlwaysPrompt)
		{
			Logger.LogAutomationAlwaysPrompt();
			return (null, null, false, AutomaticLaunchReason.AlwaysPrompt, null);
		}
		var match = GetBrowserToLaunchForUrl(targetUrl, sourceApp);
		if (match.Tie || match.Action == RuleAction.ShowPicker)
		{
			var reason = match.Tie ? AutomaticLaunchReason.RulesTie : AutomaticLaunchReason.RuleShowsPicker;
			return (null, null, false, reason, null);
		}
		if (match.Action == RuleAction.DoNothing)
		{
			return (null, null, false, AutomaticLaunchReason.DoNothing, null);
		}
		var browser = ResolveBrowser(match.BrowserKey, includeDisabled: false);
		var profile = ResolveProfile(browser, match.ProfileId);
		Logger.LogAutomationBrowserSelected(browser?.Model.Name, browser?.IsRunning);
		if (browser != null && (Configuration.Settings.AlwaysUseDefaults || browser.IsRunning))
		{
			Logger.LogAutomationUsingConfiguredBrowser(
				browser.Model.Name,
				Configuration.Settings.AlwaysUseDefaults,
				browser.IsRunning
			);
			var privateMode = DefaultSetting.LaunchesPrivate(match.PrivateMode, browser.Model);
			if (match.PrivateMode && !privateMode)
			{
				Logger.LogAutomationPrivateModeUnavailable(browser.Model.Name);
			}
			return (browser, profile, privateMode, match.Source, match.Arguments);
		}
		if (browser != null)
		{
			Logger.LogAutomationSkippingConfiguredBrowser(
				browser.Model.Name,
				Configuration.Settings.AlwaysUseDefaults,
				browser.IsRunning
			);
			last_browser_problem = RuleBrowserProblem.NotRunning;
		}
		if (browser is null && Configuration.Settings.AlwaysAskWithoutDefault)
		{
			Logger.LogAutomationAlwaysPromptWithoutDefaults();
			return (null, null, false, AutomaticLaunchReason.AskWithoutDefault, null);
		}

		var active = Choices.Where(b => b is { IsRunning: true, Model.Disabled: false }).ToList();
		Logger.LogAutomationRunningCount(active.Count);
		Logger.LogAutomationRunningBrowsers(string.Join(", ", active.Select(b => $"{b.Model.Name}({b.Model.Id})")));
		if (active.Count == 0)
		{
			return (null, null, false, AutomaticLaunchReason.NoBrowserRunning, null);
		}
		if (active.Count > 1)
		{
			return (null, null, false, AutomaticLaunchReason.SeveralBrowsersRunning, null);
		}

		Logger.LogAutomationSingleRunningBrowser(active[0].Model.Name);
		return (active[0], null, false, AutomaticLaunchReason.OnlyRunningBrowser, null);
	}

	private static string Describe(AutomaticLaunchReason reason) =>
		reason switch
		{
			AutomaticLaunchReason.Rule => "a rule on the Defaults tab matches this URL.",
			AutomaticLaunchReason.Fallback => "no rule matches, and it is the fallback browser in Behaviour.",
			AutomaticLaunchReason.OnlyRunningBrowser => "no rule matches, and it is the only running browser. "
				+ "Turn on \"Always ask when no default is matching URL\" in Behaviour to be asked instead.",
			_ => "unknown reason.",
		};

	/// <summary>
	/// Matches the given URL against configured rules to determine the preferred browser and profile for the URL.
	/// </summary>
	/// <param name="targetUrl">The URL to evaluate against browser rules.</param>
	/// <param name="sourceApp">Process name of the app that opened the link, or null when it is unknown.</param>
	/// <returns>
	/// The match with the id of an enabled browser as <see cref="RuleDecision.BrowserKey"/>, or
	/// <see cref="RuleDecision.None"/> if none is found, with <see cref="RuleDecision.Tie"/> set when rules tie.
	/// </returns>
	private RuleDecision GetBrowserToLaunchForUrl(string? targetUrl, string? sourceApp)
	{
		var match = MatchBrowserKeyForUrl(targetUrl, sourceApp);
		if (match.Action != RuleAction.Open || string.IsNullOrWhiteSpace(match.BrowserKey))
		{
			return RuleDecision.None with { Action = match.Action, Tie = match.Tie };
		}

		var resolved = ResolveBrowser(match.BrowserKey, includeDisabled: true);
		Logger.LogAutomationResolvedBrowser(
			match.BrowserKey,
			resolved?.Model.Id,
			resolved?.Model.Name,
			resolved?.Model.Disabled,
			resolved?.Model.Removed
		);
		last_browser_problem = resolved switch
		{
			null => RuleBrowserProblem.NotListed,
			{ Model.Disabled: true } => RuleBrowserProblem.Disabled,
			_ => RuleBrowserProblem.None,
		};

		return resolved is { Model: { Disabled: false, Removed: false } }
			? match with
			{
				BrowserKey = resolved.Model.Id,
			}
			: RuleDecision.None;
	}

	/// <summary>
	/// Matches the given URL against configured rules and returns the configured browser key and optional profile,
	/// even when that browser is currently disabled, and whether the rule asks for private mode.
	/// </summary>
	internal (string? BrowserKey, string? ProfileId, bool PrivateMode, RuleAction Action) GetMatchedBrowserKeyForUrl(
		string? targetUrl,
		string? sourceApp
	)
	{
		var match = MatchBrowserKeyForUrl(targetUrl, sourceApp);
		return (match.BrowserKey, match.ProfileId, match.PrivateMode, match.Action);
	}

	/// <summary>
	/// Explains where a link would go and why, for the Test defaults tab. Makes the same decision as when a link is
	/// opened, but opens nothing and does not use the network.
	/// </summary>
	/// <param name="url">The link to explain, before jump pages are unwrapped.</param>
	/// <param name="sourceApp">Normalised process name of the app that opens the link, or null when it is unknown.</param>
	internal LinkExplanation ExplainLink(string? url, string? sourceApp)
	{
		var addresses = UrlHandler.UnwrapJumpPages(url);
		var targetUrl = addresses.LastOrDefault();
		// Matched separately first, because the decision skips the rules when the picker is always shown.
		var match = MatchBrowserKeyForUrl(targetUrl, sourceApp);
		var (browser, profile, privateMode, reason, arguments) = GetBrowserToLaunch(targetUrl, sourceApp);
		var settings = Configuration.Settings;
		return new LinkExplanation
		{
			Addresses = addresses,
			IsShortLink =
				Uri.TryCreate(targetUrl, UriKind.Absolute, out var uri)
				&& settings.UrlShorteners.Any(s => UrlHandler.IsSameOrSubdomain(uri.Host, s)),
			ExpandsShortLinks = settings.ProbeRedirects,
			MayRedirect =
				settings is { ProbeRedirects: true, RedirectsKnownOnly: false }
				&& (uri?.Scheme == Uri.UriSchemeHttp || uri?.Scheme == Uri.UriSchemeHttps),
			OpensOriginalSafeLink =
				settings.OpenOriginalSafeLinks && addresses.SkipLast(1).Any(UrlHandler.IsSafeLinksPage),
			SourceApp = sourceApp,
			Matches = last_matches,
			Browsers = [.. Choices.Select(choice => choice.Model)],
			BrowserKey = match.BrowserKey,
			BrowserProblem = last_browser_problem,
			Reason = reason,
			Browser = browser?.Model,
			Profile = profile,
			PrivateMode = privateMode,
			AsksForPrivateMode = match.PrivateMode,
			Arguments = arguments,
		};
	}

	/// <summary>
	/// What the rules decided for a link.
	/// </summary>
	/// <param name="BrowserKey">The browser id or display name to open, or null when no rule or fallback applies.</param>
	/// <param name="ProfileId">Optional profile id to open the browser with.</param>
	/// <param name="PrivateMode">True when the matching rule or the fallback browser asks for private mode.</param>
	/// <param name="Source">Whether a rule or the fallback browser chose the browser.</param>
	/// <param name="Action">What the matching rule does with the link.</param>
	/// <param name="Arguments">The matching rule's extra command-line arguments, if any.</param>
	/// <param name="Tie">
	/// True when <see cref="IApplicationSettings.AskOnRuleTie"/> is set and the longest match of the winning group is a
	/// tie between different targets; no browser is returned then.
	/// </param>
	private readonly record struct RuleDecision(
		string? BrowserKey,
		string? ProfileId,
		bool PrivateMode,
		AutomaticLaunchReason Source,
		RuleAction Action = RuleAction.Open,
		string? Arguments = null,
		bool Tie = false
	)
	{
		public static RuleDecision None => new(null, null, false, AutomaticLaunchReason.None);
	}

	private RuleDecision MatchBrowserKeyForUrl(string? targetUrl, string? sourceApp)
	{
		last_match_description = "no rule";
		last_matches = [];
		last_browser_problem = RuleBrowserProblem.None;
		if (Configuration.Settings.Defaults.Count <= 0 || string.IsNullOrWhiteSpace(targetUrl))
		{
			Logger.LogAutomationNoDefaultsConfigured();
			return RuleDecision.None;
		}

		Uri url;
		try
		{
			url = new Uri(targetUrl);
		}
		catch (UriFormatException)
		{
			Logger.LogAutomationInvalidUrl(targetUrl);
			return RuleDecision.None;
		}
		// Rules with a source app come first, because they are more specific to this link; within each group the
		// longest URL match wins, and equal matches keep the order of the rules (OrderBy is stable).
		var auto = Configuration
			.Settings.Defaults.Select(rule => (Rule: rule, MatchLength: rule.MatchLength(url, sourceApp)))
			.Where(match => match.MatchLength > 0)
			.OrderByDescending(match => match.Rule.HasSourceApp)
			.ThenByDescending(match => match.MatchLength)
			.ToList();

		Logger.LogAutomationMatchesFound(auto.Count);
		last_matches = auto;
		foreach (var match in auto)
		{
			Logger.LogAutomationMatchCandidate(
				match.Rule.Type.ToString(),
				match.Rule.Pattern,
				match.Rule.SourceApp ?? "(any)",
				match.Rule.Browser,
				match.MatchLength
			);
		}

		string? matchedKey = null;
		string? matchedProfile = null;
		var matchedPrivate = false;
		string? matchedArguments = null;
		string? matchedSource = null;
		if (
			Configuration.Settings.AskOnRuleTie
			&& IsRuleTie(auto, key => ResolveBrowser(key, includeDisabled: true)?.Model.Id ?? key)
		)
		{
			Logger.LogAutomationRuleTie();
			last_match_description = "rules tie";
			return RuleDecision.None with { Tie = true };
		}
		if (auto.Count > 0)
		{
			var best = auto[0].Rule;
			if (best.Action != RuleAction.Open)
			{
				var rule = best.HasSourceApp
					? $"{best.Type} '{best.Pattern}' from app '{best.SourceApp}'"
					: $"{best.Type} '{best.Pattern}'";
				if (best.Action == RuleAction.DoNothing)
				{
					Logger.LogAutomationRuleDoNothing(rule);
					last_match_description = $"rule {rule} (do nothing)";
				}
				else
				{
					Logger.LogAutomationRuleShowPicker(rule);
					last_match_description = $"rule {rule} (show picker)";
				}
				return RuleDecision.None with { Source = AutomaticLaunchReason.Rule, Action = best.Action };
			}
			matchedKey = best.Browser;
			matchedArguments = best.Arguments;
			matchedProfile = best.Profile;
			matchedPrivate = best.PrivateMode;
			matchedSource = "rule";
			last_match_description = best.HasSourceApp
				? $"rule {best.Type} '{best.Pattern}' from app '{best.SourceApp}'"
				: $"rule {best.Type} '{best.Pattern}'";
			if (best.PrivateMode)
			{
				last_match_description += " (private mode)";
			}
		}
		else if (
			Configuration.Settings.UseFallbackDefault
			&& !string.IsNullOrWhiteSpace(Configuration.Settings.DefaultBrowser)
		)
		{
			matchedKey = Configuration.Settings.DefaultBrowser;
			matchedPrivate = Configuration.Settings.DefaultBrowserPrivateMode;
			matchedSource = "fallback";
			last_match_description = matchedPrivate
				? "fallback default browser (private mode)"
				: "fallback default browser";
		}

		Logger.LogAutomationMatchedKey(matchedKey, matchedSource ?? "none");
		var source = matchedSource switch
		{
			"rule" => AutomaticLaunchReason.Rule,
			"fallback" => AutomaticLaunchReason.Fallback,
			_ => AutomaticLaunchReason.None,
		};
		return new RuleDecision(matchedKey, matchedProfile, matchedPrivate, source, Arguments: matchedArguments);
	}

	/// <summary>
	/// Returns true when the longest match in the winning group is shared by two or more rules that point to
	/// different browsers or profiles, differ in <see cref="DefaultSetting.PrivateMode"/>, or do different things with
	/// the link (<see cref="DefaultSetting.Action"/>, <see cref="DefaultSetting.Arguments"/>), whatever their match
	/// type. Rules that agree on all of these are not a tie; rules that don't open a browser are compared by their
	/// action only. The fallback (<see cref="MatchType.Default"/>) rule is not counted. Only the group that wins by
	/// precedence can tie: when a rule with a source app matches, rules without one are not counted, however long
	/// their match.
	/// </summary>
	/// <param name="matches">The rules that match the link, with their match length.</param>
	/// <param name="resolveBrowser">
	/// Maps a rule's browser (an id or a display name) to the browser it opens, so rules naming the same browser
	/// differently are not a tie.
	/// </param>
	private static bool IsRuleTie(
		List<(DefaultSetting Rule, int MatchLength)> matches,
		Func<string?, string?> resolveBrowser
	)
	{
		var sourceAppGroup = matches.Any(m => m.Rule.HasSourceApp);
		var rules = matches
			.Where(m => m.Rule.HasSourceApp == sourceAppGroup && m.Rule.Type != MatchType.Default)
			.ToList();
		if (rules.Count < 2)
		{
			return false;
		}
		var longest = rules.Max(m => m.MatchLength);
		return rules
				.Where(m => m.MatchLength == longest)
				// Profile ids are compared without case, as when the profile is resolved at launch.
				// Rules that don't open a browser are compared by their action only.
				.Select(m =>
					m.Rule.Action != RuleAction.Open
						? (Action: m.Rule.Action, Browser: null, Profile: null, PrivateMode: false, Arguments: null)
						: (
							Action: m.Rule.Action,
							Browser: resolveBrowser(m.Rule.Browser),
							Profile: string.IsNullOrEmpty(m.Rule.Profile) ? null : m.Rule.Profile.ToUpperInvariant(),
							m.Rule.PrivateMode,
							m.Rule.Arguments
						)
				)
				.Distinct()
				.Count() > 1;
	}

	private BrowserViewModel? ResolveBrowser(string? browserKey, bool includeDisabled)
	{
		if (string.IsNullOrWhiteSpace(browserKey))
		{
			return null;
		}

		return Choices.FirstOrDefault(c =>
			(includeDisabled || !c.Model.Disabled)
			&& !c.Model.Removed
			&& (c.Model.Id == browserKey || c.Model.Name == browserKey)
		);
	}

	private static BrowserProfile? ResolveProfile(BrowserViewModel? browser, string? profileId)
	{
		if (browser == null || string.IsNullOrWhiteSpace(profileId))
		{
			return null;
		}

		return browser.Model.Profiles.FirstOrDefault(p =>
			!p.Disabled && string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase)
		);
	}

	/// <summary>
	/// Toggles the application's configuration mode state.
	/// </summary>
	public ICommand Configure => new DelegateCommand(() => ConfigurationMode = !ConfigurationMode);

	/// <summary>
	/// Opens configuration mode directly on the feedback tab.
	/// </summary>
	public ICommand Feedback => new DelegateCommand(OpenFeedback);

	/// <summary>
	/// Closes the application by triggering the shutdown event.
	/// </summary>
	public ICommand Exit => new DelegateCommand(() => OnShutdown?.Invoke(this, EventArgs.Empty));

	/// <summary>
	/// Copies the currently targeted URL to the system clipboard.
	/// </summary>
	public ICommand CopyUrl => new DelegateCommand(PerformCopyUrl);

	/// <summary>
	/// Opens the URL editor, allowing the user to modify the currently targeted URL.
	/// </summary>
	public ICommand Edit => new DelegateCommand(OpenURLEditor);

	/// <summary>
	/// Runs an explicit TLS/certificate check for the current HTTPS URL.
	/// </summary>
	public ICommand CheckConnection =>
		check_connection ??= new DelegateCommand(OpenConnectionCheckWindow, CanCheckConnection);

	public ConnectionCheckIndicatorState ConnectionCheckState
	{
		get => connection_check_state;
		private set
		{
			if (SetProperty(ref connection_check_state, value))
			{
				OnPropertyChanged(nameof(ConnectionCheckToolTip));
			}
		}
	}

	public string ConnectionCheckToolTip =>
		ConnectionCheckState switch
		{
			ConnectionCheckIndicatorState.Good => Strings.ConnectionCheck_ToolTipPassed,
			ConnectionCheckIndicatorState.Warning => Strings.ConnectionCheck_ToolTipWarnings,
			ConnectionCheckIndicatorState.Error => Strings.ConnectionCheck_ToolTipProblems,
			ConnectionCheckIndicatorState.Unresolved => Strings.ConnectionCheck_ToolTipUnresolved,
			_ => Strings.ConnectionCheck_ToolTipDefault,
		};

	/// <summary>
	/// Gets the view model responsible for managing application configuration settings.
	/// Provides access to user preferences and saved browser configurations.
	/// </summary>
	public ConfigurationViewModel Configuration { get; }

	/// <summary>
	/// Gets the list of browsers presented to the user.
	/// Allowing the user to select a browser based on specific criteria or preferences.
	/// </summary>
	public ObservableCollection<BrowserViewModel> Choices { get; }

	/// <summary>
	/// Picker UI items: <see cref="BrowserViewModel"/> rows, or in flat profile mode one <see cref="BrowserProfileViewModel"/> per profile.
	/// </summary>
	public ObservableCollection<object> PickerChoices { get; } = [];

	/// <summary>
	/// Gets or sets a value indicating whether the application is in configuration mode.
	/// Configuration mode displays settings and bypasses automatic browser selection during startup.
	/// </summary>
	public bool ConfigurationMode
	{
		get => configuration_mode;
		set { SetProperty(ref configuration_mode, value); }
	}

	/// <summary>
	/// Gets or sets a value indicating whether the targeted URL has been successfully copied to the clipboard.
	/// Used to indicate the url was copied in the View.
	/// </summary>
	public bool Copied
	{
		get => copied;
		set => SetProperty(ref copied, value);
	}

	/// <summary>
	/// Gets or sets a value indicating whether the Alt key is pressed, signalling the users intent to activate privacy mode.
	/// </summary>
	public bool AltPressed
	{
		get => alt_pressed;
		set => SetProperty(ref alt_pressed, value);
	}

	/// <summary>
	/// Toggles whether this picker window stays open when it loses focus.
	/// </summary>
	public DelegateCommand PinWindow => new(() => Pinned = !Pinned);

	/// <summary>
	/// Gets or sets a value indicating whether the main application window is pinned.
	/// When pinned, the application bypasses certain automatic shutdown conditions.
	/// </summary>
	public bool Pinned
	{
		get => pinned;
		private set => SetProperty(ref pinned, value);
	}

	/// <summary>
	/// Event triggered to initiate application shutdown.
	/// It is wired to the <see cref="App.ExitApplication" /> method to terminate the application.
	/// </summary>
	public EventHandler? OnShutdown;

	/// <summary>
	/// Performs application shutdown when the main window becomes inactive,
	/// unless specific conditions like configuration mode or pinning are met.
	/// </summary>
	public void OnDeactivated()
	{
		if (!ConfigurationMode && !Debugger.IsAttached && Configuration.AutoCloseOnFocusLost && !Pinned)
		{
			OnShutdown?.Invoke(this, EventArgs.Empty);
		}
	}

	internal void ApplyAutoCloseOnFocusLostSetting()
	{
		OnPropertyChanged(nameof(Pinned));
	}

	private void OpenFeedback()
	{
		Configuration.ShowFeedbackTab();
		ConfigurationMode = true;
	}

	/// <summary>
	/// Copies the underlying target URL to the clipboard in a thread-safe manner.
	/// </summary>
	private void PerformCopyUrl()
	{
		try
		{
			if (Url.UnderlyingTargetURL == null)
			{
				return;
			}
			var thread = new Thread(() => Clipboard.SetText(Url.UnderlyingTargetURL));
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			Copied = true;
		}
		catch
		{
			// ignored
		}
	}

	/// <summary>
	/// Opens the editor for the current URL, preparing it for user modifications.
	/// </summary>
	private void OpenURLEditor()
	{
		var editor = new UrlEditor(Url.UnderlyingTargetURL) { Owner = Application.Current?.MainWindow };
		if (editor.ShowDialog() == true)
		{
			Url.UnderlyingTargetURL = editor.EditedUrl;
			ConnectionCheckState = ConnectionCheckIndicatorState.NotScanned;
			check_connection?.RaiseCanExecuteChanged();
		}
	}

	private bool CanCheckConnection()
	{
		return !Configuration.Settings.HideManualConnectionCheck
			&& !string.IsNullOrWhiteSpace(Url.UnderlyingTargetURL ?? Url.TargetURL);
	}

	private void OpenConnectionCheckWindow()
	{
		ConnectionCheckViewModel viewModel;
		if (Configuration.Settings.DisableNetworkAccess)
		{
			viewModel = new ConnectionCheckViewModel(Strings.ConnectionCheck_NetworkDisabled);
		}
		else if (
			!TlsCertificateSummary.TryCreateTarget(
				Url.UnderlyingTargetURL ?? Url.TargetURL,
				out var uri,
				out var errorMessage
			)
		)
		{
			viewModel = new ConnectionCheckViewModel(errorMessage);
		}
		else
		{
			viewModel = new ConnectionCheckViewModel(
				uri,
				Configuration.Settings.CheckCertificateRecords,
				Configuration.Settings.SkipConnectionCheckConfirmation,
				GetExternalLookups()
			);
		}

		var window = new ConnectionCheckWindow(viewModel) { Owner = Application.Current?.MainWindow };
		window.ShowDialog();
		if (viewModel.ResultState != ConnectionCheckIndicatorState.NotScanned)
		{
			ConnectionCheckState = viewModel.ResultState;
		}
	}

	/// <summary>
	/// The opt-in third-party lookups that run with a manual connection check.
	/// </summary>
	private List<IExternalLookup> GetExternalLookups()
	{
		var lookups = new List<IExternalLookup>();
		if (Configuration.Settings.LookupDomainRegistration)
		{
			lookups.Add(new RdapDomainLookup());
		}
		if (Configuration.Settings.LookupCrtSh)
		{
			lookups.Add(new CertificateHistoryLookup());
		}
		if (Configuration.Settings.LookupUrlhaus)
		{
			lookups.Add(new UrlhausLookup(Windows.UrlhausAuthKey.Read));
		}
		return lookups;
	}

	/// <summary>
	/// Reorders the list of browser choices based on the user's settings.
	/// </summary>
	internal void RefreshChoices()
	{
		var newOrder = Choices.OrderBy(c => c.Model, Configuration.Settings.BrowserSorter).ToArray();
		Choices.Clear();
		foreach (var choice in newOrder)
		{
			Choices.Add(choice);
		}
		RebuildPickerChoices();
	}

	/// <summary>
	/// Discards cached profile view models on every choice and rebuilds the picker entries, so profiles
	/// found by asynchronous discovery after construction are reflected (important for flat display mode,
	/// whose entry list is a one-time snapshot rather than a live binding).
	/// </summary>
	internal void RefreshDiscoveredProfiles()
	{
		foreach (var choice in Choices)
		{
			choice.InvalidateProfileCache();
		}

		RebuildPickerChoices();
	}

	/// <summary>
	/// Rebuilds <see cref="PickerChoices"/> from <see cref="Choices"/> using <see cref="IApplicationSettings.ProfileDisplayMode"/>
	/// and sort mode (flat + automatic sorts parent row and profiles together by usage).
	/// </summary>
	internal void RebuildPickerChoices()
	{
		PickerChoices.Clear();
		var mode = Configuration.Settings.ProfileDisplayMode;
		var sortBy = Configuration.Settings.SortBy;

		if (mode != ProfileDisplayMode.Flat)
		{
			foreach (var choice in Choices.Where(c => !c.Model.Removed))
			{
				PickerChoices.Add(choice);
			}

			return;
		}

		switch (sortBy)
		{
			case SerializableSettings.SortOrder.Automatic:
			{
				foreach (
					var e in Choices
						.Where(c => !c.Model.Removed)
						.SelectMany(ExpandFlatAutomaticRow)
						.OrderByDescending(x => x.Usage)
						.ThenBy(x => x.BrowserIdx)
						.ThenBy(x => x.Kind)
						.ThenBy(x => x.Tie, StringComparer.OrdinalIgnoreCase)
				)
				{
					PickerChoices.Add(e.Item);
				}

				return;
			}
			case SerializableSettings.SortOrder.Alphabetical:
			{
				foreach (
					var e in Choices
						.Where(c => !c.Model.Removed)
						.SelectMany(ExpandFlatAlphabeticalRow)
						.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
						.ThenBy(x => x.BrowserIdx)
						.ThenBy(x => x.Kind)
				)
				{
					PickerChoices.Add(e.Item);
				}

				return;
			}
			case SerializableSettings.SortOrder.Manual:
			default:
			{
				foreach (var choice in Choices.Where(c => !c.Model.Removed))
				{
					if (choice is { HasProfiles: true, Model.Disabled: false })
					{
						PickerChoices.Add(choice);
						foreach (var profileVm in choice.ProfileViewModels)
						{
							PickerChoices.Add(profileVm);
						}
					}
					else
					{
						PickerChoices.Add(choice);
					}
				}

				return;
			}
		}

		static IEnumerable<(object Item, int Usage, int BrowserIdx, int Kind, string Tie)> ExpandFlatAutomaticRow(
			BrowserViewModel choice,
			int browserIdx
		)
		{
			if (choice is { HasProfiles: true, Model.Disabled: false })
			{
				yield return (choice, ParentLaunchUsage(choice.Model), browserIdx, 0, choice.Model.Name);
				foreach (var pvm in choice.ProfileViewModels)
				{
					yield return (pvm, pvm.Model.Usage, browserIdx, 1, pvm.FlatDisplayName);
				}
			}
			else
			{
				yield return (choice, choice.Model.Usage, browserIdx, 0, choice.Model.Name);
			}
		}

		static IEnumerable<(object Item, string Name, int BrowserIdx, int Kind)> ExpandFlatAlphabeticalRow(
			BrowserViewModel choice,
			int browserIdx
		)
		{
			if (choice is { HasProfiles: true, Model.Disabled: false })
			{
				yield return (choice, choice.Model.Name, browserIdx, 0);
				foreach (var pvm in choice.ProfileViewModels)
				{
					yield return (pvm, pvm.FlatDisplayName, browserIdx, 1);
				}
			}
			else
			{
				yield return (choice, choice.Model.Name, browserIdx, 0);
			}
		}
	}

	/// <summary>
	/// Launches without a profile increment <see cref="BrowserModel.Usage"/> only; profile launches also increment
	/// <see cref="BrowserProfile.Usage"/>, so this yields how often the user picked the parent row.
	/// </summary>
	private static int ParentLaunchUsage(BrowserModel model) =>
		Math.Max(0, model.Usage - model.Profiles.Sum(p => p.Usage));

	private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (
			e.PropertyName
			is nameof(IApplicationSettings.ProbeFavicons)
				or nameof(IApplicationSettings.FaviconsForDefaults)
				or nameof(IApplicationSettings.Defaults)
		)
		{
			RefreshCurrentUrlFavicon();
		}

		if (e.PropertyName is nameof(IApplicationSettings.ProfileDisplayMode) or nameof(IApplicationSettings.SortBy))
		{
			RebuildPickerChoices();
		}

		if (e.PropertyName == nameof(IApplicationSettings.HideManualConnectionCheck))
		{
			check_connection?.RaiseCanExecuteChanged();
		}
	}

	private async void RefreshCurrentUrlFavicon()
	{
		try
		{
			using var timeout = new CancellationTokenSource(Configuration.Settings.UrlLookupTimeoutMilliseconds);
			await Url.RefreshFavicon(Configuration.Settings, timeout.Token);
		}
		catch (TaskCanceledException)
		{
			// ignored
		}
	}

	/// <summary>
	/// Process name of the app that owned the foreground window when Browser Picker started, or null when unknown.
	/// Rules with a source app condition are matched against it.
	/// </summary>
	public string? SourceApp { get; }

	private bool configuration_mode;
	private string last_match_description = "not evaluated";
	private bool alt_pressed;

	// What the last decision saw, for ExplainLink.
	private IReadOnlyList<(DefaultSetting Rule, int MatchLength)> last_matches = [];
	private RuleBrowserProblem last_browser_problem;

	private readonly bool force_choice;
	private bool pinned;
	private bool copied;
	private ConnectionCheckIndicatorState connection_check_state;
	private DelegateCommand? check_connection;
}
