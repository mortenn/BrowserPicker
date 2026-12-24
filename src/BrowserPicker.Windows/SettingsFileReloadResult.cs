namespace BrowserPicker.Windows;

/// <summary>
/// The outcome of <see cref="JsonAppSettings.ReloadFromFile"/>.
/// </summary>
public enum SettingsFileReloadResult
{
	/// <summary>The file has the text this instance last read or wrote, or it does not exist. Nothing was applied.</summary>
	Unchanged,

	/// <summary>The file changed and its settings were applied.</summary>
	Reloaded,

	/// <summary>The file changed but has errors. The settings in use were kept, and saving is paused until it is fixed.</summary>
	Invalid,

	/// <summary>The file could not be read, usually because another program has it locked. Try again later.</summary>
	Unavailable,
}
