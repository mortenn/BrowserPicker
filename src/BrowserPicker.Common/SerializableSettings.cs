using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace BrowserPicker.Common;

/// <summary>
/// Serializable snapshot of application settings used for backup/restore and JSON export/import.
/// </summary>
public sealed class SerializableSettings : IApplicationSettings
{
	public const string JsonSchemaUrl =
		"https://cdn.jsdelivr.net/gh/mortenn/BrowserPicker@main/schemas/browserpicker-settings.schema.json";

	/// <summary>
	/// Initializes a new instance by copying from an existing <see cref="IApplicationSettings"/> instance.
	/// Excludes removed browsers, deleted defaults, and key bindings for removed browsers.
	/// </summary>
	/// <param name="applicationSettings">The source settings to copy from.</param>
	public SerializableSettings(IApplicationSettings applicationSettings)
	{
		FirstTime = applicationSettings.FirstTime;
		AlwaysPrompt = applicationSettings.AlwaysPrompt;
		AlwaysUseDefaults = applicationSettings.AlwaysUseDefaults;
		AlwaysAskWithoutDefault = applicationSettings.AlwaysAskWithoutDefault;
		ForcePickerKeys = applicationSettings.ForcePickerKeys;
		AskOnRuleTie = applicationSettings.AskOnRuleTie;
		OnlyCountBrowsersOnCurrentDesktop = applicationSettings.OnlyCountBrowsersOnCurrentDesktop;
		UrlLookupTimeoutMilliseconds = applicationSettings.UrlLookupTimeoutMilliseconds;
		SortBy = applicationSettings.SortBy;
		DisableTransparency = applicationSettings.DisableTransparency;
		WindowOpacity = applicationSettings.WindowOpacity;
		DisableNetworkAccess = applicationSettings.DisableNetworkAccess;
		ProbeRedirects = applicationSettings.ProbeRedirects;
		RedirectsKnownOnly = applicationSettings.RedirectsKnownOnly;
		ProbeFavicons = applicationSettings.ProbeFavicons;
		FaviconsForDefaults = applicationSettings.FaviconsForDefaults;
		CheckCertificateRecords = applicationSettings.CheckCertificateRecords;
		HideManualConnectionCheck = applicationSettings.HideManualConnectionCheck;
		SkipConnectionCheckConfirmation = applicationSettings.SkipConnectionCheckConfirmation;
		LookupDomainRegistration = applicationSettings.LookupDomainRegistration;
		LookupCrtSh = applicationSettings.LookupCrtSh;
		LookupUrlhaus = applicationSettings.LookupUrlhaus;
		UrlShorteners = applicationSettings.UrlShorteners;
		BrowserList = [.. applicationSettings.BrowserList.Where(b => !b.Removed)];
		Defaults = [.. applicationSettings.Defaults.Where(d => !d.Deleted && !string.IsNullOrWhiteSpace(d.Browser))];
		Schedules = applicationSettings.Schedules.Count > 0 ? [.. applicationSettings.Schedules] : null;
		KeyBindings = applicationSettings
			.KeyBindings.Where(kb =>
				applicationSettings.BrowserList.Any(b => (b.Id == kb.Browser || b.Name == kb.Browser) && !b.Removed)
			)
			.ToList();
		AutoSizeWindow = applicationSettings.AutoSizeWindow;
		CenterOnPrimaryMonitor = applicationSettings.CenterOnPrimaryMonitor;
		WindowWidth = applicationSettings.WindowWidth;
		WindowHeight = applicationSettings.WindowHeight;
		ConfigWindowWidth = applicationSettings.ConfigWindowWidth;
		ConfigWindowHeight = applicationSettings.ConfigWindowHeight;
		FontSize = applicationSettings.FontSize;
		ThemeMode = applicationSettings.ThemeMode;
		ProfileDisplayMode = applicationSettings.ProfileDisplayMode;
		PersistProfileExpansion = applicationSettings.PersistProfileExpansion;
		DiagnosticFileLogging = applicationSettings.DiagnosticFileLogging;
		DiagnosticLogFullUrls = applicationSettings.DiagnosticLogFullUrls;
		DiagnosticLogRetentionDays = applicationSettings.DiagnosticLogRetentionDays;
		OpenOriginalSafeLinks = applicationSettings.OpenOriginalSafeLinks;
	}

	/// <summary>
	/// Parameterless constructor for JSON deserialization.
	/// </summary>
	public SerializableSettings() { }

	/// <summary>
	/// URL of the JSON schema describing this document.
	/// </summary>
	[JsonPropertyName("$schema")]
	public string Schema { get; init; } = JsonSchemaUrl;

	/// <inheritdoc />
	public bool FirstTime { get; set; }

	/// <inheritdoc />
	public bool AlwaysPrompt { get; set; }

	/// <inheritdoc />
	public bool AlwaysUseDefaults { get; set; }

