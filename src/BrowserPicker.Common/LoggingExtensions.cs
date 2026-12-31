using System;
using System.Net;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Common;

/// <summary>
/// Source-generated logging extension methods for BrowserPicker components.
/// </summary>
public static partial class LoggingExtensions
{
	[LoggerMessage(EventId = 1001, Level = LogLevel.Debug, Message = "Application launched with arguments: {Args}")]
	public static partial void LogApplicationLaunched(this ILogger logger, string args);

	[LoggerMessage(EventId = 1041, Level = LogLevel.Debug, Message = "Source app: {SourceApp}")]
	public static partial void LogSourceApp(this ILogger logger, string sourceApp);

	[LoggerMessage(EventId = 1002, Level = LogLevel.Debug, Message = "Requested URL: {URL}")]
	public static partial void LogRequestedUrl(this ILogger logger, string? url);

	[LoggerMessage(EventId = 1003, Level = LogLevel.Debug, Message = "Network access is disabled: {Flag}")]
	public static partial void LogNetworkAccessDisabled(this ILogger logger, bool flag);

	[LoggerMessage(EventId = 1004, Level = LogLevel.Information, Message = "Browser added: {BrowserName}")]
	public static partial void LogBrowserAdded(this ILogger logger, string browserName);

	[LoggerMessage(EventId = 1005, Level = LogLevel.Information, Message = "Browser removed: {BrowserName}")]
	public static partial void LogBrowserRemoved(this ILogger logger, string browserName);

	[LoggerMessage(
		EventId = 1006,
		Level = LogLevel.Information,
		Message = "Default setting added: MatchType - {MatchType}, Pattern - {Pattern}, Browser - {Browser}"
	)]
	public static partial void LogDefaultSettingAdded(
		this ILogger logger,
		string matchType,
		string pattern,
		string? browser
	);

	[LoggerMessage(EventId = 1007, Level = LogLevel.Debug, Message = "Jump URL detected: {JumpUrl}")]
	public static partial void LogJumpUrl(this ILogger logger, Uri jumpUrl);

	[LoggerMessage(EventId = 1008, Level = LogLevel.Debug, Message = "Shortened URL detected: {ShortenedUrl}")]
	public static partial void LogShortenedUrl(this ILogger logger, string shortenedUrl);

	[LoggerMessage(EventId = 1009, Level = LogLevel.Debug, Message = "Failed to load favicon: {StatusCode}")]
	public static partial void LogFaviconFailed(this ILogger logger, HttpStatusCode statusCode);

	[LoggerMessage(EventId = 1030, Level = LogLevel.Debug, Message = "Background favicon lookup failed")]
	public static partial void LogFaviconBackgroundFailed(this ILogger logger, Exception exception);

	[LoggerMessage(EventId = 1010, Level = LogLevel.Debug, Message = "Trying default favicon")]
	public static partial void LogDefaultFavicon(this ILogger logger);

	[LoggerMessage(EventId = 1011, Level = LogLevel.Debug, Message = "Favicon could not be determined")]
	public static partial void LogFaviconNotFound(this ILogger logger);

	[LoggerMessage(EventId = 1012, Level = LogLevel.Debug, Message = "Favicon successfully loaded from URL: {Url}")]
	public static partial void LogFaviconLoaded(this ILogger logger, string url);

	[LoggerMessage(EventId = 1013, Level = LogLevel.Debug, Message = "Favicon found with URL: {Url}")]
	public static partial void LogFaviconFound(this ILogger logger, string url);

	[LoggerMessage(
		EventId = 1014,
		Level = LogLevel.Debug,
		Message = "Lookup of configured defaults returned browser: {Choice}"
	)]
	public static partial void LogAutomationChoice(this ILogger logger, string? choice);

	[LoggerMessage(EventId = 1015, Level = LogLevel.Debug, Message = "Configured to always ask for browser choice")]
	public static partial void LogAutomationAlwaysPrompt(this ILogger logger);

	[LoggerMessage(
		EventId = 1016,
		Level = LogLevel.Information,
		Message = "Browser {BrowserName} was selected, running is: {IsRunning}"
	)]
	public static partial void LogAutomationBrowserSelected(this ILogger logger, string? browserName, bool? isRunning);

