using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;
using Microsoft.Extensions.Logging;

namespace BrowserPicker.Windows;

/// <summary>
/// Application configuration backed by a JSON file; implements <see cref="IBrowserPickerConfiguration"/>.
/// Uses %LocalAppData%\BrowserPicker\settings.json when the file exists; otherwise registry-backed config is used.
/// </summary>
public sealed class JsonAppSettings : ModelBase, IBrowserPickerConfiguration
{
	private const double MinWindowWidth = 320;
	private const double MinWindowHeight = 200;
	private const double DefaultConfigWindowWidth = 600;
	private const double DefaultConfigWindowHeight = 450;

	private readonly ILogger<JsonAppSettings> logger;
	private readonly string settings_path;
	private readonly BrowserSorter sorter;
	private bool persist_to_file = true;
	private bool first_time = true;
	private bool always_prompt;
	private bool always_use_defaults = true;
	private bool always_ask_without_default;
	private ForcePickerKeys force_picker_keys;
	private bool ask_on_rule_tie;
	private bool only_count_browsers_on_current_desktop;
	private int url_lookup_timeout_milliseconds = 2000;
	private SerializableSettings.SortOrder sort_by = SerializableSettings.SortOrder.Automatic;
	private bool disable_transparency;
	private double window_opacity = 0.92;
	private bool disable_network_access;
	private bool probe_redirects = true;
	private bool redirects_known_only = true;
	private bool probe_favicons = true;
	private bool favicons_for_defaults = true;
	private bool check_certificate_records = true;
	private bool hide_manual_connection_check;
	private bool skip_connection_check_confirmation;
	private bool lookup_domain_registration;
	private bool lookup_crt_sh;
	private bool lookup_urlhaus;
	private bool auto_close_on_focus_lost = true;
	private string[] url_shorteners = [];
	private bool use_fallback_default;
	private string backup_log = string.Empty;
	private bool auto_size_window = true;
	private bool center_on_primary_monitor;
	private double window_width;
	private double window_height;
	private double config_window_width = 600;
	private double config_window_height = 450;
	private double font_size = 14;
	private ThemeMode theme_mode = ThemeMode.System;
	private ProfileDisplayMode profile_display_mode;
	private bool persist_profile_expansion = true;
	private bool diagnostic_file_logging;
	private bool diagnostic_log_full_urls;
	private int diagnostic_log_retention_days = DiagnosticFileLog.MinRetentionDays;
	private bool open_original_safe_links;

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		WriteIndented = true,
		AllowTrailingCommas = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		// The days of a schedule are easier to edit by hand as names.
		Converters = { new JsonStringEnumConverter<DayOfWeek>() },
	};

	// JsonNode.Parse does not take the serializer options, so comments and trailing commas need these as well.
	private static readonly JsonDocumentOptions JsonDocumentOptions = new()
	{
		AllowTrailingCommas = true,
		CommentHandling = JsonCommentHandling.Skip,
	};
	private static readonly TimeSpan SettingsLockTimeout = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan SettingsReadRetryDelay = TimeSpan.FromMilliseconds(100);
	private static readonly Mutex SettingsFileLock = new(false, "Global\\BrowserPicker.SettingsLock");

	/// <summary>How long the file must be quiet before a change is reloaded; editors often write in several steps.</summary>
	private static readonly TimeSpan ReloadDebounce = TimeSpan.FromMilliseconds(300);

	/// <summary>How many times a reload is retried while the file stays locked or browser discovery is running.</summary>
	private const int MaxReloadRetries = 10;

	/// <summary>The file text this instance last read or wrote. A change event with the same text is our own save.</summary>
	private string? last_synced_text;
	private bool reloading;
	private string? settings_file_error;
	private Task discovery = Task.CompletedTask;
	private readonly Lock watch_lock = new();
	private int watch_count;
	private FileSystemWatcher? watcher;
	private Timer? reload_timer;
	private SynchronizationContext? watch_context;
	private int reload_retries;

	/// <summary>
	/// Full path to the installed-app JSON settings file (%LocalAppData%\BrowserPicker\settings.json).
	/// </summary>
	private static string GetAppDataSettingsFilePath()
	{
		var dir = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			nameof(BrowserPicker)
		);
		return Path.Combine(dir, "settings.json");
	}

	/// <summary>
	/// Full path to the active JSON settings file.
	/// </summary>
	private static string GetSettingsFilePath()
	{
#if BROWSERPICKER_PORTABLE
		return Path.Combine(AppContext.BaseDirectory, "settings.json");
#else
		return GetAppDataSettingsFilePath();
#endif
	}

	/// <summary>
	/// True if the JSON settings file exists; used by DI to choose JSON vs registry backend.
	/// In portable builds, also consider the AppData config as a fallback source.
	/// </summary>
	public static bool SettingsFileExists()
	{
		var settingsPath = GetSettingsFilePath();
		if (File.Exists(settingsPath))
		{
			return true;
		}

#if BROWSERPICKER_PORTABLE
		return File.Exists(GetAppDataSettingsFilePath());
#else
		return false;
#endif
	}

#if BROWSERPICKER_PORTABLE
	private bool TryCopyAppDataSettingsToPortableLocation()
	{
		if (File.Exists(settings_path))
		{
			return false;
		}

		var legacyPath = GetAppDataSettingsFilePath();
		if (!File.Exists(legacyPath))
		{
			return false;
		}

		var dir = Path.GetDirectoryName(settings_path);
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}

		File.Copy(legacyPath, settings_path, overwrite: false);
		logger.LogPortableSettingsCopied(legacyPath, settings_path);
		return true;
	}
