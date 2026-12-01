using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;
using BrowserPicker.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BrowserPicker.UI.Views;

/// <summary>
/// Interaction logic for Configuration.xaml
/// </summary>
public partial class Configuration
{
	public Configuration()
	{
		InitializeComponent();
		Loaded += Configuration_Loaded;
		Unloaded += Configuration_Unloaded;
		if (App.Settings is INotifyPropertyChanged setting)
			setting.PropertyChanged += Settings_PropertyChanged;
	}

	private void Configuration_Loaded(object sender, RoutedEventArgs e)
	{
		ApplyContentTheme();
		EnsureFeedbackViewModelLoaded();
		RefreshDefaultBrowserStatus();
		view_model = DataContext as ConfigurationViewModel;
		if (view_model != null)
		{
			view_model.PropertyChanged += ViewModel_PropertyChanged;
			view_model.Defaults.CollectionChanged += Defaults_CollectionChanged;
		}
		UpdateProfileColumn();

		// The user changes the default browser in Windows Settings, then comes back to this window.
		host_window = Window.GetWindow(this);
		if (host_window != null)
			host_window.Activated += HostWindow_Activated;
	}

	private void Configuration_Unloaded(object sender, RoutedEventArgs e)
	{
		if (host_window != null)
			host_window.Activated -= HostWindow_Activated;
		host_window = null;
		if (view_model != null)
		{
			view_model.PropertyChanged -= ViewModel_PropertyChanged;
			view_model.Defaults.CollectionChanged -= Defaults_CollectionChanged;
		}
		view_model = null;
	}

	private void HostWindow_Activated(object? sender, System.EventArgs e) => RefreshDefaultBrowserStatus();

	private void RefreshDefaultBrowserStatus()
	{
		if (DataContext is ConfigurationViewModel viewModel)
			viewModel.RefreshDefaultBrowserStatus();
	}

	private Window? host_window;

	private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(IApplicationSettings.ThemeMode))
			return;
		ApplyContentTheme();
	}

	private void OnRequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
	{
		_ = System.Diagnostics.Process.Start(
			new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }
		);
		e.Handled = true;
	}

	private void ApplyContentTheme()
	{
		App.GetContentThemeBrushes(out var background, out var foreground);
		Background = background;
		Foreground = foreground;
	}

	private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!ReferenceEquals(e.OriginalSource, Tabs))
		{
			return;
		}

		EnsureFeedbackViewModelLoaded();
		// Profile discovery doesn't announce new profiles, so check again whenever a tab is opened.
		UpdateProfileColumn();
	}

	private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ConfigurationViewModel.HasAnyProfiles))
			UpdateProfileColumn();
	}

	/// <summary>
	/// Hides the profile column of the rules grid when no browser has profiles, and gives its width to the pattern.
	/// A column isn't part of the visual tree, so its visibility is set here instead of through a binding.
	/// </summary>
	private void UpdateProfileColumn()
	{
		if (view_model == null)
		{
			return;
		}

		var visibility = view_model.HasAnyProfiles ? Visibility.Visible : Visibility.Collapsed;
		if (ProfileColumn.Visibility == visibility)
		{
			return;
		}

		ProfileColumn.Visibility = visibility;
		FitPatternColumn();
	}

	private ConfigurationViewModel? view_model;

	/// <summary>
	/// Refits the pattern column when the visible width of the rules grid changes.
	/// Star widths can't fill the visible width, because they share the whole scrollable width instead.
	/// </summary>
	private void RulesGrid_ScrollChanged(object sender, ScrollChangedEventArgs e)
	{
		if (e.ViewportWidthChange == 0 || e.OriginalSource is not ScrollViewer { TemplatedParent: DataGrid })
		{
			return;
		}

		rules_viewport = (ScrollViewer)e.OriginalSource;
		FitPatternColumn();
	}

	private void Defaults_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => FitPatternColumn();

	private void RulesGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
	{
		if (e.Column == PatternColumn)
		{
			// The edited value is committed after this event, so measure once it is in place.
			Dispatcher.BeginInvoke(FitPatternColumn);
		}
	}

	/// <summary>
	/// Sizes the pattern column to its longest pattern, at most the space that keeps the match type, pattern,
	/// browser, profile and delete columns in view. The less-used columns after them are scrolled into view.
	/// </summary>
	private void FitPatternColumn()
	{
		if (rules_viewport == null)
		{
			return;
		}

		var used = RulesGrid.CellsPanelHorizontalOffset;
		foreach (var column in (DataGridColumn[])[MatchByColumn, BrowserColumn, ProfileColumn, DeleteColumn])
		{
			if (column.Visibility == Visibility.Visible)
			{
				used += column.Width.DisplayValue;
			}
		}

		var available = Math.Floor(rules_viewport.ViewportWidth - used);
		var wanted = Math.Ceiling(MeasurePatterns()) + PatternCellPadding;
		PatternColumn.Width = new DataGridLength(Math.Max(PatternColumn.MinWidth, Math.Min(wanted, available)));
	}

	/// <summary>
	/// The width of the widest pattern, or of the column header when that is wider.
	/// </summary>
	private double MeasurePatterns()
	{
		var typeface = new Typeface(
			RulesGrid.FontFamily,
			RulesGrid.FontStyle,
			RulesGrid.FontWeight,
			RulesGrid.FontStretch
		);
		var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
		var texts = (view_model?.Defaults.Select(rule => rule.Pattern) ?? []).Append(Strings.Defaults_Pattern);
		return texts.Max(text =>
			string.IsNullOrEmpty(text)
				? 0
				: new FormattedText(
					text,
					CultureInfo.CurrentUICulture,
					FlowDirection,
					typeface,
					RulesGrid.FontSize,
					Brushes.Black,
					pixelsPerDip
				).WidthIncludingTrailingWhitespace
		);
	}

	// The cell's text padding (5 on each side), its borders, and a little room before the next column.
	private const double PatternCellPadding = 24;

	private ScrollViewer? rules_viewport;

	private void EnsureFeedbackViewModelLoaded()
	{
		var hasLocalFeedbackDataContext =
			FeedbackContentRoot.ReadLocalValue(DataContextProperty) != DependencyProperty.UnsetValue;
		if (
			!FeedbackTab.IsSelected
			|| hasLocalFeedbackDataContext
			|| DataContext is not ConfigurationViewModel viewModel
		)
		{
			return;
		}

		FeedbackContentRoot.DataContext = new FeedbackViewModel(
			viewModel.Settings,
			App.Services.GetService<InMemoryLogBuffer>(),
			App.Services.GetService<DiagnosticFileLog>()
		);
	}
}
