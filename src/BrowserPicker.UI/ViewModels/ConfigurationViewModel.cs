using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;
using BrowserPicker.UI.SecurityProfiles;
using BrowserPicker.UI.Views;
using BrowserPicker.Windows;
using Microsoft.Win32;
#if DEBUG
using System.Threading.Tasks;
using JetBrains.Annotations;
#endif

namespace BrowserPicker.UI.ViewModels;

/// <summary>
/// Represents the view model for configuring browser behaviour and default settings
/// in the BrowserPicker application.
/// </summary>
public sealed class ConfigurationViewModel : ModelBase
{
#if DEBUG
	/// <summary>
	/// Initializes a new instance of the <see cref="ConfigurationViewModel"/> class for the WPF designer with design-time data.
	/// </summary>
	[UsedImplicitly]
	public ConfigurationViewModel()
	{
		Settings = CreateDesignTimeSettings();
		Welcome = true;
		foreach (var setting in Settings.Defaults.Where(d => d.Type != MatchType.Default))
		{
			Defaults.Add(setting);
		}

		ParentViewModel = new ApplicationViewModel(this) { ConfigurationMode = true };
		var choices = Settings
			.BrowserList.OrderBy(v => v, new BrowserSorter(Settings))
			.Select(m => new BrowserViewModel(m, ParentViewModel));
		foreach (var choice in choices)
		{
			ParentViewModel.Choices.Add(choice);
		}
		Schedules = new SchedulesViewModel(Settings, ParentViewModel.Choices);
		test_defaults_url = ParentViewModel.Url.UnderlyingTargetURL ?? ParentViewModel.Url.TargetURL;
		test_defaults_source_app = ParentViewModel.SourceApp;
	}

	internal static IBrowserPickerConfiguration CreateDesignTimeSettings()
	{
		return new DesignTimeSettings
		{
			Defaults =
			[
				new DefaultSetting(MatchType.Hostname, "github.com", Firefox.Instance.Name)
				{
					Schedules = new Dictionary<string, bool> { ["office-hours"] = false },
				},
				new DefaultSetting(MatchType.Prefix, "https://gitlab.com", Edge.Instance.Name),
				new DefaultSetting(MatchType.Regex, @"runsafe\.no\/[0-9a-f]+$", InternetExplorer.Instance.Name),
				new DefaultSetting(MatchType.Hostname, "gitlab.com", OperaStable.Instance.Name),
				new DefaultSetting(MatchType.Hostname, "microsoft.com", MicrosoftEdge.Instance.Name, "Profile 1"),
				new DefaultSetting(MatchType.Default, "", Firefox.Instance.Name),
			],
			Schedules =
			[
				new RuleSchedule
				{
					Id = "office-hours",
					Name = "Office hours",
					Days = [DayOfWeek.Monday, DayOfWeek.Tuesday],
					From = new TimeOnly(9, 0),
					To = new TimeOnly(17, 0),
				},
			],
			BrowserList = [.. WellKnownBrowsers.List.Select(CreateDesignTimeBrowser)],
			DefaultBrowser = Firefox.Instance.Name,
		};
	}

	private static BrowserModel CreateDesignTimeBrowser(IWellKnownBrowser known)
	{
		var model = new BrowserModel(known, null, string.Empty);
		switch (known.ProfileType)
		{
			case ProfileType.Chromium:
				model.Profiles.AddRange([
					new BrowserProfile("Default", "Personal", """--profile-directory="Default" """),
					new BrowserProfile("Profile 1", "Work", """--profile-directory="Profile 1" """),
				]);
				break;
			case ProfileType.Firefox:
				model.Profiles.AddRange([
					new BrowserProfile("container:Work", "Work", null, "ext+container:name=Work&url={url}")
					{
						IconColor = "orange",
						ContainerIcon = "briefcase",
					},
					new BrowserProfile("container:Personal", "Personal", null, "ext+container:name=Personal&url={url}")
					{
						IconColor = "blue",
						ContainerIcon = "fingerprint",
					},
				]);
				break;
			case ProfileType.None:
			default:
				break;
		}
		return model;
	}

	private sealed class DesignTimeSettings : IBrowserPickerConfiguration
	{
		public bool FirstTime { get; set; } = false;
		public bool AlwaysPrompt { get; set; } = true;
		public bool AlwaysUseDefaults { get; set; } = true;
		public bool AlwaysAskWithoutDefault { get; set; }
		public ForcePickerKeys ForcePickerKeys { get; set; }
		public bool AskOnRuleTie { get; set; }
		public bool OnlyCountBrowsersOnCurrentDesktop { get; set; }
		public int UrlLookupTimeoutMilliseconds { get; set; } = 2000;
		public SerializableSettings.SortOrder SortBy { get; set; } = SerializableSettings.SortOrder.Alphabetical;
		public bool UseAutomaticOrdering
		{
			get => SortBy == SerializableSettings.SortOrder.Automatic;
			set
			{
				if (value)
					SortBy = SerializableSettings.SortOrder.Automatic;
			}
		}
		public bool UseManualOrdering
		{
			get => SortBy == SerializableSettings.SortOrder.Manual;
			set
			{
				if (value)
					SortBy = SerializableSettings.SortOrder.Manual;
			}
		}
		public bool UseAlphabeticalOrdering
		{
			get => SortBy == SerializableSettings.SortOrder.Alphabetical;
			set
			{
				if (value)
					SortBy = SerializableSettings.SortOrder.Alphabetical;
			}
		}
		public bool DisableTransparency { get; set; } = true;
		public double WindowOpacity { get; set; } = 0.92;
		public bool DisableNetworkAccess { get; set; } = false;
		public bool ProbeRedirects { get; set; } = true;
		public bool RedirectsKnownOnly { get; set; } = true;
		public bool ProbeFavicons { get; set; } = true;
		public bool FaviconsForDefaults { get; set; } = true;
		public bool CheckCertificateRecords { get; set; } = true;
		public bool HideManualConnectionCheck { get; set; }
		public bool SkipConnectionCheckConfirmation { get; set; }
		public bool LookupDomainRegistration { get; set; }
		public bool LookupCrtSh { get; set; }
		public bool LookupUrlhaus { get; set; }