#endif

	/// <summary>
	/// Initializes JSON-backed settings. If the JSON file does not exist and <paramref name="migrateFrom"/> is provided,
	/// copies configuration from the registry (or other source) into JSON and uses it as the source of truth.
	/// </summary>
	/// <param name="logger">Logger for configuration operations.</param>
	/// <param name="migrateFrom">When the JSON file does not exist, copy all settings from this source and save to JSON.</param>
	public JsonAppSettings(ILogger<JsonAppSettings> logger, IApplicationSettings? migrateFrom = null)
		: this(logger, GetSettingsFilePath(), migrateFrom) { }

	/// <summary>
	/// Initializes JSON-backed settings stored at <paramref name="settingsPath"/>. Used by tests to work on a temporary file.
	/// </summary>
	internal JsonAppSettings(ILogger<JsonAppSettings> logger, string settingsPath, IApplicationSettings? migrateFrom)
	{
		this.logger = logger;
		settings_path = settingsPath;
		sorter = new BrowserSorter(this);
		BrowserList = [];
		Defaults = [];

#if BROWSERPICKER_PORTABLE
		TryCopyAppDataSettingsToPortableLocation();
#endif

		if (File.Exists(settings_path))
		{
			try
			{
				LoadFromFile();
				persist_to_file = true;
			}
			catch (Exception ex)
			{
				persist_to_file = false;
				settings_file_error = ex.Message;
				this.logger.LogSettingsLoadFailed(ex, settings_path);
			}
		}
		else if (migrateFrom != null)
		{
			MigrateFrom(migrateFrom);
		}

		use_fallback_default = !string.IsNullOrWhiteSpace(
			Defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default)?.Browser
		);

		// When we migrated, UpdateDefaults and AddBrowser already attached handlers; otherwise attach now (e.g. after LoadFromFile).
		var alreadySubscribed = migrateFrom != null;
		if (alreadySubscribed)
		{
			return;
		}

		foreach (var d in Defaults)
		{
			d.PropertyChanged += DefaultSetting_PropertyChanged;
		}
		foreach (var b in BrowserList)
		{
			b.PropertyChanged += Browser_PropertyChanged;
			foreach (var profile in b.Profiles)
				profile.PropertyChanged += Profile_PropertyChanged;
		}
	}

	/// <summary>
	/// Copies configuration from an existing source (e.g. registry) and saves to the JSON file.
	/// </summary>
	private void MigrateFrom(IApplicationSettings source)
	{
		var snapshot = new SerializableSettings(source);
		UpdateSettings(snapshot);
		UpdateSchedules(snapshot.Schedules ?? []);
		UpdateBrowsers(snapshot.BrowserList);
		UpdateDefaults(snapshot.Defaults);
		UpdateKeybindings(snapshot.KeyBindings);
		SaveToFile();
		logger.LogSettingsMigratedFromRegistry(settings_path);
	}

	public bool FirstTime
	{
		get => first_time;
		set
		{
			if (SetProperty(ref first_time, value))
				SaveToFile();
		}
	}
	public bool AlwaysPrompt
	{
		get => always_prompt;
		set
		{
			if (SetProperty(ref always_prompt, value))
				SaveToFile();
		}
	}
	public bool AlwaysUseDefaults
	{
		get => always_use_defaults;
		set
		{
			if (SetProperty(ref always_use_defaults, value))
				SaveToFile();
		}
	}
	public bool AlwaysAskWithoutDefault
	{
		get => always_ask_without_default;
		set
		{
			if (SetProperty(ref always_ask_without_default, value))
				SaveToFile();
			if (value && use_fallback_default)
				UseFallbackDefault = false;
		}
	}
	public bool OnlyCountBrowsersOnCurrentDesktop
	{
		get => only_count_browsers_on_current_desktop;
		set
		{
			if (SetProperty(ref only_count_browsers_on_current_desktop, value))
				SaveToFile();
		}
	}
	public ForcePickerKeys ForcePickerKeys
	{
		get => force_picker_keys;
		set
		{
			if (SetProperty(ref force_picker_keys, value))
				SaveToFile();
		}
	}
	public bool AskOnRuleTie
	{
		get => ask_on_rule_tie;
		set
		{
			if (SetProperty(ref ask_on_rule_tie, value))
				SaveToFile();
		}
	}
	public int UrlLookupTimeoutMilliseconds
	{
		get => url_lookup_timeout_milliseconds;
		set
		{
			if (SetProperty(ref url_lookup_timeout_milliseconds, value))
				SaveToFile();
		}
	}
	public SerializableSettings.SortOrder SortBy
	{
		get => sort_by;
		set
		{
			var normalized = NormalizeSortOrder(value);
			if (!SetProperty(ref sort_by, normalized))
			{
				return;
			}

			OnPropertyChanged(nameof(UseManualOrdering));
			OnPropertyChanged(nameof(UseAutomaticOrdering));
			OnPropertyChanged(nameof(UseAlphabeticalOrdering));
			SaveToFile();
		}
	}

	public bool UseManualOrdering
	{
		get => SortBy == SerializableSettings.SortOrder.Manual;
		set
		{
			if (value)
			{
				SortBy = SerializableSettings.SortOrder.Manual;
			}
		}
	}

	public bool UseAutomaticOrdering
	{
		get => SortBy == SerializableSettings.SortOrder.Automatic;
		set
		{
			if (value)
			{
				SortBy = SerializableSettings.SortOrder.Automatic;
			}
		}
	}

	public bool UseAlphabeticalOrdering
	{
		get => SortBy == SerializableSettings.SortOrder.Alphabetical;
		set
		{
			if (value)
			{
				SortBy = SerializableSettings.SortOrder.Alphabetical;
			}
		}
	}
	public bool DisableTransparency
	{
		get => disable_transparency;
		set
		{
			if (SetProperty(ref disable_transparency, value))
				SaveToFile();
		}
	}
	public double WindowOpacity
	{
		get => window_opacity;
		set
		{
			var rounded = Math.Round(Math.Clamp(value, 0.5, 1.0), 2);
			if (SetProperty(ref window_opacity, rounded))
				SaveToFile();
		}
	}
	public bool DisableNetworkAccess
	{
		get => disable_network_access;
		set
		{
			if (SetProperty(ref disable_network_access, value))
				SaveToFile();
		}
	}
	public bool ProbeRedirects
	{
		get => probe_redirects;
		set
		{
			if (SetProperty(ref probe_redirects, value))
				SaveToFile();
		}
	}
	public bool RedirectsKnownOnly
	{
		get => redirects_known_only;
		set
		{
			if (SetProperty(ref redirects_known_only, value))
				SaveToFile();
		}
	}
	public bool ProbeFavicons
	{
		get => probe_favicons;
		set
		{
			if (SetProperty(ref probe_favicons, value))
				SaveToFile();
		}
	}
	public bool FaviconsForDefaults
	{
		get => favicons_for_defaults;
		set
		{
			if (SetProperty(ref favicons_for_defaults, value))
				SaveToFile();
		}
	}
	public bool CheckCertificateRecords
	{
		get => check_certificate_records;
		set
		{
			if (SetProperty(ref check_certificate_records, value))
				SaveToFile();
		}
	}
	public bool HideManualConnectionCheck
	{
		get => hide_manual_connection_check;
		set
		{
			if (SetProperty(ref hide_manual_connection_check, value))
				SaveToFile();
		}
	}
	public bool SkipConnectionCheckConfirmation
	{
		get => skip_connection_check_confirmation;
		set
		{
			if (SetProperty(ref skip_connection_check_confirmation, value))
				SaveToFile();
		}
	}
	public bool LookupDomainRegistration
	{
		get => lookup_domain_registration;
		set
		{
			if (SetProperty(ref lookup_domain_registration, value))
				SaveToFile();
		}
	}
	public bool LookupCrtSh
	{
		get => lookup_crt_sh;
		set
		{
			if (SetProperty(ref lookup_crt_sh, value))
				SaveToFile();
		}
	}
	public bool LookupUrlhaus
	{
		get => lookup_urlhaus;
		set
		{
			if (SetProperty(ref lookup_urlhaus, value))
				SaveToFile();
		}
	}
	public bool AutoCloseOnFocusLost
	{
		get => auto_close_on_focus_lost;
		set
		{
			if (SetProperty(ref auto_close_on_focus_lost, value))
				SaveToFile();
		}
	}
	public string[] UrlShorteners
	{
		get => url_shorteners;
		set
		{
			if (SetProperty(ref url_shorteners, value))
				SaveToFile();
		}
	}
	public bool AutoSizeWindow
	{
		get => auto_size_window;
		set
		{
			if (SetProperty(ref auto_size_window, value))
				SaveToFile();
		}
	}
	public bool CenterOnPrimaryMonitor
	{
		get => center_on_primary_monitor;
		set
		{
			if (SetProperty(ref center_on_primary_monitor, value))
				SaveToFile();
		}
	}
	public double WindowWidth
	{
		get => window_width;
		set
		{
			var normalized = NormalizeMainWindowDimension(value, MinWindowWidth);
			if (SetProperty(ref window_width, normalized))
				SaveToFile();
		}
	}
	public double WindowHeight
	{
		get => window_height;
		set
		{
			var normalized = NormalizeMainWindowDimension(value, MinWindowHeight);
			if (SetProperty(ref window_height, normalized))
				SaveToFile();
		}
	}
	public double ConfigWindowWidth
	{
		get => config_window_width;
		set
		{
			var normalized = NormalizeConfigWindowDimension(value, MinWindowWidth, DefaultConfigWindowWidth);
			if (SetProperty(ref config_window_width, normalized))
				SaveToFile();
		}
	}
	public double ConfigWindowHeight
	{
		get => config_window_height;
		set
		{
			var normalized = NormalizeConfigWindowDimension(value, MinWindowHeight, DefaultConfigWindowHeight);
			if (SetProperty(ref config_window_height, normalized))
				SaveToFile();
		}
	}
	public double FontSize
	{
		get => font_size;
		set
		{
			if (SetProperty(ref font_size, value))
				SaveToFile();
		}
	}
	public ThemeMode ThemeMode
	{
		get => theme_mode;
		set
		{
			if (SetProperty(ref theme_mode, value))
				SaveToFile();
		}
	}
	public ProfileDisplayMode ProfileDisplayMode
	{
		get => profile_display_mode;
		set
		{
			if (SetProperty(ref profile_display_mode, value))
				SaveToFile();
		}
	}

	public bool PersistProfileExpansion
	{
		get => persist_profile_expansion;
		set
		{
			if (SetProperty(ref persist_profile_expansion, value))
				SaveToFile();
		}
	}

	public bool DiagnosticFileLogging
	{
		get => diagnostic_file_logging;
		set
		{
			if (SetProperty(ref diagnostic_file_logging, value))
				SaveToFile();
		}
	}

	public bool DiagnosticLogFullUrls
	{
		get => diagnostic_log_full_urls;
		set
		{
			if (SetProperty(ref diagnostic_log_full_urls, value))
				SaveToFile();
		}
	}

	public int DiagnosticLogRetentionDays
	{
		get => diagnostic_log_retention_days;
		set
		{
			if (SetProperty(ref diagnostic_log_retention_days, DiagnosticFileLog.ClampRetentionDays(value)))
				SaveToFile();
		}
	}

	public bool OpenOriginalSafeLinks
	{
		get => open_original_safe_links;
		set
		{
			if (SetProperty(ref open_original_safe_links, value))
				SaveToFile();
		}
	}

	public List<BrowserModel> BrowserList { get; }

	public List<DefaultSetting> Defaults { get; }

	public List<RuleSchedule> Schedules { get; } = [];

	public List<KeyBinding> KeyBindings =>
		BrowserList
			.Where(b => !string.IsNullOrEmpty(b.CustomKeyBind))
			.Select(b => new KeyBinding(b.CustomKeyBind, b.Id))
			.ToList();

	public bool UseFallbackDefault
	{
		get => use_fallback_default;
		set
		{
			if (value == use_fallback_default)
				return;
			if (value)
			{
				AlwaysAskWithoutDefault = false;
				use_fallback_default = true;
				if (Defaults.All(d => d.Type != Common.MatchType.Default))
					AddDefault(Common.MatchType.Default, string.Empty, null);
			}
			else
			{
				use_fallback_default = false;
				DefaultBrowser = null;
			}
			OnPropertyChanged();
			SaveToFile();
		}
	}

	public string? DefaultBrowser
	{
		get => Defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default)?.Browser;
		set
		{
			var selection = Defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default);
			if (selection == null && !string.IsNullOrWhiteSpace(value))
			{
				selection = GetDefaultSetting(string.Empty, string.Empty)!;
				selection.Type = Common.MatchType.Default;
				selection.PropertyChanged += DefaultSetting_PropertyChanged;
				Defaults.Add(selection);
			}
			if (selection != null && value != selection.Browser)
			{
				selection.Browser = value;
				use_fallback_default = value != null;
				OnPropertyChanged(nameof(UseFallbackDefault));
			}
			OnPropertyChanged();
			SaveToFile();
		}
	}

	public bool DefaultBrowserPrivateMode
	{
		get => Defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default)?.PrivateMode ?? false;
		set
		{
			var selection = Defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default);
			if (selection == null || selection.PrivateMode == value)
				return;
			// The rule's PropertyChanged handler saves the file.
			selection.PrivateMode = value;
			OnPropertyChanged();
		}
	}

	public void AddBrowser(BrowserModel browser)
	{
		browser.Id = string.IsNullOrEmpty(browser.Id) ? browser.Name : browser.Id;
		foreach (var other in BrowserList.Where(other => other.CustomKeyBind == browser.CustomKeyBind))
			other.CustomKeyBind = string.Empty;
		browser.PropertyChanged += Browser_PropertyChanged;
		foreach (var profile in browser.Profiles)
			profile.PropertyChanged += Profile_PropertyChanged;
		BrowserList.Add(browser);
		logger.LogBrowserAdded(browser.Name);
		OnPropertyChanged(nameof(BrowserList));
		SaveToFile();
	}

	public void PersistBrowser(BrowserModel _) => SaveToFile();

	public void FindBrowsers() => FindBrowsers(CancellationToken.None);

	private void FindBrowsers(CancellationToken cancellationToken)
	{
		foreach (var model in BrowserDiscovery.FindBrowsers())
		{
			if (cancellationToken.IsCancellationRequested)
				return;
			AddOrUpdateBrowserModel(model);
		}
		DiscoverProfiles(cancellationToken);
	}

	private void DiscoverProfiles(CancellationToken cancellationToken = default)
	{
		var changed = false;
		foreach (var browser in BrowserList)
		{
			// Stop early on shutdown, but still save what was merged so far
			if (cancellationToken.IsCancellationRequested)
				break;
			var discovered = BrowserDiscovery.FindProfiles(browser, logger);
			if (discovered == null)
				continue;

			// When containers are disabled for this browser, filter them out so stale-removal clears them
			if (!browser.ContainersEnabled && discovered.Any(p => p.UrlTemplate != null))
				discovered = discovered.Where(p => p.UrlTemplate == null).ToList();

			if (MergeProfiles(browser, discovered))
				changed = true;
		}

		if (changed)
		{
			SaveToFile();
		}
	}

	private bool MergeProfiles(BrowserModel browser, List<BrowserProfile> discovered)
	{
		var changed = false;

		foreach (var profile in discovered)
		{
			var existing = browser.Profiles.FirstOrDefault(p =>
				string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase)
			);

			if (existing != null)
			{
				if (existing.Name != profile.Name)
				{
					existing.Name = profile.Name;
					changed = true;
				}
				if (existing.CommandArgs != profile.CommandArgs)
				{
					existing.CommandArgs = profile.CommandArgs;
					changed = true;
				}
				if (existing.UrlTemplate != profile.UrlTemplate)
				{
					existing.UrlTemplate = profile.UrlTemplate;
					changed = true;
				}
				if (existing.IconColor != profile.IconColor)
				{
					existing.IconColor = profile.IconColor;
					changed = true;
				}
				if (existing.ContainerIcon != profile.ContainerIcon)
				{
					existing.ContainerIcon = profile.ContainerIcon;
					changed = true;
				}
				continue;
			}

			profile.PropertyChanged += Profile_PropertyChanged;
			browser.Profiles.Add(profile);
			changed = true;
		}

		var stale = browser
			.Profiles.Where(p => discovered.All(d => !string.Equals(d.Id, p.Id, StringComparison.OrdinalIgnoreCase)))
			.ToArray();

		foreach (var profile in stale)
		{
			profile.PropertyChanged -= Profile_PropertyChanged;
			browser.Profiles.Remove(profile);
			changed = true;
		}

		// Reorder to match discovery order
		for (var i = 0; i < discovered.Count && i < browser.Profiles.Count; i++)
		{
			var expectedId = discovered[i].Id;
			var currentIdx = browser.Profiles.FindIndex(
				i,
				p => string.Equals(p.Id, expectedId, StringComparison.OrdinalIgnoreCase)
			);
			if (currentIdx <= i)
			{
				continue;
			}

			var item = browser.Profiles[currentIdx];
			browser.Profiles.RemoveAt(currentIdx);
			browser.Profiles.Insert(i, item);
			changed = true;
		}

		return changed;
	}

	private void AddOrUpdateBrowserModel(BrowserModel model)
	{
		var update = BrowserList.FirstOrDefault(m =>
			string.Equals(m.Id, model.Id, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(m.Id, model.Name, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(m.Name, model.Id, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(m.Name, model.Name, StringComparison.OrdinalIgnoreCase)
		);
		if (update != null)
		{
			// Browser_PropertyChanged saves each change, so nothing is written when detection found the same values.
			update.UpdateFromDetection(model);
			return;
		}
		AddBrowser(model);
	}

	public void AddDefault(
		Common.MatchType matchType,
		string pattern,
		string? browser,
		string? profile = null,
		string? sourceApp = null,
		bool privateMode = false
	)
	{
		var setting = GetDefaultSetting(null, browser);
		if (setting == null)
			return;
		setting.Type = matchType;
		setting.Pattern = pattern;
		setting.Profile = profile;
		setting.SourceApp = sourceApp;
		setting.PrivateMode = privateMode;
		setting.PropertyChanged += DefaultSetting_PropertyChanged;
		Defaults.Add(setting);
		logger.LogDefaultSettingAdded(matchType.ToString(), pattern, browser);
		OnPropertyChanged(nameof(Defaults));
		SaveToFile();
	}

	public void AddSchedule(RuleSchedule schedule)
	{
		MakeScheduleIdUnique(schedule);
		schedule.PropertyChanged += Schedule_PropertyChanged;
		Schedules.Add(schedule);
		OnPropertyChanged(nameof(Schedules));
		SaveToFile();
	}

	private void MakeScheduleIdUnique(RuleSchedule schedule)
	{
		var id = schedule.Id;
		for (var number = 2; Schedules.Any(s => s.Id == schedule.Id); number++)
			schedule.Id = $"{id}-{number}";
	}

	public void RemoveSchedule(RuleSchedule schedule)
	{
		if (!Schedules.Remove(schedule))
			return;
		schedule.PropertyChanged -= Schedule_PropertyChanged;
		foreach (var rule in Defaults.Where(d => d.Schedules?.ContainsKey(schedule.Id) == true))
			rule.SetSchedule(schedule.Id, null);
		OnPropertyChanged(nameof(Schedules));
		SaveToFile();
	}

	public Task Start(CancellationToken cancellationToken) =>
		discovery = Task.Run(() => FindBrowsers(cancellationToken), cancellationToken);

	public string BackupLog
	{
		get => backup_log;
		private set => SetProperty(ref backup_log, value);
	}
	public IComparer<BrowserModel> BrowserSorter => sorter;

	public string ExportSettingsJson() => JsonSerializer.Serialize(CreateSerializableSettings(), JsonOptions);

	public void AppendBackupLog(string message)
	{
		BackupLog += $"{message}{Environment.NewLine}";
	}

	public async Task SaveAsync(string fileName)
	{
		try
		{
			await File.WriteAllTextAsync(fileName, ExportSettingsJson());
			AppendBackupLog(string.Format(Strings.Backup_Exported, fileName));
		}
		catch (Exception e)
		{
			AppendBackupLog(string.Format(Strings.Backup_ExportFailed, fileName, e.Message));
		}
	}

	public async Task LoadAsync(string fileName)
	{
		try
		{
			var text = await File.ReadAllTextAsync(fileName);
			TryImportSettingsJson(text, fileName);
		}
		catch (Exception ex)
		{
			AppendBackupLog(string.Format(Strings.Backup_ReadFailed, fileName, ex.Message));
		}
	}

	private static DefaultSetting? GetDefaultSetting(string? key, string? value)
	{
		if (value == null)
			return null;
		var setting = DefaultSetting.Decode(key, value);
		return setting ?? null;
	}

	private void UpdateSettings(SerializableSettings s)
	{
		always_prompt = s.AlwaysPrompt;
		always_use_defaults = s.AlwaysUseDefaults;
		always_ask_without_default = s.AlwaysAskWithoutDefault;
		force_picker_keys = Enum.IsDefined(s.ForcePickerKeys) ? s.ForcePickerKeys : ForcePickerKeys.Alt;
		ask_on_rule_tie = s.AskOnRuleTie;
		only_count_browsers_on_current_desktop = s.OnlyCountBrowsersOnCurrentDesktop;
		url_lookup_timeout_milliseconds = s.UrlLookupTimeoutMilliseconds;
		sort_by = NormalizeSortOrder(s.SortBy);
		disable_transparency = s.DisableTransparency;
		window_opacity = Math.Round(Math.Clamp(s.WindowOpacity, 0.5, 1.0), 2);
		disable_network_access = s.DisableNetworkAccess;
		probe_redirects = s.ProbeRedirects;
		redirects_known_only = s.RedirectsKnownOnly;
		probe_favicons = s.ProbeFavicons;
		favicons_for_defaults = s.FaviconsForDefaults;
		check_certificate_records = s.CheckCertificateRecords;
		hide_manual_connection_check = s.HideManualConnectionCheck;
		skip_connection_check_confirmation = s.SkipConnectionCheckConfirmation;
		lookup_domain_registration = s.LookupDomainRegistration;
		lookup_crt_sh = s.LookupCrtSh;
		lookup_urlhaus = s.LookupUrlhaus;
		auto_close_on_focus_lost = s.AutoCloseOnFocusLost;
		auto_size_window = s.AutoSizeWindow;
		center_on_primary_monitor = s.CenterOnPrimaryMonitor;
		url_shorteners = s.UrlShorteners;
		window_width = NormalizeMainWindowDimension(s.WindowWidth, MinWindowWidth);
		window_height = NormalizeMainWindowDimension(s.WindowHeight, MinWindowHeight);
		config_window_width = NormalizeConfigWindowDimension(
			s.ConfigWindowWidth,
			MinWindowWidth,
			DefaultConfigWindowWidth
		);
		config_window_height = NormalizeConfigWindowDimension(
			s.ConfigWindowHeight,
			MinWindowHeight,
			DefaultConfigWindowHeight
		);
		font_size = s.FontSize > 0 ? s.FontSize : 14;
		theme_mode = s.ThemeMode;
		profile_display_mode = s.ProfileDisplayMode;
		persist_profile_expansion = s.PersistProfileExpansion;
		diagnostic_file_logging = s.DiagnosticFileLogging;
		diagnostic_log_full_urls = s.DiagnosticLogFullUrls;
		diagnostic_log_retention_days = DiagnosticFileLog.ClampRetentionDays(s.DiagnosticLogRetentionDays);
		open_original_safe_links = s.OpenOriginalSafeLinks;
		OnPropertyChanged(nameof(SortBy));
		OnPropertyChanged(nameof(UseAutomaticOrdering));
		OnPropertyChanged(nameof(UseManualOrdering));
		OnPropertyChanged(nameof(UseAlphabeticalOrdering));
		OnPropertyChanged(nameof(AlwaysPrompt));
		OnPropertyChanged(nameof(ForcePickerKeys));
		OnPropertyChanged(nameof(AskOnRuleTie));
		OnPropertyChanged(nameof(AlwaysUseDefaults));
		OnPropertyChanged(nameof(AlwaysAskWithoutDefault));
		OnPropertyChanged(nameof(DisableTransparency));
		OnPropertyChanged(nameof(WindowOpacity));
		OnPropertyChanged(nameof(AutoSizeWindow));
		OnPropertyChanged(nameof(UrlShorteners));
		OnPropertyChanged(nameof(ProfileDisplayMode));
		OnPropertyChanged(nameof(PersistProfileExpansion));
		OnPropertyChanged(nameof(OnlyCountBrowsersOnCurrentDesktop));
		OnPropertyChanged(nameof(DisableNetworkAccess));
		OnPropertyChanged(nameof(UrlLookupTimeoutMilliseconds));
		OnPropertyChanged(nameof(ProbeRedirects));
		OnPropertyChanged(nameof(RedirectsKnownOnly));
		OnPropertyChanged(nameof(ProbeFavicons));
		OnPropertyChanged(nameof(FaviconsForDefaults));
		OnPropertyChanged(nameof(CheckCertificateRecords));
		OnPropertyChanged(nameof(HideManualConnectionCheck));
		OnPropertyChanged(nameof(SkipConnectionCheckConfirmation));
		OnPropertyChanged(nameof(LookupDomainRegistration));
		OnPropertyChanged(nameof(LookupCrtSh));
		OnPropertyChanged(nameof(LookupUrlhaus));
		OnPropertyChanged(nameof(AutoCloseOnFocusLost));
		OnPropertyChanged(nameof(CenterOnPrimaryMonitor));
		OnPropertyChanged(nameof(WindowWidth));
		OnPropertyChanged(nameof(WindowHeight));
		OnPropertyChanged(nameof(ConfigWindowWidth));
		OnPropertyChanged(nameof(ConfigWindowHeight));
		OnPropertyChanged(nameof(FontSize));
		OnPropertyChanged(nameof(ThemeMode));
		OnPropertyChanged(nameof(DiagnosticFileLogging));
		OnPropertyChanged(nameof(DiagnosticLogFullUrls));
		OnPropertyChanged(nameof(DiagnosticLogRetentionDays));
		OnPropertyChanged(nameof(OpenOriginalSafeLinks));
	}

	private void UpdateBrowsers(List<BrowserModel> browserList)
	{
		foreach (var browser in browserList)
		{
			browser.Id = string.IsNullOrEmpty(browser.Id) ? browser.Name : browser.Id;
			var existing = BrowserList.FirstOrDefault(b =>
				!b.Removed && (b.Id == browser.Id || b.Name == browser.Name)
			);
			if (existing == null || existing.Removed)
			{
				AddBrowser(browser);
				continue;
			}
			existing.Name = browser.Name;
			existing.Disabled = browser.Disabled;
			existing.Executable = browser.Executable;
			existing.PrivacyArgs = browser.PrivacyArgs;
			existing.Usage = browser.Usage;
			existing.Command = browser.Command;
			existing.CommandArgs = browser.CommandArgs;
			existing.IconPath = browser.IconPath;
			existing.ManualOrder = browser.ManualOrder;
			existing.ExpandFileUrls = browser.ExpandFileUrls;
			existing.ManualOverride = browser.ManualOverride;
			existing.CustomKeyBind = browser.CustomKeyBind;
			existing.ContainersEnabled = browser.ContainersEnabled;
			MergeProfiles(existing, browser.Profiles);
			ApplyProfilePreferences(existing, browser.Profiles);
		}
		foreach (var b in BrowserList.Where(b => browserList.All(s => s.Id != b.Id && s.Name != b.Name)).ToArray())
		{
			b.Removed = true;
			b.PropertyChanged -= Browser_PropertyChanged;
			BrowserList.Remove(b);
		}
		OnPropertyChanged(nameof(BrowserList));
	}

	/// <summary>
	/// Copies the choices the user made per profile (hidden state and usage) from imported profiles
	/// onto the matching profiles. <see cref="MergeProfiles"/> keeps the existing profile objects and leaves these alone.
	/// </summary>
	private static void ApplyProfilePreferences(BrowserModel browser, List<BrowserProfile> imported)
	{
		foreach (var source in imported)
		{
			var target = browser.Profiles.FirstOrDefault(p =>
				string.Equals(p.Id, source.Id, StringComparison.OrdinalIgnoreCase)
			);
			if (target == null)
				continue;
			target.Disabled = source.Disabled;
			target.Usage = source.Usage;
		}
	}

	private void UpdateSchedules(List<RuleSchedule> schedules)
	{
		foreach (var schedule in Schedules)
			schedule.PropertyChanged -= Schedule_PropertyChanged;
		Schedules.Clear();
		foreach (var schedule in schedules)
		{
			// Either can be left out of a file written by hand.
			schedule.Id = string.IsNullOrEmpty(schedule.Id) ? schedule.Name : schedule.Id;
			schedule.Name = string.IsNullOrEmpty(schedule.Name) ? schedule.Id : schedule.Name;
			MakeScheduleIdUnique(schedule);
			schedule.PropertyChanged += Schedule_PropertyChanged;
			Schedules.Add(schedule);
		}
		OnPropertyChanged(nameof(Schedules));
	}

	private void UpdateDefaults(List<DefaultSetting> defaults)
	{
		var fallback = defaults.FirstOrDefault(d => d.Type == Common.MatchType.Default);
		use_fallback_default = fallback?.Browser != null;
		var fallbackId =
			fallback?.Browser != null
				? BrowserList.FirstOrDefault(b => b.Id == fallback.Browser || b.Name == fallback.Browser)?.Id
					?? fallback.Browser
				: null;
		foreach (var d in Defaults)
		{
			d.PropertyChanged -= DefaultSetting_PropertyChanged;
		}
		Defaults.Clear();
		if (fallbackId != null)
		{
			var def = new DefaultSetting(Common.MatchType.Default, string.Empty, fallbackId)
			{
				PrivateMode = fallback?.PrivateMode ?? false,
			};
			def.PropertyChanged += DefaultSetting_PropertyChanged;
			Defaults.Add(def);
		}
		foreach (var setting in defaults.Where(s => s != fallback))
		{
			var browserId = string.IsNullOrEmpty(setting.Browser)
				? null
				: BrowserList.FirstOrDefault(b => b.Id == setting.Browser || b.Name == setting.Browser)?.Id
					?? setting.Browser;
			var newSetting = new DefaultSetting(setting.Type, setting.Pattern, null, setting.Profile, setting.SourceApp)
			{
				Enabled = setting.Enabled,
				// Drop schedules that no longer exist, so a new one can't take over their rules by using the same id.
				Schedules = setting.Schedules?.Where(s => Schedules.Any(x => x.Id == s.Key)).ToDictionary(),
				PrivateMode = setting.PrivateMode,
				Action = setting.Action,
				Arguments = setting.Arguments,
			};
			newSetting.PropertyChanged += DefaultSetting_PropertyChanged;
			Defaults.Add(newSetting);
			newSetting.Browser = browserId;
		}
		OnPropertyChanged(nameof(Defaults));
		OnPropertyChanged(nameof(UseFallbackDefault));
		OnPropertyChanged(nameof(DefaultBrowser));
		OnPropertyChanged(nameof(DefaultBrowserPrivateMode));
	}

	private void UpdateKeybindings(List<KeyBinding> keyBindings)
	{
		foreach (var binding in keyBindings)
		{
			var browser = BrowserList.FirstOrDefault(b => b.Id == binding.Browser || b.Name == binding.Browser);
			if (browser != null)
				browser.CustomKeyBind = binding.Key;
		}
	}

	private void DefaultSetting_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is DefaultSetting)
			SaveToFile();
	}

	private void Schedule_PropertyChanged(object? sender, PropertyChangedEventArgs e) => SaveToFile();

	private void Browser_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is BrowserModel model && e.PropertyName == nameof(BrowserModel.Removed) && model.Removed)
		{
			model.PropertyChanged -= Browser_PropertyChanged;
			foreach (var profile in model.Profiles)
				profile.PropertyChanged -= Profile_PropertyChanged;
			BrowserList.Remove(model);
			logger.LogBrowserRemoved(model.Name);
			OnPropertyChanged(nameof(BrowserList));
		}
		else if (sender != null)
		{
			SaveToFile();
			if (e.PropertyName == nameof(BrowserModel.ContainersEnabled))
				DiscoverProfiles();
		}
	}

	private void Profile_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		SaveToFile();
	}

	private void LoadFromFile()
	{
		if (!SettingsFileLock.WaitOne(SettingsLockTimeout))
		{
			throw new TimeoutException($"Timed out waiting to read settings file {settings_path}");
		}

		try
		{
			var text = ReadSettingsTextWithRetry();
			last_synced_text = text;
			var settings = DeserializeSettings(text, settings_path, out var upgradedLegacySecurity, out var error);
			if (settings == null)
			{
				persist_to_file = false;
				settings_file_error = error;
				logger.LogSettingsParseFailed(settings_path, error);
				return;
			}

			ApplyImportedSettings(settings);
			persist_to_file = true;
			if (upgradedLegacySecurity)
			{
				WriteSettingsToFileLocked();
			}
		}
		finally
		{
			SettingsFileLock.ReleaseMutex();
		}
	}

	private void SaveToFile()
	{
		// A reload applies the file's own contents, so writing them back would only reformat the user's file.
		if (reloading)
		{
			return;
		}

		if (!persist_to_file)
		{
			logger.LogSettingsSaveSkipped(settings_path);
			return;
		}

		if (!SettingsFileLock.WaitOne(SettingsLockTimeout))
		{
			logger.LogSettingsSaveLockTimeout(settings_path);
			return;
		}

		try
		{
			WriteSettingsToFileLocked();
		}
		catch (Exception ex)
		{
			logger.LogSettingsSaveFailed(ex, settings_path);
		}
		finally
		{
			SettingsFileLock.ReleaseMutex();
		}
	}

	private string ReadSettingsTextWithRetry()
	{
		for (var attempt = 1; ; attempt++)
		{
			try
			{
				// Share write and delete access so reading never makes a text editor's save of the file fail.
				using var stream = new FileStream(
					settings_path,
					FileMode.Open,
					FileAccess.Read,
					FileShare.ReadWrite | FileShare.Delete
				);
				using var reader = new StreamReader(stream);
				return reader.ReadToEnd();
			}
			catch (IOException) when (attempt < 3)
			{
				Thread.Sleep(SettingsReadRetryDelay);
			}
			catch (UnauthorizedAccessException) when (attempt < 3)
			{
				Thread.Sleep(SettingsReadRetryDelay);
			}
		}
	}

	private void WriteSettingsToFileLocked()
	{
		var dir = Path.GetDirectoryName(settings_path);
		if (!string.IsNullOrEmpty(dir))
			Directory.CreateDirectory(dir);

		var tempPath = settings_path + ".tmp";
		var json = ExportSettingsJson();
		File.WriteAllText(tempPath, json);

		if (File.Exists(settings_path))
		{
			File.Replace(tempPath, settings_path, null);
		}
		else
		{
			File.Move(tempPath, settings_path);
		}

		// Remember what we wrote so the change event for our own save is not taken for a hand edit.
		last_synced_text = json;
	}

	/// <summary>
	/// Why the settings file could not be loaded, or <see langword="null"/> when it loaded. While this is set,
	/// changes made in the app are not saved, so a file that is being edited by hand is not overwritten.
	/// </summary>
	public string? SettingsFileError
	{
		get => settings_file_error;
		private set => SetProperty(ref settings_file_error, value);
	}

	/// <summary>
	/// Raised after <see cref="ReloadFromFile"/> applied a changed settings file.
	/// </summary>
	public event EventHandler? SettingsFileReloaded;

	/// <summary>
	/// Reads the settings file and applies it when it changed since this instance last read or wrote it.
	/// The file is never written by a reload. Call on the UI thread, like any other settings change.
	/// </summary>
	public SettingsFileReloadResult ReloadFromFile()
	{
		if (!File.Exists(settings_path))
		{
			return SettingsFileReloadResult.Unchanged;
		}

		if (!SettingsFileLock.WaitOne(SettingsLockTimeout))
		{
			logger.LogSettingsReloadLockTimeout(settings_path);
			return SettingsFileReloadResult.Unavailable;
		}

		try
		{
			string text;
			try
			{
				text = ReadSettingsTextWithRetry();
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				logger.LogSettingsFileNotReadable(ex, settings_path);
				return SettingsFileReloadResult.Unavailable;
			}

			if (text == last_synced_text)
			{
				return SettingsFileReloadResult.Unchanged;
			}

			last_synced_text = text;
			var settings = DeserializeSettings(text, settings_path, out _, out var error);
			if (settings == null)
			{
				// Keep the settings that are in use, and stop saving so the file being edited is not overwritten.
				persist_to_file = false;
				SettingsFileError = error;
				logger.LogSettingsFileInvalid(settings_path, error);
				return SettingsFileReloadResult.Invalid;
			}

			reloading = true;
			try
			{
				ApplyImportedSettings(settings);
			}
			finally
			{
				reloading = false;
			}

			persist_to_file = true;
			SettingsFileError = null;
			logger.LogSettingsReloaded(settings_path);
		}
		finally
		{
			SettingsFileLock.ReleaseMutex();
		}

		SettingsFileReloaded?.Invoke(this, EventArgs.Empty);
		return SettingsFileReloadResult.Reloaded;
	}

	/// <summary>
	/// Starts watching the settings file and reloads it shortly after it changes. Calls nest: each call needs a
	/// matching <see cref="StopWatchingFile"/>. Reloads run on the <see cref="SynchronizationContext"/> of the
	/// first caller, so call this from the UI thread. Also checks once for changes made since the file was read.
	/// </summary>
	public void StartWatchingFile()
	{
		lock (watch_lock)
		{
			if (watch_count++ > 0)
			{
				return;
			}

			watch_context = SynchronizationContext.Current;
			reload_retries = 0;
			reload_timer = new Timer(_ => PostReload(), null, Timeout.Infinite, Timeout.Infinite);
			try
			{
				var directory = Path.GetDirectoryName(settings_path);
				if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
				{
					watcher = new FileSystemWatcher(directory, Path.GetFileName(settings_path))
					{
						NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
					};
					watcher.Changed += OnSettingsFileEvent;
					watcher.Created += OnSettingsFileEvent;
					watcher.Renamed += OnSettingsFileEvent;
					watcher.EnableRaisingEvents = true;
				}
			}
			catch (Exception ex)
			{
				logger.LogSettingsWatchFailed(ex, settings_path);
				watcher?.Dispose();
				watcher = null;
			}

			ScheduleReload(TimeSpan.Zero);
		}
	}

	/// <summary>
	/// Stops watching the settings file once every <see cref="StartWatchingFile"/> call has been matched.
	/// </summary>
	public void StopWatchingFile()
	{
		lock (watch_lock)
		{
			if (watch_count == 0 || --watch_count > 0)
			{
				return;
			}

			watcher?.Dispose();
			watcher = null;
			reload_timer?.Dispose();
			reload_timer = null;
			watch_context = null;
		}
	}

	private void OnSettingsFileEvent(object sender, FileSystemEventArgs e)
	{
		if (!string.Equals(e.FullPath, settings_path, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		lock (watch_lock)
		{
			reload_retries = 0;
			ScheduleReload(ReloadDebounce);
		}
	}

	private void ScheduleReload(TimeSpan delay)
	{
		// Restarting the timer on every event is the debounce: the reload runs once the file has been quiet.
		reload_timer?.Change(delay, Timeout.InfiniteTimeSpan);
	}

	private void PostReload()
	{
		SynchronizationContext? context;
		lock (watch_lock)
		{
			if (reload_timer == null)
			{
				return;
			}

			context = watch_context;
		}

		if (context != null)
		{
			context.Post(_ => RunScheduledReload(), null);
		}
		else
		{
			RunScheduledReload();
		}
	}

	private void RunScheduledReload()
	{
		lock (watch_lock)
		{
			if (reload_timer == null)
			{
				return;
			}

			// Discovery changes the browser list on a background thread; reloading at the same time would race it.
			if (!discovery.IsCompleted)
			{
				RetryReloadLater();
				return;
			}
		}

		SettingsFileReloadResult result;
		try
		{
			result = ReloadFromFile();
		}
		catch (Exception ex)
		{
			logger.LogSettingsReloadFailed(ex, settings_path);
			return;
		}

		if (result == SettingsFileReloadResult.Unavailable)
		{
			lock (watch_lock)
			{
				RetryReloadLater();
			}
		}
	}

	private void RetryReloadLater()
	{
		if (++reload_retries > MaxReloadRetries)
		{
			logger.LogSettingsReloadGaveUp(settings_path);
			return;
		}

		ScheduleReload(ReloadDebounce);
	}

	public void TryImportSettingsJson(string json, string sourceDescription)
	{
		var settings = DeserializeSettings(json, sourceDescription, out _, out var error);
		if (settings == null)
		{
			AppendBackupLog(error);
			return;
		}

		ApplyImportedSettings(settings);
		// The imported profiles and containers are the ones from the machine that exported the file.
		// Discover this machine's again so they replace them. Hidden state and usage carry over where the ids match.
		DiscoverProfiles();
		AppendBackupLog(string.Format(Strings.Backup_Imported, sourceDescription));
		// An import replaces everything, so it may also replace a settings file that could not be loaded.
		persist_to_file = true;
		SettingsFileError = null;
		SaveToFile();
	}

	private SerializableSettings CreateSerializableSettings()
	{
		return new SerializableSettings(this)
		{
			AutoCloseOnFocusLost = auto_close_on_focus_lost,
			Schema = SerializableSettings.JsonSchemaUrl,
		};
	}

	private SerializableSettings? DeserializeSettings(
		string json,
		string sourceDescription,
		out bool upgradedLegacySecurity,
		out string error
	)
	{
		upgradedLegacySecurity = false;
		error = string.Empty;
		try
		{
			var rootNode = JsonNode.Parse(UnwrapJsonDocument(json), documentOptions: JsonDocumentOptions);
			if (rootNode is not JsonObject root)
			{
				error = string.Format(Strings.Backup_ImportNotObject, sourceDescription);
				return null;
			}

			if (!LooksLikeSettingsDocument(root))
			{
				error = string.Format(Strings.Backup_ImportNotSettings, sourceDescription);
				return null;
			}

			RemoveUnreadableSchedules(root);
			var settings = root.Deserialize<SerializableSettings>(JsonOptions);
			if (settings != null)
			{
				upgradedLegacySecurity = SeedLegacySecuritySettings(root, settings);
				return settings;
			}

			error = string.Format(Strings.Backup_ImportNotDeserialized, sourceDescription);
			return null;
		}
		catch (Exception ex)
			when (ex is JsonException or NotSupportedException or InvalidOperationException or FormatException)
		{
			error = string.Format(Strings.Backup_ImportFailed, sourceDescription, ex.Message);
			return null;
		}
	}

	/// <summary>
	/// Leaves out schedules with, for example, a misspelled day, so one mistake doesn't make the whole file unusable.
	/// </summary>
	private void RemoveUnreadableSchedules(JsonObject root)
	{
		if (root[nameof(SerializableSettings.Schedules)] is not JsonArray schedules)
		{
			root.Remove(nameof(SerializableSettings.Schedules));
			return;
		}

		for (var i = schedules.Count - 1; i >= 0; i--)
		{
			JsonException? error = null;
			try
			{
				if (schedules[i].Deserialize<RuleSchedule>(JsonOptions) != null)
				{
					continue;
				}
			}
			catch (JsonException ex)
			{
				error = ex;
			}
			logger.LogSettingsScheduleSkipped(error, i + 1);
			schedules.RemoveAt(i);
		}
	}

	private static bool SeedLegacySecuritySettings(JsonObject root, SerializableSettings settings)
	{
		if (!TryReadBoolean(root, nameof(SerializableSettings.DisableNetworkAccess), out var disableNetworkAccess))
		{
			return false;
		}

		var upgraded = false;
		if (!root.ContainsKey(nameof(SerializableSettings.ProbeRedirects)))
		{
			settings.ProbeRedirects = !disableNetworkAccess;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.RedirectsKnownOnly)))
		{
			settings.RedirectsKnownOnly = true;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.ProbeFavicons)))
		{
			settings.ProbeFavicons = !disableNetworkAccess;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.FaviconsForDefaults)))
		{
			settings.FaviconsForDefaults = true;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.CheckCertificateRecords)))
		{
			settings.CheckCertificateRecords = true;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.HideManualConnectionCheck)))
		{
			settings.HideManualConnectionCheck = false;
			upgraded = true;
		}
		if (!root.ContainsKey(nameof(SerializableSettings.SkipConnectionCheckConfirmation)))
		{
			settings.SkipConnectionCheckConfirmation = false;
			upgraded = true;
		}

		return upgraded;
	}

	private static bool TryReadBoolean(JsonObject root, string propertyName, out bool value)
	{
		value = false;
		return root.TryGetPropertyValue(propertyName, out var node)
			&& node is JsonValue jsonValue
			&& jsonValue.TryGetValue(out value);
	}

	private void ApplyImportedSettings(SerializableSettings settings)
	{
		first_time = settings.FirstTime;
		UpdateSettings(settings);
		// First, because adding the browsers and rules already saves the file, and rules refer to schedules.
		UpdateSchedules(settings.Schedules ?? []);
		UpdateBrowsers(settings.BrowserList);
		UpdateDefaults(settings.Defaults);
		UpdateKeybindings(settings.KeyBindings);
	}

	private static bool LooksLikeSettingsDocument(JsonObject root)
	{
		if (
			root.TryGetPropertyValue("$schema", out var schemaNode)
			&& schemaNode is JsonValue schemaValue
			&& schemaValue.TryGetValue<string>(out var schema)
			&& string.Equals(schema, SerializableSettings.JsonSchemaUrl, StringComparison.OrdinalIgnoreCase)
		)
		{
			return true;
		}

		string[] knownProperties =
		[
			nameof(SerializableSettings.BrowserList),
			nameof(SerializableSettings.Defaults),
			nameof(SerializableSettings.UrlShorteners),
			nameof(SerializableSettings.SortBy),
			nameof(SerializableSettings.AutoSizeWindow),
			nameof(SerializableSettings.AlwaysPrompt),
		];

		return knownProperties.Count(root.ContainsKey) >= 2;
	}

	private static string UnwrapJsonDocument(string text)
	{
		var trimmed = text.Trim();
		if (!trimmed.StartsWith("```", StringComparison.Ordinal))
		{
			return trimmed;
		}

		var firstLineBreak = trimmed.IndexOf('\n');
		var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
		if (firstLineBreak < 0 || lastFence <= firstLineBreak)
		{
			return trimmed;
		}

		return trimmed[(firstLineBreak + 1)..lastFence].Trim();
	}

	private static double NormalizeMainWindowDimension(double value, double minimum)
	{
		if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
		{
			return 0;
		}

		return Math.Max(minimum, Math.Round(value));
	}

	private static double NormalizeConfigWindowDimension(double value, double minimum, double fallback)
	{
		if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
		{
			return fallback;
		}

		return Math.Max(minimum, Math.Round(value));
	}

	private static SerializableSettings.SortOrder NormalizeSortOrder(SerializableSettings.SortOrder value)
	{
		return Enum.IsDefined(value) ? value : SerializableSettings.SortOrder.Automatic;
	}
}
