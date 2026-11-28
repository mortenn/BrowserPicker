using System;
using System.Globalization;
using System.Windows.Data;
using BrowserPicker.Common;

namespace BrowserPicker.UI.Converters;

/// <summary>
/// Shortens a folder path for display with <see cref="FileFolder.Compact"/>. The parameter is the maximum
/// length in characters.
/// </summary>
public sealed class CompactPathConverter : IValueConverter
{
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		var maxLength =
			parameter is string text && int.TryParse(text, CultureInfo.InvariantCulture, out var length) ? length : 40;
		return value is string path ? FileFolder.Compact(path, maxLength) : value;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
		throw new NotSupportedException();
}