	[LoggerMessage(EventId = 1017, Level = LogLevel.Debug, Message = "No defaults found, always prompt enabled")]
	public static partial void LogAutomationAlwaysPromptWithoutDefaults(this ILogger logger);

	[LoggerMessage(EventId = 1018, Level = LogLevel.Debug, Message = "Found {Count} running browsers")]
	public static partial void LogAutomationRunningCount(this ILogger logger, int count);

	[LoggerMessage(EventId = 1019, Level = LogLevel.Debug, Message = "No browser defaults configured")]
	public static partial void LogAutomationNoDefaultsConfigured(this ILogger logger);

	[LoggerMessage(EventId = 1020, Level = LogLevel.Information, Message = "{Count} configured defaults match the URL")]
	public static partial void LogAutomationMatchesFound(this ILogger logger, int count);

	[LoggerMessage(
		EventId = 1021,
		Level = LogLevel.Debug,
		Message = "Automation inputs: Url={Url}, SourceApp={SourceApp}, AlwaysPrompt={AlwaysPrompt}, AlwaysUseDefaults={AlwaysUseDefaults}, AlwaysAskWithoutDefault={AlwaysAskWithoutDefault}, UseFallbackDefault={UseFallbackDefault}, FallbackBrowser={FallbackBrowser}"
	)]
	public static partial void LogAutomationInputs(
		this ILogger logger,
		string? url,
		string sourceApp,
		bool alwaysPrompt,
		bool alwaysUseDefaults,
		bool alwaysAskWithoutDefault,
		bool useFallbackDefault,
		string? fallbackBrowser
	);

	[LoggerMessage(
		EventId = 1022,
		Level = LogLevel.Debug,
		Message = "Default candidate: Type={MatchType}, Pattern={Pattern}, SourceApp={SourceApp}, Browser={Browser}, MatchLength={MatchLength}"
	)]
	public static partial void LogAutomationMatchCandidate(
		this ILogger logger,
		string matchType,
		string? pattern,
		string sourceApp,
		string? browser,
		int matchLength
	);

	[LoggerMessage(
		EventId = 1023,
		Level = LogLevel.Debug,
		Message = "Chosen default browser key: {MatchedKey} ({Source})"
	)]
	public static partial void LogAutomationMatchedKey(this ILogger logger, string? matchedKey, string source);

	[LoggerMessage(
		EventId = 1024,
		Level = LogLevel.Debug,
		Message = "Resolved browser key {MatchedKey} to browser Id={BrowserId}, Name={BrowserName}, Disabled={Disabled}, Removed={Removed}"
	)]
	public static partial void LogAutomationResolvedBrowser(
		this ILogger logger,
		string? matchedKey,
		string? browserId,
		string? browserName,
		bool? disabled,
		bool? removed
	);

	[LoggerMessage(
		EventId = 1025,
		Level = LogLevel.Debug,
		Message = "Configured browser {BrowserName} will be used. AlwaysUseDefaults={AlwaysUseDefaults}, IsRunning={IsRunning}"
	)]
	public static partial void LogAutomationUsingConfiguredBrowser(
		this ILogger logger,
		string? browserName,
		bool alwaysUseDefaults,
		bool? isRunning
	);

	[LoggerMessage(
		EventId = 1026,
		Level = LogLevel.Debug,
		Message = "Configured browser {BrowserName} will not be used. AlwaysUseDefaults={AlwaysUseDefaults}, IsRunning={IsRunning}"
	)]
	public static partial void LogAutomationSkippingConfiguredBrowser(
		this ILogger logger,
		string? browserName,
		bool alwaysUseDefaults,
		bool? isRunning
	);

	[LoggerMessage(
		EventId = 1027,
		Level = LogLevel.Debug,
		Message = "Running browsers considered for fallback: {Browsers}"
	)]
	public static partial void LogAutomationRunningBrowsers(this ILogger logger, string browsers);

