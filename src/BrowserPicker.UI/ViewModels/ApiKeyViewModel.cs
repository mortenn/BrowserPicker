using System.Windows.Input;
using BrowserPicker.Common.Framework;
using BrowserPicker.Windows;

namespace BrowserPicker.UI.ViewModels;

/// <summary>
/// The key field shown in the Security tab below a lookup that needs the user's own API key.
/// Keys are saved in Windows Credential Manager, never in the settings file.
/// </summary>
public sealed class ApiKeyViewModel(StoredApiKey storedKey, string savedText, string missingText) : ModelBase
{
	private DelegateCommand? save;
	private DelegateCommand? remove;
	private string input = string.Empty;

	/// <summary>
	/// The key being typed. Cleared once it is saved.
	/// </summary>
	public string Input
	{
		get => input;
		set
		{
			if (SetProperty(ref input, value))
			{
				save?.RaiseCanExecuteChanged();
			}
		}
	}

	public string Status => HasKey() ? savedText : missingText;

	public ICommand Save => save ??= new DelegateCommand(SaveInput, HasInput);

	public ICommand Remove => remove ??= new DelegateCommand(RemoveKey, HasKey);

	private bool HasInput() => !string.IsNullOrWhiteSpace(Input);

	private bool HasKey() => storedKey.Read() != null;

	private void SaveInput() => Refresh(storedKey.Save(Input));

	private void RemoveKey() => Refresh(storedKey.Delete());

	private void Refresh(bool succeeded)
	{
		if (succeeded)
		{
			Input = string.Empty;
		}
		OnPropertyChanged(nameof(Status));
		remove?.RaiseCanExecuteChanged();
	}
}
