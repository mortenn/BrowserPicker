using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BrowserPicker.Common;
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
			view_model.PropertyChanged += ViewModel_PropertyChanged;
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
			view_model.PropertyChanged -= ViewModel_PropertyChanged;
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
	/// Sizes the pattern column so the match type, pattern, browser, profile and delete columns fill the visible
	/// width of the rules grid. The less-used columns after them stay out of view until the grid is scrolled.
	/// Star widths can't do this, because they share the whole scrollable width instead.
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

		var width = Math.Floor(rules_viewport.ViewportWidth - used);
		PatternColumn.Width = new DataGridLength(Math.Max(PatternColumn.MinWidth, width));
		_ = Dispatcher.BeginInvoke(TrimPatternColumnOverflow, System.Windows.Threading.DispatcherPriority.Loaded);
	}

	/// <summary>
	/// The column widths don't include the pixels the grid adds around its cells, so after layout the delete
	/// column can end a few pixels past the visible width. Measure where it really ends and give the overflow
	/// back from the pattern column, so the delete button is never clipped.
	/// </summary>
	private void TrimPatternColumnOverflow()
	{
		if (rules_viewport == null || rules_viewport.HorizontalOffset > 0)
		{
			return;
		}

		var deleteHeader = FindColumnHeader(RulesGrid, DeleteColumn);
		if (deleteHeader == null || !deleteHeader.IsVisible)
		{
			return;
		}

		var right = deleteHeader
			.TransformToAncestor(rules_viewport)
			.Transform(new Point(deleteHeader.ActualWidth, 0))
			.X;
		var overflow = Math.Ceiling(right - rules_viewport.ViewportWidth);
		if (overflow <= 0)
		{
			return;
		}

		PatternColumn.Width = new DataGridLength(
			Math.Max(PatternColumn.MinWidth, PatternColumn.Width.DisplayValue - overflow)
		);
	}

	private static DataGridColumnHeader? FindColumnHeader(DependencyObject parent, DataGridColumn column)
	{
		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			var child = VisualTreeHelper.GetChild(parent, i);
			if (child is DataGridColumnHeader header && header.Column == column)
			{
				return header;
			}

			if (FindColumnHeader(child, column) is { } found)
			{
				return found;
			}
		}

		return null;
	}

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