		public bool AutoSizeWindow { get; set; } = true;
		public bool CenterOnPrimaryMonitor { get; set; }
		public double WindowWidth { get; set; }
		public double WindowHeight { get; set; }
		public double ConfigWindowWidth { get; set; }
		public double ConfigWindowHeight { get; set; }
		public double FontSize { get; set; } = 14;
		public Common.ThemeMode ThemeMode { get; set; } = Common.ThemeMode.System;
		public ProfileDisplayMode ProfileDisplayMode { get; set; }
		public bool PersistProfileExpansion { get; set; } = true;
		public bool DiagnosticFileLogging { get; set; }
		public bool DiagnosticLogFullUrls { get; set; }
		public int DiagnosticLogRetentionDays { get; set; } = DiagnosticFileLog.MinRetentionDays;
		public bool OpenOriginalSafeLinks { get; set; }

		public string[] UrlShorteners { get; set; } = [.. UrlHandler.DefaultUrlShorteners, "example.com"];

		public List<BrowserModel> BrowserList { get; init; } = [];

		public List<DefaultSetting> Defaults { get; init; } = [];
		public List<RuleSchedule> Schedules { get; init; } = [];
		public List<Common.KeyBinding> KeyBindings { get; } = [];

		public bool UseFallbackDefault { get; set; } = true;
		public string? DefaultBrowser { get; set; }
		public bool DefaultBrowserPrivateMode { get; set; }

		public event PropertyChangedEventHandler? PropertyChanged;

		public void AddBrowser(BrowserModel browser)
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BrowserList)));
		}

		public void PersistBrowser(BrowserModel _) { }

		public string BackupLog =>
			"Backup log comes here\nWith multiple lines of text\nmaybe\nsometimes\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...\n...";

		public IComparer<BrowserModel>? BrowserSorter => null;

		public void AddDefault(
			MatchType matchType,
			string pattern,
			string browser,
			string? profile = null,
			string? sourceApp = null,
			bool privateMode = false
		) { }

		public void AddSchedule(RuleSchedule schedule) { }

		public void RemoveSchedule(RuleSchedule schedule) { }

		public void FindBrowsers() { }

		public Task LoadAsync(string fileName)
		{
			throw new UnreachableException();
		}

		public Task SaveAsync(string fileName)
		{
			throw new UnreachableException();
		}

		public Task Start(CancellationToken cancellationToken)
		{
			return Task.CompletedTask;
		}
	}
