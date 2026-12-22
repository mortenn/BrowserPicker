using System.ComponentModel;
using System.Diagnostics;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;

namespace BrowserPicker.UI.ViewModels;

/// <summary>
/// ViewModel wrapping a <see cref="BrowserProfile"/> for display in the picker UI.
/// Provides launch commands that delegate to the parent <see cref="BrowserViewModel"/>.
/// </summary>
[DebuggerDisplay("{Model.Name}")]
public sealed class BrowserProfileViewModel : ViewModelBase<BrowserProfile>
{
	public BrowserProfileViewModel(BrowserProfile model, BrowserViewModel parentBrowser)
		: base(model)
	{
		ParentBrowser = parentBrowser;
		ParentBrowser.PropertyChanged += OnParentPropertyChanged;
	}

	private void OnParentPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(BrowserViewModel.AltPressed))
		{
			OnPropertyChanged(nameof(AltPressed));
		}
	}

	/// <summary>
	/// Launches the parent browser with this profile.
	/// </summary>
	public DelegateCommand Select =>
		select ??= new DelegateCommand(() => ParentBrowser.LaunchWithProfile(false, Model));

	/// <summary>
	/// Launches the parent browser with this profile in privacy mode.
	/// </summary>
	public DelegateCommand SelectPrivacy =>
		select_privacy ??= new DelegateCommand(() => ParentBrowser.LaunchWithProfile(true, Model));

	/// <summary>
	/// Display name combining the browser name and profile name, used in flat mode.
	/// </summary>
	public string FlatDisplayName => $"{ParentBrowser.Model.Name} – {Model.Name}";

	/// <summary>
	/// The browser this profile belongs to (flat picker rows mirror <see cref="BrowserViewModel.IsRunning"/>).
	/// </summary>
	public BrowserViewModel ParentBrowser { get; }

	/// <summary>
	/// True when the parent browser has a running main window in this session.
	/// </summary>
	public bool IsRunning => ParentBrowser.IsRunning;

	/// <summary>
	/// The parent browser's icon path.
	/// </summary>
	public string? IconPath => ParentBrowser.Model.IconPath;

	/// <summary>
	/// The parent browser's privacy tooltip.
	/// </summary>
	public string PrivacyTooltip => ParentBrowser.PrivacyTooltip;

	/// <summary>
	/// Whether the parent browser has privacy mode args.
	/// </summary>
	public bool HasPrivacyMode => ParentBrowser.Model.PrivacyArgs != null;

	/// <summary>
	/// Pass-through for Alt key state.
	/// </summary>
	public bool AltPressed => ParentBrowser.AltPressed;

	/// <summary>
	/// Whether this profile is hidden from the picker. Toggled by the user in configuration to filter
	/// out unwanted profiles; setting it refreshes the parent browser's picker profile list.
	/// </summary>
	public bool Hidden
	{
		get => Model.Disabled;
		set
		{
			if (Model.Disabled == value)
			{
				return;
			}

			Model.Disabled = value;
			OnPropertyChanged();
			OnPropertyChanged(nameof(VisibilityActionText));
			ParentBrowser.OnProfileVisibilityChanged();
		}
	}

	/// <summary>
	/// Label for the show/hide toggle in configuration, reflecting the action that will be taken.
	/// </summary>
	public string VisibilityActionText => Model.Disabled ? "Hidden" : "Visible";

	/// <summary>
	/// Toggles whether this profile is shown in the picker.
	/// </summary>
	public DelegateCommand ToggleVisibility => toggle_visibility ??= new DelegateCommand(() => Hidden = !Hidden);

	/// <summary>
	/// Moves this profile up within its browser.
	/// </summary>
	public DelegateCommand MoveUp =>
		move_up ??= new DelegateCommand(
			() => ParentBrowser.MoveProfile(Model, -1),
			() => ParentBrowser.CanMoveProfile(Model, -1)
		);

	/// <summary>
	/// Moves this profile down within its browser.
	/// </summary>
	public DelegateCommand MoveDown =>
		move_down ??= new DelegateCommand(
			() => ParentBrowser.MoveProfile(Model, 1),
			() => ParentBrowser.CanMoveProfile(Model, 1)
		);

	private DelegateCommand? select;
	private DelegateCommand? select_privacy;
	private DelegateCommand? toggle_visibility;
	private DelegateCommand? move_up;
	private DelegateCommand? move_down;
}