	[LoggerMessage(
		EventId = 1028,
		Level = LogLevel.Debug,
		Message = "Returning single running browser fallback: {BrowserName}"
	)]
	public static partial void LogAutomationSingleRunningBrowser(this ILogger logger, string? browserName);

	[LoggerMessage(
		EventId = 1034,
		Level = LogLevel.Information,
		Message = "Rules tie for the longest match and point to different browsers or profiles; showing the picker"
	)]
	public static partial void LogAutomationRuleTie(this ILogger logger);

	[LoggerMessage(
		EventId = 1051,
		Level = LogLevel.Information,
		Message = "Ignoring the link: the matching rule {Rule} is set to do nothing"
	)]
	public static partial void LogAutomationRuleDoNothing(this ILogger logger, string rule);

	[LoggerMessage(
		EventId = 1052,
		Level = LogLevel.Information,
		Message = "Showing the picker: the matching rule {Rule} is set to show the picker"
	)]
	public static partial void LogAutomationRuleShowPicker(this ILogger logger, string rule);

	[LoggerMessage(
		EventId = 1040,
		Level = LogLevel.Information,
		Message = "Opening the link in {BrowserName} without showing the picker: {Reason}"
	)]
	public static partial void LogOpeningWithoutPicker(this ILogger logger, string browserName, string reason);

	[LoggerMessage(
		EventId = 1050,
		Level = LogLevel.Warning,
		Message = "Could not check which virtual desktop browser windows are on; browsers on every desktop count as running"
	)]
	public static partial void LogVirtualDesktopCheckUnavailable(this ILogger logger, Exception? exception);

	[LoggerMessage(
		EventId = 1042,
		Level = LogLevel.Information,
		Message = "Showing the picker because the force-picker keys ({Keys}) were held when the link opened"
	)]
	public static partial void LogForcePickerKeysHeld(this ILogger logger, ForcePickerKeys keys);

	[LoggerMessage(
		EventId = 1048,
		Level = LogLevel.Warning,
		Message = "The matching rule asks for private mode, but {BrowserName} has no private mode arguments; opening it normally"
	)]
	public static partial void LogAutomationPrivateModeUnavailable(this ILogger logger, string browserName);

	[LoggerMessage(EventId = 1029, Level = LogLevel.Debug, Message = "Target URL is not a valid absolute Uri: {Url}")]
	public static partial void LogAutomationInvalidUrl(this ILogger logger, string? url);

	[LoggerMessage(
		EventId = 1033,
		Level = LogLevel.Debug,
		Message = "URL decision: received {ReceivedUrl} from {SourceApp}, evaluated {EvaluatedUrl}, matched {Match}, browser {Browser}, profile {Profile}"
	)]
	public static partial void LogUrlDecision(
		this ILogger logger,
		string? receivedUrl,
		string sourceApp,
		string? evaluatedUrl,
		string match,
		string browser,
		string profile
	);

	[LoggerMessage(
		EventId = 1031,
		Level = LogLevel.Debug,
		Message = "Launching {Browser} (profile {Profile}): {Command} {Arguments}"
	)]
	public static partial void LogBrowserLaunching(
		this ILogger logger,
		string browser,
		string profile,
		string command,
		string arguments
	);

	[LoggerMessage(EventId = 1032, Level = LogLevel.Error, Message = "Failed to launch {Browser}: {Command}")]
	public static partial void LogBrowserLaunchFailed(
		this ILogger logger,
		Exception exception,
		string browser,
		string command
	);

	[LoggerMessage(
		EventId = 1053,
		Level = LogLevel.Information,
		Message = "Keeping the link instead of following it to {Url}: {Reason}"
	)]
	public static partial void LogLinkTargetNotFollowed(this ILogger logger, string url, string reason);

	[LoggerMessage(EventId = 1054, Level = LogLevel.Warning, Message = "Did not open the link in {Browser}: {Reason}")]
	public static partial void LogUrlRejected(this ILogger logger, string browser, string reason);