	/// <inheritdoc />
	public ForcePickerKeys ForcePickerKeys { get; set; }
	public bool AskOnRuleTie { get; set; }

	/// <inheritdoc />
	public bool AlwaysAskWithoutDefault { get; set; }

	/// <inheritdoc />
	public bool OnlyCountBrowsersOnCurrentDesktop { get; set; }

	/// <inheritdoc />
	public int UrlLookupTimeoutMilliseconds { get; set; }

	/// <inheritdoc />
	public bool DisableTransparency { get; set; }

	/// <inheritdoc />
	public double WindowOpacity { get; set; } = 0.92;

	/// <inheritdoc />
	public bool DisableNetworkAccess { get; set; }

	/// <inheritdoc />
	public bool ProbeRedirects { get; set; } = true;

	/// <inheritdoc />
	public bool RedirectsKnownOnly { get; set; } = true;

	/// <inheritdoc />
	public bool ProbeFavicons { get; set; } = true;

	/// <inheritdoc />
	public bool FaviconsForDefaults { get; set; } = true;

	/// <inheritdoc />
	public bool CheckCertificateRecords { get; set; } = true;

	/// <inheritdoc />
	public bool HideManualConnectionCheck { get; set; }

	/// <inheritdoc />
	public bool SkipConnectionCheckConfirmation { get; set; }

	/// <inheritdoc />
	public bool LookupDomainRegistration { get; set; }

	/// <inheritdoc />
	public bool LookupCrtSh { get; set; }

	/// <inheritdoc />
	public bool LookupUrlhaus { get; set; }

	/// <summary>
	/// When true, the picker closes itself when it loses focus. Defaults to being enabled.
	/// </summary>
	public bool AutoCloseOnFocusLost { get; set; } = true;

	/// <inheritdoc />
	public string[] UrlShorteners { get; set; } = [];

	/// <inheritdoc />
	public List<BrowserModel> BrowserList { get; init; } = [];

	/// <inheritdoc />
	public List<DefaultSetting> Defaults { get; init; } = [];

	/// <inheritdoc cref="IApplicationSettings.Schedules" />
	/// <remarks>Null when there are none, so settings files without schedules don't mention them.</remarks>
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public List<RuleSchedule>? Schedules { get; init; }

	List<RuleSchedule> IApplicationSettings.Schedules => Schedules ?? [];

	/// <inheritdoc />
	public List<KeyBinding> KeyBindings { get; init; } = [];

	/// <inheritdoc />
	public bool AutoSizeWindow { get; set; } = true;

	/// <inheritdoc />
	public bool CenterOnPrimaryMonitor { get; set; }

	/// <inheritdoc />
	public double WindowWidth { get; set; }

	/// <inheritdoc />
	public double WindowHeight { get; set; }

	/// <inheritdoc />
	public double ConfigWindowWidth { get; set; } = 600;

	/// <inheritdoc />
	public double ConfigWindowHeight { get; set; } = 450;

	/// <inheritdoc />
	public double FontSize { get; set; }

	/// <inheritdoc />
	public ThemeMode ThemeMode { get; set; }

	/// <inheritdoc />
	public ProfileDisplayMode ProfileDisplayMode { get; set; }

	/// <inheritdoc />
	public bool PersistProfileExpansion { get; set; } = true;

	/// <inheritdoc />
	public bool DiagnosticFileLogging { get; set; }

	/// <inheritdoc />
	public bool DiagnosticLogFullUrls { get; set; }

	/// <inheritdoc />
	public int DiagnosticLogRetentionDays { get; set; } = DiagnosticFileLog.MinRetentionDays;

	/// <inheritdoc />
	public bool OpenOriginalSafeLinks { get; set; }

	/// <summary>
	/// How to sort the browser list: automatic (by usage), manual, or alphabetical.
	/// </summary>
	public SortOrder SortBy { get; set; }

	/// <inheritdoc />
	[JsonIgnore]
	public bool UseManualOrdering
	{
		get => SortBy == SortOrder.Manual;
		set
		{
			if (value)
			{
				SortBy = SortOrder.Manual;
			}
		}
	}

	/// <inheritdoc />
	[JsonIgnore]
	public bool UseAutomaticOrdering
	{
		get => SortBy == SortOrder.Automatic;
		set
		{
			if (value)
			{
				SortBy = SortOrder.Automatic;
			}
		}
	}

	/// <inheritdoc />
	[JsonIgnore]
	public bool UseAlphabeticalOrdering
	{
		get => SortBy == SortOrder.Alphabetical;
		set
		{
			if (value)
			{
				SortBy = SortOrder.Alphabetical;
			}
		}
	}

	/// <summary>
	/// Defines how the browser list is ordered in the picker UI.
	/// </summary>
	public enum SortOrder
	{
		/// <summary>Order by usage (most used first).</summary>
		Automatic,

		/// <summary>Order by user-defined manual order.</summary>
		Manual,

		/// <summary>Order alphabetically by browser name.</summary>
		Alphabetical,
	}
}