#endif

	/// <summary>
	/// Initializes a new instance of the <see cref="ConfigurationViewModel"/> class with specified settings and parent view model.
	/// </summary>
	/// <param name="settings">The browser picker configuration settings.</param>
	/// <param name="parentViewModel">The parent application view model.</param>
	public ConfigurationViewModel(IBrowserPickerConfiguration settings, ApplicationViewModel parentViewModel)
	{
		ParentViewModel = parentViewModel;
		test_defaults_source_app = parentViewModel.SourceApp;
		Defaults.CollectionChanged += Defaults_CollectionChanged;
		Settings = settings;
		Schedules = new SchedulesViewModel(settings, parentViewModel.Choices);
		ParentViewModel.Choices.CollectionChanged += Choices_CollectionChanged;
		foreach (var choice in ParentViewModel.Choices)
		{
			choice.Model.PropertyChanged += ChoiceModel_PropertyChanged;
		}
		foreach (var setting in Settings.Defaults.Where(d => d.Type != MatchType.Default))
		{
			Defaults.Add(setting);
		}
		settings.PropertyChanged += Configuration_PropertyChanged;
		if (settings is JsonAppSettings jsonSettings)
		{
			jsonSettings.SettingsFileReloaded += (_, _) => ParentViewModel.RefreshDiscoveredProfiles();
		}
		RefreshBrowserRegistrationState();
	}

	/// <summary>
	/// Why the settings file could not be loaded, or <see langword="null"/> when it loaded.
	/// Shown at the top of the settings window.
	/// </summary>
	public string? SettingsFileError => (Settings as JsonAppSettings)?.SettingsFileError;

	/// <summary>
	/// True when <see cref="SettingsFileError"/> is set.
	/// </summary>
	public bool HasSettingsFileError => !string.IsNullOrEmpty(SettingsFileError);

	/// <summary>
	/// Handles changes in the Defaults collection and updates property change handlers.
	/// </summary>
	/// <param name="sender">The collection that triggered the event.</param>
	/// <param name="e">The event data related to the collection changes.</param>
	private void Defaults_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.NewItems?.Count > 0)
		{
			foreach (var item in e.NewItems.OfType<DefaultSetting>())
			{
				item.PropertyChanged += Item_PropertyChanged;
			}
		}

		if (!(e.OldItems?.Count > 0))
		{
			return;
		}

		foreach (var item in e.OldItems.OfType<DefaultSetting>())
		{
			item.PropertyChanged -= Item_PropertyChanged;
		}
	}

	/// <summary>
	/// Handles property change events for individual <see cref="DefaultSetting"/> items.
	/// Removes items from the Defaults collection if they are marked as deleted, and clears the profile
	/// when the rule is moved to a browser that does not have it.
	/// </summary>
	/// <param name="sender">The default setting item triggering the event.</param>
	/// <param name="e">Details of the property that was changed.</param>
	private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is not DefaultSetting item)
		{
			return;
		}

		switch (e.PropertyName)
		{
			case nameof(DefaultSetting.Deleted) when item.Deleted:
				Defaults.Remove(item);
				break;

			case nameof(DefaultSetting.Browser) when item.Profile != null:
				var browser = ParentViewModel.Choices.FirstOrDefault(c =>
					c.Model.Id == item.Browser || c.Model.Name == item.Browser
				);
				if (browser != null && browser.Model.Profiles.All(p => p.Id != item.Profile))
				{
					item.Profile = null;
				}
				break;

			case nameof(DefaultSetting.Enabled):
				OnTestDefaultsStateChanged();
				break;
		}
	}

	/// <summary>
	/// Gets the configuration settings.
	/// </summary>
	public IBrowserPickerConfiguration Settings { get; }

	/// <summary>
	/// Gets the parent application ViewModel associated with this configuration.
	/// </summary>
	public ApplicationViewModel ParentViewModel { get; init; }

	/// <summary>
	/// Gets the view model of the Schedules tab.
	/// </summary>
	public SchedulesViewModel Schedules { get; }

	/// <summary>
	/// Gets the default URL shorteners recognized by the application.
	/// </summary>
	public static string[] DefaultUrlShorteners => UrlHandler.DefaultUrlShorteners;

	/// <summary>
	/// Gets additional URL shorteners configured by the user that are not in the default list.
	/// </summary>
	public string[] AdditionalUrlShorteners => [.. Settings.UrlShorteners.Except(DefaultUrlShorteners)];

	/// <summary>
	/// Gets or sets a value indicating whether the welcome message should be displayed to the user.
	/// </summary>
	public bool Welcome
	{
		get => welcome;
		internal set
		{
			if (!SetProperty(ref welcome, value))
			{
				return;
			}

			if (value)
			{
				SelectedTabIndex = WelcomeTabIndex;
			}
			else if (selected_tab_index == WelcomeTabIndex)
			{
				SelectedTabIndex = BrowsersTabIndex;
			}
		}
	}

	/// <summary>
	/// Gets or sets the currently selected settings tab.
	/// </summary>
	public int SelectedTabIndex
	{
		get => selected_tab_index;
		set
		{
			if (!SetProperty(ref selected_tab_index, value))
			{
				return;
			}

			if (value == SchedulesTabIndex)
			{
				Schedules.UpdateRules();
			}
			if (value == TestDefaultsTabIndex)
			{
				PrefillTestDefaultsUrl();
				// Schedules may have changed, and time has passed.
				OnTestDefaultsStateChanged();
			}
		}
	}

	/// <summary>
	/// Gets or sets a value indicating whether defaults should be automatically added
	/// based on user behaviour.
	/// </summary>
	public bool AutoAddDefault
	{
		get => auto_add_default;
		set => SetProperty(ref auto_add_default, value);
	}

	/// <summary>
	/// Gets or sets a value indicating whether defaults should be automatically added
	/// for the registrable domain of the opened URL.
	/// </summary>
	public bool AutoAddRegistrableDefault
	{
		get => auto_add_registrable_default;
		set => SetProperty(ref auto_add_registrable_default, value);
	}

	/// <summary>
	/// Gets or sets a value indicating whether a <see cref="MatchType.Folder"/> default should be added
	/// for the folder of an opened local or network file.
	/// </summary>
	public bool AutoAddFolderDefault
	{
		get => auto_add_folder_default;
		set => SetProperty(ref auto_add_folder_default, value);
	}

	/// <summary>
	/// Gets or sets whether the picker should close automatically when it loses focus.
	/// JSON-backed settings persist this; legacy registry-backed migration defaults to being enabled.
	/// </summary>
	public bool AutoCloseOnFocusLost
	{
		get => Settings is not JsonAppSettings json || json.AutoCloseOnFocusLost;
		set
		{
			if (Settings is not JsonAppSettings json || json.AutoCloseOnFocusLost == value)
			{
				return;
			}

			json.AutoCloseOnFocusLost = value;
			OnPropertyChanged();
			ParentViewModel.ApplyAutoCloseOnFocusLostSetting();
		}
	}

	/// <summary>
	/// Gets the collection of default settings used by the browser picker.
	/// </summary>
	public ObservableCollection<DefaultSetting> Defaults { get; } = [];

	/// <summary>
	/// True when profile display mode is Grouped (profiles shown as expandable sub-entries).
	/// </summary>
	public bool UseGroupedProfiles
	{
		get => Settings.ProfileDisplayMode == ProfileDisplayMode.Grouped;
		set
		{
			if (value)
				Settings.ProfileDisplayMode = ProfileDisplayMode.Grouped;
			OnPropertyChanged();
			OnPropertyChanged(nameof(UseFlatProfiles));
		}
	}

	/// <summary>
	/// True when profile display mode is Flat (each profile as a separate top-level entry).
	/// </summary>
	public bool UseFlatProfiles
	{
		get => Settings.ProfileDisplayMode == ProfileDisplayMode.Flat;
		set
		{
			if (value)
				Settings.ProfileDisplayMode = ProfileDisplayMode.Flat;
			OnPropertyChanged();
			OnPropertyChanged(nameof(UseGroupedProfiles));
		}
	}

	/// <summary>
	/// Gets or sets the match type for defining a new default setting.
	/// </summary>
	public MatchType NewDefaultMatchType
	{
		get => new_match_type;
		set
		{
			// Ignore user if they select the special Default value and pretend they wanted Hostname
			if (value == MatchType.Default)
			{
				if (!SetProperty(ref new_match_type, MatchType.Hostname))
				{
					// Always fire in this case
					OnPropertyChanged();
				}
				return;
			}
			SetProperty(ref new_match_type, value);
		}
	}

	/// <summary>
	/// Gets or sets the pattern (e.g. hostname or URL fragment) for the new default rule being added.
	/// </summary>
	public string NewDefaultPattern
	{
		get => new_fragment;
		set => SetProperty(ref new_fragment, value);
	}

	/// <summary>
	/// Gets or sets the browser id or display name for the new default rule being added.
	/// </summary>
	public string NewDefaultBrowser
	{
		get => new_fragment_browser;
		set
		{
			if (!SetProperty(ref new_fragment_browser, value))
			{
				return;
			}

			OnPropertyChanged(nameof(NewDefaultProfileChoices));
			OnPropertyChanged(nameof(HasNewDefaultProfileChoices));
			OnPropertyChanged(nameof(NewDefaultBrowserHasPrivateMode));
			if (!NewDefaultBrowserHasPrivateMode)
			{
				NewDefaultPrivateMode = false;
			}
		}
	}

	/// <summary>
	/// Gets or sets whether the new default rule being added opens its browser in private mode.
	/// </summary>
	public bool NewDefaultPrivateMode
	{
		get => new_fragment_private_mode;
		set => SetProperty(ref new_fragment_private_mode, value);
	}

	/// <summary>
	/// True when the selected browser for the new default rule has private mode arguments, or none is selected yet.
	/// </summary>
	public bool NewDefaultBrowserHasPrivateMode
	{
		get
		{
			var browser = ParentViewModel.Choices.FirstOrDefault(c => c.Model.Id == new_fragment_browser);
			return browser == null || DefaultSetting.LaunchesPrivate(true, browser.Model);
		}
	}

	/// <summary>
	/// Gets or sets the profile id for the new default rule being added. Null means no specific profile.
	/// </summary>
	public string? NewDefaultProfile
	{
		get => new_fragment_profile;
		set => SetProperty(ref new_fragment_profile, value);
	}

	/// <summary>
	/// Available profile choices for the currently selected <see cref="NewDefaultBrowser"/>.
	/// </summary>
	public IEnumerable<BrowserProfile> NewDefaultProfileChoices
	{
		get
		{
			var browser = ParentViewModel.Choices.FirstOrDefault(c => c.Model.Id == new_fragment_browser);
			return browser?.Model.Profiles.Where(p => !p.Disabled) ?? [];
		}
	}

	/// <summary>
	/// True when the selected browser for the new default rule has profiles to choose from.
	/// </summary>
	public bool HasNewDefaultProfileChoices => NewDefaultProfileChoices.Any();

	/// <summary>
	/// True when any browser has a profile that is not disabled. The rules grid hides its profile column otherwise.
	/// </summary>
	public bool HasAnyProfiles =>
		ParentViewModel.Choices.Any(c => !c.Model.Removed && c.Model.Profiles.Any(p => !p.Disabled));

	/// <summary>
	/// Command to add a new default rule using <see cref="NewDefaultMatchType"/>, <see cref="NewDefaultPattern"/>, and <see cref="NewDefaultBrowser"/>.
	/// </summary>
	public ICommand AddDefault => add_default ??= new DelegateCommand(AddDefaultSetting);

	/// <summary>
	/// Command to scan the system for browsers and refresh the list.
	/// </summary>
	public ICommand RefreshBrowsers => refresh_browsers ??= new DelegateCommand(FindBrowsers);

	/// <summary>
	/// Command to open the new-browser editor to add a browser manually.
	/// </summary>
	public ICommand AddBrowser => add_browser ??= new DelegateCommand(AddBrowserManually);

	/// <summary>
	/// Command to prompt for a file and save the current settings (backup).
	/// </summary>
	public ICommand Backup => backup ??= new DelegateCommand(PerformBackup);

	/// <summary>
	/// Command to prompt for a backup file and restore settings.
	/// </summary>
	public ICommand Restore => restore ??= new DelegateCommand(PerformRestore);

	/// <summary>
	/// Command to copy the current settings JSON to the clipboard.
	/// </summary>
	public ICommand CopySettings => copy_settings ??= new DelegateCommand(CopySettingsToClipboard);

	/// <summary>
	/// The abuse.ch Auth-Key being typed in the Security tab. Cleared once it is saved.
	/// </summary>
	public string UrlhausKeyInput
	{
		get => urlhaus_key_input;
		set
		{
			if (SetProperty(ref urlhaus_key_input, value))
			{
				save_urlhaus_key?.RaiseCanExecuteChanged();
			}
		}
	}

	/// <summary>
	/// Whether an abuse.ch Auth-Key is saved in Windows Credential Manager.
	/// </summary>
	public bool HasUrlhausKey => UrlhausAuthKey.Read() != null;

	public string UrlhausKeyStatus =>
		HasUrlhausKey ? Strings.Security_UrlhausKeySaved : Strings.Security_UrlhausKeyMissing;

	/// <summary>
	/// Saves the typed Auth-Key in Windows Credential Manager, never in the settings file.
	/// </summary>
	public ICommand SaveUrlhausKey =>
		save_urlhaus_key ??= new DelegateCommand(
			() => UpdateUrlhausKey(UrlhausAuthKey.Save(UrlhausKeyInput)),
			() => !string.IsNullOrWhiteSpace(UrlhausKeyInput)
		);

	public ICommand RemoveUrlhausKey =>
		remove_urlhaus_key ??= new DelegateCommand(
			() => UpdateUrlhausKey(UrlhausAuthKey.Delete()),
			() => HasUrlhausKey
		);

	private void UpdateUrlhausKey(bool succeeded)
	{
		if (succeeded)
		{
			UrlhausKeyInput = string.Empty;
		}
		OnPropertyChanged(nameof(HasUrlhausKey));
		OnPropertyChanged(nameof(UrlhausKeyStatus));
		remove_urlhaus_key?.RaiseCanExecuteChanged();
	}

	/// <summary>
	/// Command to import settings JSON from the clipboard.
	/// </summary>
	public ICommand PasteSettings => paste_settings ??= new DelegateCommand(PasteSettingsFromClipboard);

	/// <summary>
	/// Command to add a URL shortener domain; parameter is the domain string.
	/// </summary>
	public ICommand AddShortener => add_shortener ??= new DelegateCommand<string>(AddUrlShortener, CanAddShortener);

	/// <summary>
	/// Command to register or unregister Browser Picker as a browser for the current Windows user.
	/// </summary>
	public ICommand RegisterBrowserForCurrentUser =>
		register_browser_for_current_user ??= new DelegateCommand(ToggleCurrentUserBrowserRegistration);

	/// <summary>
	/// Command to remove a URL shortener domain; parameter is the domain string.
	/// </summary>
	public ICommand RemoveShortener =>
		remove_shortener ??= new DelegateCommand<string>(RemoveUrlShortener, CanRemoveShortener);

	/// <summary>
	/// Applies a predefined security profile from the profile menu.
	/// </summary>
	public ICommand ApplySecurityProfile =>
		apply_security_profile ??= new DelegateCommand<ISecurityProfile>(
			SelectSecurityProfile,
			CanSelectSecurityProfile
		);

	/// <summary>
	/// The currently active named security profile, or null when the settings are customized.
	/// </summary>
	public ISecurityProfile? SelectedSecurityProfile
	{
		get
		{
			var securityOptions = Settings.GetSecurityOptions();
			return PredefinedSecurityProfiles.All.FirstOrDefault(profile => profile.Options == securityOptions);
		}
		set
		{
			if (value == null || value.Options == Settings.GetSecurityOptions())
			{
				return;
			}

			Settings.ApplySecurityOptions(value.Options);
			OnPropertyChanged();
			apply_security_profile?.RaiseCanExecuteChanged();
		}
	}

	/// <summary>
	/// Status text for the current-user Windows browser registration action.
	/// </summary>
	public string BrowserRegistrationStatus
	{
		get => browser_registration_status;
		private set => SetProperty(ref browser_registration_status, value);
	}

	/// <summary>
	/// True after Browser Picker has been registered as a browser for the current Windows user.
	/// </summary>
	public bool BrowserRegisteredForCurrentUser
	{
		get => browser_registered_for_current_user;
		private set
		{
			if (!SetProperty(ref browser_registered_for_current_user, value))
			{
				return;
			}

			OnPropertyChanged(nameof(BrowserRegistrationActionText));
			OnPropertyChanged(nameof(BrowserRegistrationDescription));
		}
	}

	public bool ShowCurrentUserBrowserRegistration
	{
		get => show_current_user_browser_registration;
		private set => SetProperty(ref show_current_user_browser_registration, value);
	}

	/// <summary>
	/// Opens Windows Default apps on Browser Picker's page, where the user can make it the default browser.
	/// </summary>
	public ICommand OpenDefaultApps => open_default_apps ??= new DelegateCommand(OpenWindowsDefaultApps);

	/// <summary>
	/// Whether Windows opens both http and https links with Browser Picker.
	/// </summary>
	public bool IsDefaultBrowser
	{
		get => is_default_browser;
		private set => SetProperty(ref is_default_browser, value);
	}

	/// <summary>
	/// Describes which app Windows opens web links with.
	/// </summary>
	public string DefaultBrowserStatusText
	{
		get => default_browser_status_text;
		private set => SetProperty(ref default_browser_status_text, value);
	}

	/// <summary>
	/// Reads the user's default app choice again. Called when the settings are shown or their window is activated,
	/// so the status follows a change made in Windows Settings.
	/// </summary>
	internal void RefreshDefaultBrowserStatus()
	{
		var status = DefaultBrowserStatus.Read();
		IsDefaultBrowser = status.IsDefault;
		DefaultBrowserStatusText = status.Description;
	}

	private void OpenWindowsDefaultApps()
	{
		try
		{
			DefaultBrowserStatus.OpenDefaultApps();
		}
		catch (Exception ex)
		{
			DefaultBrowserStatusText = string.Format(Strings.DefaultStatus_OpenFailed, ex.Message);
		}
	}

	public string BrowserRegistrationActionText =>
		BrowserRegisteredForCurrentUser ? Strings.Registration_Unregister : Strings.Registration_Register;

	public string BrowserRegistrationDescription =>
		BrowserRegisteredForCurrentUser ? Strings.Registration_DescriptionRegistered : Strings.Registration_Description;

	/// <summary>
	/// Prompts the user to select a backup file location and saves the current settings.
	/// </summary>
	private void PerformBackup()
	{
		var browser = new SaveFileDialog
		{
			FileName = "BrowserPicker.json",
			DefaultExt = ".json",
			Filter = Strings.FileFilter_Json,
			CheckPathExists = true,
			DefaultDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
		};
		var result = browser.ShowDialog();
		if (result != true)
			return;
		Settings.SaveAsync(browser.FileName);
	}

	/// <summary>
	/// Prompts the user to select a backup file and restores settings from it.
	/// </summary>
	private async void PerformRestore()
	{
		var browser = new OpenFileDialog
		{
			FileName = "BrowserPicker.json",
			DefaultExt = ".json",
			Filter = Strings.FileFilter_Json,
			CheckPathExists = true,
			DefaultDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
		};
		var result = browser.ShowDialog();
		if (result != true)
			return;
		await Settings.LoadAsync(browser.FileName);
		ParentViewModel.RefreshDiscoveredProfiles();
	}

	private void CopySettingsToClipboard()
	{
		if (Settings is not JsonAppSettings jsonSettings)
		{
			return;
		}

		if (TrySetClipboardText(jsonSettings.ExportSettingsJson(), out var error))
		{
			jsonSettings.AppendBackupLog(Strings.Backup_CopiedToClipboard);
			return;
		}

		jsonSettings.AppendBackupLog(string.Format(Strings.Backup_CopyFailed, error));
	}

	private void PasteSettingsFromClipboard()
	{
		if (Settings is not JsonAppSettings jsonSettings)
		{
			return;
		}

		if (!TryGetClipboardText(out var text, out var error))
		{
			jsonSettings.AppendBackupLog(string.Format(Strings.Backup_PasteFailed, error));
			return;
		}

		jsonSettings.TryImportSettingsJson(text!, Strings.Backup_SourceClipboard);
		ParentViewModel.RefreshDiscoveredProfiles();
	}

	private void ToggleCurrentUserBrowserRegistration()
	{
#if BROWSERPICKER_PORTABLE
		try
		{
			if (BrowserRegisteredForCurrentUser)
			{
				UserDefaultBrowserRegistration.UnregisterForCurrentUser();
				BrowserRegistrationStatus = Strings.Registration_StatusUnregistered;
			}
			else
			{
				UserDefaultBrowserRegistration.RegisterForCurrentUser();
				BrowserRegistrationStatus = Strings.Registration_StatusRegistered;
			}

			RefreshBrowserRegistrationState();
		}
		catch (Exception ex)
		{
			BrowserRegistrationStatus = string.Format(Strings.Registration_StatusFailed, ex.Message);
			RefreshBrowserRegistrationState();
		}
#else
		BrowserRegistrationStatus = Strings.Registration_StatusPortableOnly;
		RefreshBrowserRegistrationState();
#endif
	}

	private void RefreshBrowserRegistrationState()
	{
#if BROWSERPICKER_PORTABLE
		ShowCurrentUserBrowserRegistration = !UserDefaultBrowserRegistration.IsCurrentExecutableMachineRegistered();
		BrowserRegisteredForCurrentUser = UserDefaultBrowserRegistration.IsRegisteredForCurrentUser();
#else
		ShowCurrentUserBrowserRegistration = false;
		BrowserRegisteredForCurrentUser = false;
#endif
	}

	internal void ShowFeedbackTab()
	{
		Welcome = false;
		SelectedTabIndex = FeedbackTabIndex;
	}

	private void AddBrowserManually()
	{
		var editor = new BrowserEditor(new BrowserViewModel(new BrowserModel(), ParentViewModel));
		editor.Show();
		editor.Closing += Editor_Closing;
	}

	/// <summary>
	/// Gets or sets the URL shortener domain the user is entering to add.
	/// </summary>
	public string NewUrlShortener { get; set; } = string.Empty;

	private bool CanAddShortener(string? domain) =>
		!(string.IsNullOrWhiteSpace(domain) || Settings.UrlShorteners.Contains(domain));

	private void AddUrlShortener(string? domain)
	{
		if (!CanAddShortener(domain))
		{
			return;
		}
		Settings.UrlShorteners = [.. Settings.UrlShorteners, domain!];
		NewUrlShortener = string.Empty;
		OnPropertyChanged(nameof(NewUrlShortener));
		OnPropertyChanged(nameof(DefaultUrlShorteners));
		OnPropertyChanged(nameof(AdditionalUrlShorteners));
	}

	private bool CanRemoveShortener(string? domain) =>
		!string.IsNullOrWhiteSpace(domain)
		&& Settings.UrlShorteners.Contains(domain)
		&& !UrlHandler.DefaultUrlShorteners.Contains(domain);

	private void RemoveUrlShortener(string? domain)
	{
		if (!CanRemoveShortener(domain))
		{
			return;
		}

		Settings.UrlShorteners = [.. Settings.UrlShorteners.Except([domain!])];
		OnPropertyChanged(nameof(DefaultUrlShorteners));
		OnPropertyChanged(nameof(AdditionalUrlShorteners));
	}

	private bool CanSelectSecurityProfile(ISecurityProfile? profile)
	{
		return profile != null && profile.Options != Settings.GetSecurityOptions();
	}

	private void SelectSecurityProfile(ISecurityProfile? profile)
	{
		if (!CanSelectSecurityProfile(profile))
		{
			return;
		}

		SelectedSecurityProfile = profile;
	}

	private void Editor_Closing(object? sender, CancelEventArgs e)
	{
		if (sender is Window window)
		{
			window.Closing -= Editor_Closing;
		}
		if (sender is not Window { DataContext: BrowserViewModel browser })
		{
			return;
		}
		if (string.IsNullOrEmpty(browser.Model.Name) || string.IsNullOrEmpty(browser.Model.Command))
		{
			return;
		}
		ParentViewModel.Choices.Add(browser);
		Settings.AddBrowser(browser.Model);
	}

	/// <summary>
	/// Called when a URL was opened with a browser; adds the hostname, registrable domain or folder defaults the user asked the picker to remember.
	/// </summary>
	/// <param name="hostName">Host name of the opened URL.</param>
	/// <param name="registrableDomain">Registrable domain of the opened URL, when it differs from the full host.</param>
	/// <param name="folderPath">Folder of the opened file, when the URL is a local or network file.</param>
	/// <param name="browserId">The browser id of the browser that was used.</param>
	internal void UrlOpened(string? hostName, string? registrableDomain, string? folderPath, string browserId)
	{
		if (!AutoAddDefault && !AutoAddRegistrableDefault && !AutoAddFolderDefault)
		{
			return;
		}

		try
		{
			if (AutoAddFolderDefault && !string.IsNullOrWhiteSpace(folderPath))
			{
				AddNewDefault(MatchType.Folder, folderPath, browserId);
			}

			if (AutoAddDefault && !string.IsNullOrWhiteSpace(hostName))
			{
				AddNewDefault(MatchType.Hostname, hostName, browserId);
			}

			if (
				AutoAddRegistrableDefault
				&& !string.IsNullOrWhiteSpace(registrableDomain)
				&& !string.Equals(registrableDomain, hostName, StringComparison.OrdinalIgnoreCase)
			)
			{
				AddNewDefault(MatchType.Hostname, registrableDomain, browserId);
			}
		}
		catch
		{
			// ignored
		}
	}

	private bool AddNewDefault(
		MatchType matchType,
		string pattern,
		string browser,
		string? profile = null,
		bool privateMode = false
	)
	{
		// A source app is set in the grid after the rule is added.
		if (string.IsNullOrWhiteSpace(pattern) || string.IsNullOrWhiteSpace(browser))
		{
			return false;
		}
		Settings.AddDefault(matchType, pattern.Trim(), browser, profile, privateMode: privateMode);
		OnPropertyChanged(nameof(TestDefaultsResult));
		return true;
	}

	/// <summary>
	/// Adds a new default setting based on the currently defined properties.
	/// </summary>
	private void AddDefaultSetting()
	{
		if (
			!AddNewDefault(
				NewDefaultMatchType,
				NewDefaultPattern,
				NewDefaultBrowser,
				NewDefaultProfile,
				NewDefaultPrivateMode
			)
		)
		{
			return;
		}

		NewDefaultPattern = string.Empty;
		NewDefaultProfile = null;
		NewDefaultPrivateMode = false;
	}

	private void Configuration_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(Settings.Defaults):
				UpdateDefaults();
				break;

			case nameof(Settings.BrowserList):
				// Browser discovery raises this from a background thread, but Choices is bound to the UI.
				// Changing it off the UI thread throws NotSupportedException, which aborted discovery
				// and left BrowserPicker.exe stuck behind an error box on exit.
				if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
					dispatcher.BeginInvoke(UpdateSettings);
				else
					UpdateSettings();
				break;

			case nameof(JsonAppSettings.SettingsFileError):
				OnPropertyChanged(nameof(SettingsFileError));
				OnPropertyChanged(nameof(HasSettingsFileError));
				break;

			case nameof(IApplicationSettings.UrlShorteners):
				OnPropertyChanged(nameof(AdditionalUrlShorteners));
				break;

			case nameof(JsonAppSettings.AutoCloseOnFocusLost):
				OnPropertyChanged(nameof(AutoCloseOnFocusLost));
				ParentViewModel.ApplyAutoCloseOnFocusLostSetting();
				break;

			case nameof(IApplicationSettings.ProbeRedirects):
			case nameof(IApplicationSettings.RedirectsKnownOnly):
			case nameof(IApplicationSettings.ProbeFavicons):
			case nameof(IApplicationSettings.FaviconsForDefaults):
			case nameof(IApplicationSettings.CheckCertificateRecords):
			case nameof(IApplicationSettings.HideManualConnectionCheck):
			case nameof(IApplicationSettings.SkipConnectionCheckConfirmation):
			case nameof(IApplicationSettings.LookupDomainRegistration):
			case nameof(IApplicationSettings.LookupCrtSh):
			case nameof(IApplicationSettings.LookupUrlhaus):
				OnPropertyChanged(nameof(SelectedSecurityProfile));
				apply_security_profile?.RaiseCanExecuteChanged();
				break;

			case nameof(IApplicationSettings.SortBy):
				if (Settings.SortBy == SerializableSettings.SortOrder.Automatic)
				{
					CaptureBrowserOrder();
				}

				ParentViewModel.RefreshChoices();
				break;
		}
	}

	private static bool TrySetClipboardText(string text, out string? error)
	{
		error = null;
		try
		{
			Exception? clipboardException = null;
			var thread = new Thread(() =>
			{
				try
				{
					Clipboard.SetText(text);
				}
				catch (Exception ex)
				{
					clipboardException = ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if (clipboardException == null)
			{
				return true;
			}

			error = clipboardException.Message;
			return false;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	private static bool TryGetClipboardText(out string? text, out string? error)
	{
		text = null;
		error = null;
		try
		{
			Exception? clipboardException = null;
			string? clipboardText = null;
			string? clipboardError = null;
			var thread = new Thread(() =>
			{
				try
				{
					if (!Clipboard.ContainsText(TextDataFormat.UnicodeText))
					{
						clipboardError = Strings.Backup_ClipboardNoText;
						return;
					}

					clipboardText = Clipboard.GetText(TextDataFormat.UnicodeText);
					if (string.IsNullOrWhiteSpace(clipboardText))
					{
						clipboardError = Strings.Backup_ClipboardEmpty;
					}
				}
				catch (Exception ex)
				{
					clipboardException = ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			text = clipboardText;
			error = clipboardError;
			if (clipboardException == null)
			{
				return error == null;
			}

			error = clipboardException.Message;
			return false;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	private void CaptureBrowserOrder()
	{
		var choices = ParentViewModel.Choices.Where(choice => !choice.Model.Removed).ToArray();
		for (var i = 0; i < choices.Length; i++)
		{
			choices[i].Model.ManualOrder = i;
		}
	}

	private void UpdateSettings()
	{
		BrowserViewModel[] added =
		[
			.. from browser in Settings.BrowserList
			where ParentViewModel.Choices.All(c => c.Model.Name != browser.Name)
			select new BrowserViewModel(browser, ParentViewModel),
		];
		foreach (var vm in added)
		{
			ParentViewModel.Choices.Add(vm);
		}

		BrowserViewModel[] removed =
		[
			.. from choice in ParentViewModel.Choices
			where Settings.BrowserList.All(b => b.Name != choice.Model.Name)
			select choice,
		];
		foreach (var m in removed)
		{
			ParentViewModel.Choices.Remove(m);
		}
	}

	private void Choices_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.NewItems?.Count > 0)
		{
			foreach (var item in e.NewItems.OfType<BrowserViewModel>())
			{
				item.Model.PropertyChanged += ChoiceModel_PropertyChanged;
			}
		}

		if (e.OldItems?.Count > 0)
		{
			foreach (var item in e.OldItems.OfType<BrowserViewModel>())
			{
				item.Model.PropertyChanged -= ChoiceModel_PropertyChanged;
			}
		}

		OnTestDefaultsStateChanged();
		OnPropertyChanged(nameof(HasAnyProfiles));
		ParentViewModel.RebuildPickerChoices();
	}

	private void ChoiceModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (
			e.PropertyName is nameof(BrowserModel.Disabled) or nameof(BrowserModel.Removed) or nameof(BrowserModel.Name)
		)
		{
			OnTestDefaultsStateChanged();
		}

		if (e.PropertyName is nameof(BrowserModel.Disabled) or nameof(BrowserModel.Removed))
		{
			OnPropertyChanged(nameof(HasAnyProfiles));
			ParentViewModel.RebuildPickerChoices();
		}
	}

	private void OnTestDefaultsStateChanged()
	{
		test_defaults_time = DateTime.Now;
		OnPropertyChanged(nameof(TestDefaultsResult));
		OnPropertyChanged(nameof(TestActualResult));
		OnPropertyChanged(nameof(TestDisabledRule));
		OnPropertyChanged(nameof(HasTestDisabledRule));
		OnPropertyChanged(nameof(TestScheduledRule));
		OnPropertyChanged(nameof(HasTestScheduledRule));
	}

	private void UpdateDefaults()
	{
		DefaultSetting[] added =
		[
			.. from current in Settings.Defaults.Except(Defaults)
			where current.Type != MatchType.Default && !current.Deleted
			select current,
		];
		foreach (var setting in added)
		{
			Defaults.Add(setting);
		}

		DefaultSetting[] removed = [.. Defaults.Except(Settings.Defaults)];
		foreach (var setting in removed)
		{
			Defaults.Remove(setting);
		}
	}

	internal CancellationTokenSource GetUrlLookupTimeout()
	{
		return new CancellationTokenSource(UrlLookupTimeout);
	}

	/// <summary>
	/// The configured URL lookup timeout. Zero or less means the 2000 ms default: since the timeout also limits
	/// the startup wait, zero would otherwise show the picker before short links are expanded.
	/// </summary>
	internal TimeSpan UrlLookupTimeout =>
		TimeSpan.FromMilliseconds(
			Settings.UrlLookupTimeoutMilliseconds > 0 ? Settings.UrlLookupTimeoutMilliseconds : 2000
		);

	private void FindBrowsers()
	{
		Settings.FindBrowsers();
		OnPropertyChanged(nameof(TestDefaultsResult));
	}

	private MatchType new_match_type = MatchType.Hostname;
	private const int WelcomeTabIndex = 0;
	private const int BrowsersTabIndex = 1;
	private const int SchedulesTabIndex = 5;
	private const int TestDefaultsTabIndex = 6;
	private const int FeedbackTabIndex = 8;
	private string new_fragment = string.Empty;
	private string new_fragment_browser = string.Empty;
	private string? new_fragment_profile;
	private bool new_fragment_private_mode;
	private bool auto_add_default;
	private bool auto_add_registrable_default;
	private bool auto_add_folder_default;
	private bool welcome;
	private int selected_tab_index = BrowsersTabIndex;
	private DelegateCommand? add_default;
	private DelegateCommand? save_urlhaus_key;
	private DelegateCommand? remove_urlhaus_key;
	private string urlhaus_key_input = string.Empty;
	private DelegateCommand? refresh_browsers;
	private DelegateCommand? add_browser;
	private DelegateCommand? backup;
	private DelegateCommand? restore;
	private DelegateCommand? copy_settings;
	private DelegateCommand? paste_settings;
	private DelegateCommand? register_browser_for_current_user;
	private DelegateCommand<string>? add_shortener;
	private DelegateCommand<string>? remove_shortener;
	private DelegateCommand<ISecurityProfile>? apply_security_profile;
	private string browser_registration_status = string.Empty;
	private bool browser_registered_for_current_user;
	private bool show_current_user_browser_registration;
	private DelegateCommand? open_default_apps;
	private bool is_default_browser;
	private string default_browser_status_text = string.Empty;

	private string? test_defaults_url;
	private string? test_defaults_source_app;
	private DateTime test_defaults_time = DateTime.Now;

	/// <summary>
	/// URL used to test which default rule would apply; used by the configuration UI.
	/// </summary>
	public string? TestDefaultsURL
	{
		get => test_defaults_url;
		set
		{
			SetProperty(ref test_defaults_url, value);
			OnTestDefaultsStateChanged();
		}
	}

	/// <summary>
	/// Source app (process name) used to test rules with a source app condition.
	/// Starts as the app detected when Browser Picker started; empty means unknown.
	/// </summary>
	public string? TestDefaultsSourceApp
	{
		get => test_defaults_source_app;
		set
		{
			SetProperty(ref test_defaults_source_app, value);
			OnTestDefaultsStateChanged();
		}
	}

	/// <summary>
	/// The source app detected when Browser Picker started, for display in the tester.
	/// </summary>
	public string DetectedSourceApp => ParentViewModel.SourceApp ?? Strings.TestDefaults_UnknownSourceApp;

	/// <summary>
	/// The browser name that would be selected for <see cref="TestDefaultsURL"/> based on configured defaults only.
	/// </summary>
	public string TestDefaultsResult
	{
		get
		{
			var (idOrName, _, privateMode, action) = ParentViewModel.GetMatchedBrowserKeyForUrl(
				test_defaults_url,
				SourceApp.Normalize(test_defaults_source_app),
				test_defaults_time
			);
			if (action == RuleAction.DoNothing)
			{
				return Strings.TestDefaults_DoNothing;
			}
			if (idOrName == null)
			{
				return Strings.Defaults_UserChoice;
			}
			var choice = ParentViewModel.Choices.FirstOrDefault(c =>
				c.Model.Id == idOrName || c.Model.Name == idOrName
			);
			var name = choice?.Model.Name ?? idOrName;
			return privateMode ? string.Format(Strings.TestDefaults_PrivateMode, name) : name;
		}
	}

	/// <summary>
	/// The browser name that would actually be chosen for <see cref="TestDefaultsURL"/> (defaults plus running-browser logic).
	/// </summary>
	public string TestActualResult
	{
		get
		{
			var (browser, _, privateMode, reason, _) = ParentViewModel.GetBrowserToLaunch(
				test_defaults_url,
				test_defaults_source_app,
				test_defaults_time
			);
			if (reason == AutomaticLaunchReason.DoNothing)
			{
				return Strings.TestDefaults_DoNothing;
			}
			if (browser == null)
			{
				return Strings.Defaults_UserChoice;
			}
			return privateMode
				? string.Format(Strings.TestDefaults_PrivateMode, browser.Model.Name)
				: browser.Model.Name;
		}
	}

	/// <summary>
	/// Describes the disabled rule that would also match <see cref="TestDefaultsURL"/>, and the schedule that turned
	/// it off, if any. Null when there is no such rule.
	/// </summary>
	public string? TestDisabledRule
	{
		get
		{
			if (!Uri.TryCreate(test_defaults_url, UriKind.Absolute, out var url))
			{
				return null;
			}
			var schedules = RuleSchedule.ActiveAt(Settings.Schedules, test_defaults_time);
			var rule = DefaultSetting.FindDisabledMatch(
				Settings.Defaults,
				url,
				SourceApp.Normalize(test_defaults_source_app),
				schedules
			);
			if (rule == null)
			{
				return null;
			}
			var description = MatchTypeOptions.Describe(rule);
			return rule.GetDecidingSchedule(schedules) is { } schedule
				? string.Format(Strings.TestDefaults_TurnedOffBySchedule, description, schedule.Name)
				: description;
		}
	}

	/// <summary>
	/// True when <see cref="TestDisabledRule"/> has a rule to show.
	/// </summary>
	public bool HasTestDisabledRule => TestDisabledRule != null;

	/// <summary>
	/// Describes the rule that matches <see cref="TestDefaultsURL"/> only because a schedule turned it on, and that
	/// schedule. Null when the matching rule doesn't depend on a schedule.
	/// </summary>
	public string? TestScheduledRule
	{
		get
		{
			if (!Uri.TryCreate(test_defaults_url, UriKind.Absolute, out var url))
			{
				return null;
			}
			var schedules = RuleSchedule.ActiveAt(Settings.Schedules, test_defaults_time);
			var rule = DefaultSetting.FindEnabledMatch(
				Settings.Defaults,
				url,
				SourceApp.Normalize(test_defaults_source_app),
				schedules
			);
			return rule is { Enabled: false } && rule.GetDecidingSchedule(schedules) is { } schedule
				? string.Format(Strings.TestDefaults_TurnedOnBySchedule, MatchTypeOptions.Describe(rule), schedule.Name)
				: null;
		}
	}

	/// <summary>
	/// True when <see cref="TestScheduledRule"/> has a rule to show.
	/// </summary>
	public bool HasTestScheduledRule => TestScheduledRule != null;

	private void PrefillTestDefaultsUrl()
	{
		if (!string.IsNullOrWhiteSpace(test_defaults_url))
		{
			return;
		}

		TestDefaultsURL = ParentViewModel.Url.UnderlyingTargetURL ?? ParentViewModel.Url.TargetURL;
	}
}
