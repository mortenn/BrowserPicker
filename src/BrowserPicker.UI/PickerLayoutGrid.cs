using System;
using System.Windows;
using System.Windows.Controls;

namespace BrowserPicker.UI;

/// <summary>
/// Grid for the picker content. When the window sizes to its content, the width comes from the widest child,
/// ignoring children marked with <see cref="IgnoreWidthProperty"/>, so a long URL wraps instead of widening the window.
/// </summary>
public sealed class PickerLayoutGrid : Grid
{
	private const double MaxAutoWidth = 900;

	/// <summary>Space kept free around an auto-sized window, including the window's own margins.</summary>
	private const double ScreenMargin = 64;

	/// <summary>Marks a child that should not affect the automatic width.</summary>
	public static readonly DependencyProperty IgnoreWidthProperty = DependencyProperty.RegisterAttached(
		"IgnoreWidth",
		typeof(bool),
		typeof(PickerLayoutGrid),
		new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure)
	);

	public static bool GetIgnoreWidth(DependencyObject element) => (bool)element.GetValue(IgnoreWidthProperty);

	public static void SetIgnoreWidth(DependencyObject element, bool value) =>
		element.SetValue(IgnoreWidthProperty, value);

	protected override Size MeasureOverride(Size constraint)
	{
		// An auto-sizing window passes the largest size Windows allows, not infinity, so check its mode as well.
		var mode = Window.GetWindow(this)?.SizeToContent ?? SizeToContent.Manual;
		var autoWidth =
			double.IsInfinity(constraint.Width) || mode is SizeToContent.Width or SizeToContent.WidthAndHeight;
		var autoHeight =
			double.IsInfinity(constraint.Height) || mode is SizeToContent.Height or SizeToContent.WidthAndHeight;

		// The base Grid scrolls the browser list once the height is limited.
		var height = autoHeight
			? Math.Min(constraint.Height, Math.Max(MinHeight, SystemParameters.WorkArea.Height - ScreenMargin))
			: constraint.Height;
		if (!autoWidth)
		{
			return base.MeasureOverride(new Size(constraint.Width, height));
		}

		var width = MinWidth;
		foreach (UIElement child in InternalChildren)
		{
			if (GetIgnoreWidth(child))
			{
				continue;
			}

			child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			width = Math.Max(width, child.DesiredSize.Width);
		}

		var cap = Math.Max(MinWidth, Math.Min(MaxAutoWidth, SystemParameters.WorkArea.Width - ScreenMargin));
		// Round up so layout rounding cannot trim the widest name.
		width = Math.Min(Math.Min(Math.Ceiling(width), cap), constraint.Width);
		var desired = base.MeasureOverride(new Size(width, height));
		return new Size(Math.Max(width, desired.Width), desired.Height);
	}
}