	[LoggerMessage(
		EventId = 1055,
		Level = LogLevel.Debug,
		Message = "Skipping settings save for {Path} because the file could not be loaded"
	)]
	public static partial void LogSettingsSaveSkipped(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1056,
		Level = LogLevel.Debug,
		Message = "Timed out waiting to reload settings from {Path}"
	)]
	public static partial void LogSettingsReloadLockTimeout(this ILogger logger, string path);

	[LoggerMessage(EventId = 1057, Level = LogLevel.Debug, Message = "Settings file {Path} is not readable yet")]
	public static partial void LogSettingsFileNotReadable(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1058,
		Level = LogLevel.Warning,
		Message = "Settings file {Path} has errors and was not reloaded: {Error}"
	)]
	public static partial void LogSettingsFileInvalid(this ILogger logger, string path, string error);

	[LoggerMessage(EventId = 1059, Level = LogLevel.Information, Message = "Reloaded settings after {Path} changed")]
	public static partial void LogSettingsReloaded(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1060,
		Level = LogLevel.Warning,
		Message = "Unable to watch settings file {Path} for changes"
	)]
	public static partial void LogSettingsWatchFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(EventId = 1061, Level = LogLevel.Warning, Message = "Failed to reload settings from {Path}")]
	public static partial void LogSettingsReloadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1062,
		Level = LogLevel.Warning,
		Message = "Gave up reloading settings from {Path}; the next change will try again"
	)]
	public static partial void LogSettingsReloadGaveUp(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1063,
		Level = LogLevel.Information,
		Message = "Portable browser registration check completed with {Result}. {Detail}"
	)]
	public static partial void LogPortableRegistrationChecked(this ILogger logger, Enum result, string? detail);

	[LoggerMessage(
		EventId = 1064,
		Level = LogLevel.Information,
		Message = "Copied portable settings fallback from {Source} to {Destination}"
	)]
	public static partial void LogPortableSettingsCopied(this ILogger logger, string source, string destination);

	[LoggerMessage(
		EventId = 1065,
		Level = LogLevel.Warning,
		Message = "Failed to load settings from {Path}; using defaults"
	)]
	public static partial void LogSettingsLoadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1066,
		Level = LogLevel.Information,
		Message = "Migrated configuration from registry to {Path}"
	)]
	public static partial void LogSettingsMigratedFromRegistry(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1067,
		Level = LogLevel.Warning,
		Message = "Failed to parse settings from {Path}; keeping in-memory defaults without persisting: {Error}"
	)]
	public static partial void LogSettingsParseFailed(this ILogger logger, string path, string error);

	[LoggerMessage(EventId = 1068, Level = LogLevel.Warning, Message = "Timed out waiting to save settings to {Path}")]
	public static partial void LogSettingsSaveLockTimeout(this ILogger logger, string path);

	[LoggerMessage(EventId = 1069, Level = LogLevel.Warning, Message = "Failed to save settings to {Path}")]
	public static partial void LogSettingsSaveFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(EventId = 1070, Level = LogLevel.Debug, Message = "Chromium User Data directory not found: {Path}")]
	public static partial void LogChromiumUserDataNotFound(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1071,
		Level = LogLevel.Debug,
		Message = "Only {Count} Chromium profile(s) found, no profile selection needed"
	)]
	public static partial void LogChromiumSingleProfile(this ILogger logger, int count);

	[LoggerMessage(EventId = 1072, Level = LogLevel.Debug, Message = "Discovered Chromium profile: {Id} ({Name})")]
	public static partial void LogChromiumProfileDiscovered(this ILogger logger, string id, string name);

	[LoggerMessage(EventId = 1073, Level = LogLevel.Debug, Message = "Chromium Local State not found: {Path}")]
	public static partial void LogChromiumLocalStateNotFound(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1074,
		Level = LogLevel.Debug,
		Message = "Skipping Local State file larger than {Limit} bytes ({Size} bytes): {Path}"
	)]
	public static partial void LogChromiumLocalStateTooLarge(this ILogger logger, long limit, long size, string path);

	[LoggerMessage(EventId = 1075, Level = LogLevel.Debug, Message = "Could not read profiles from {Path}")]
	public static partial void LogChromiumProfilesReadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1076,
		Level = LogLevel.Debug,
		Message = "Skipping Preferences file larger than {Limit} bytes ({Size} bytes): {Path}"
	)]
	public static partial void LogChromiumPreferencesTooLarge(this ILogger logger, long limit, long size, string path);

	[LoggerMessage(EventId = 1077, Level = LogLevel.Debug, Message = "Could not read profile name from {Path}")]
	public static partial void LogChromiumProfileNameReadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(EventId = 1078, Level = LogLevel.Debug, Message = "Firefox data directory not found: {Path}")]
	public static partial void LogFirefoxDataDirectoryNotFound(this ILogger logger, string path);

	[LoggerMessage(EventId = 1079, Level = LogLevel.Debug, Message = "profiles.ini not found at {Path}")]
	public static partial void LogFirefoxProfilesIniNotFound(this ILogger logger, string path);

	[LoggerMessage(
		EventId = 1080,
		Level = LogLevel.Debug,
		Message = "Could not determine active Firefox profile for {Exe}"
	)]
	public static partial void LogFirefoxActiveProfileUnknown(this ILogger logger, string? exe);

	[LoggerMessage(EventId = 1081, Level = LogLevel.Debug, Message = "Could not read profiles.ini at {Path}")]
	public static partial void LogFirefoxProfilesIniReadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1082,
		Level = LogLevel.Debug,
		Message = "Matched Firefox profile {Name} to installation {Dir}"
	)]
	public static partial void LogFirefoxProfileMatchedInstallation(this ILogger logger, string name, string dir);

	[LoggerMessage(EventId = 1083, Level = LogLevel.Debug, Message = "Could not read compatibility.ini at {Path}")]
	public static partial void LogFirefoxCompatibilityIniReadFailed(
		this ILogger logger,
		Exception exception,
		string path
	);

	[LoggerMessage(
		EventId = 1084,
		Level = LogLevel.Debug,
		Message = "Ignoring Firefox profile {Name}: last used by Firefox {Version}, before dedicated profiles"
	)]
	public static partial void LogFirefoxLegacyProfileIgnored(this ILogger logger, string name, int? version);

	[LoggerMessage(
		EventId = 1085,
		Level = LogLevel.Debug,
		Message = "No compatibility.ini match for {Exe}, falling back to {Path}"
	)]
	public static partial void LogFirefoxFallbackProfile(this ILogger logger, string? exe, string path);

	[LoggerMessage(
		EventId = 1086,
		Level = LogLevel.Debug,
		Message = "Several Firefox profiles are installation defaults; launching each with -P"
	)]
	public static partial void LogFirefoxSeveralInstallDefaults(this ILogger logger);

	[LoggerMessage(
		EventId = 1087,
		Level = LogLevel.Debug,
		Message = "Discovered Firefox profile: {Name} (default={IsDefault})"
	)]
	public static partial void LogFirefoxProfileDiscovered(this ILogger logger, string name, bool isDefault);

	[LoggerMessage(
		EventId = 1088,
		Level = LogLevel.Debug,
		Message = "Discovered Firefox container: {Name} (color={Color}, icon={Icon})"
	)]
	public static partial void LogFirefoxContainerDiscovered(
		this ILogger logger,
		string name,
		string? color,
		string? icon
	);

	[LoggerMessage(EventId = 1089, Level = LogLevel.Debug, Message = "Could not read containers.json at {Path}")]
	public static partial void LogFirefoxContainersReadFailed(this ILogger logger, Exception exception, string path);

	[LoggerMessage(
		EventId = 1095,
		Level = LogLevel.Debug,
		Message = "Showing a notification that the link opened in {Browser} (profile {Profile})"
	)]
	public static partial void LogLaunchNotification(this ILogger logger, string browser, string? profile);

	[LoggerMessage(
		EventId = 1096,
		Level = LogLevel.Warning,
		Message = "Could not show the notification after opening the link; exiting without it"
	)]
	public static partial void LogLaunchNotificationFailed(this ILogger logger, Exception exception);

	[LoggerMessage(
		EventId = 1097,
		Level = LogLevel.Debug,
		Message = "The notification was clicked; showing the log of this launch"
	)]
	public static partial void LogLaunchNotificationClicked(this ILogger logger);
}
