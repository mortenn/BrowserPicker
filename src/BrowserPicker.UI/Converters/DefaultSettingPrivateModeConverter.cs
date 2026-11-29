using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using BrowserPicker.Common;
using BrowserPicker.UI.ViewModels;

namespace BrowserPicker.UI.Converters;

/// <summary>
/// True when the browser referenced by a default rule row can open in private mode, or is not found.
/// Values: [0] browser id or name, [1] browser choices.
/// </summary>
public sealed class DefaultSettingPrivateModeConverter : IMultiValueConverter
{
	public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		if (
			values.Length < 2
			|| values[0] is not string browserKey
			|| values[1] is not IEnumerable<BrowserViewModel> choices
		)
		{
			return true;
		}

		var browser = choices.FirstOrDefault(c => c.Model.Id == browserKey || c.Model.Name == browserKey);
		return browser == null || DefaultSetting.LaunchesPrivate(true, browser.Model);
	}

	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
		throw new NotSupportedException();
}
