using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.Common;

/// <summary>
/// A rule <b>Remember</b> can create for the current link.
/// </summary>
/// <param name="Label">Translated name of what the rule covers, such as the host or the path.</param>
/// <param name="Type">The match type of the rule.</param>
/// <param name="Pattern">The pattern of the rule.</param>
public sealed record RememberScope(string Label, MatchType Type, string Pattern)
{
	/// <summary>
	/// Text for screen readers.
	/// </summary>
	public override string ToString() => $"{Pattern}, {Label}";
}

/// <summary>
/// The state of <b>Remember</b> in the picker: whether to create a rule for the browser the user picks, and what
/// that rule covers. Follows the link when it is edited or resolved while the picker is open.
/// </summary>
public sealed class RememberChoice : ModelBase
{
	private readonly UrlHandler url;
	private RememberScope? selected_scope;
	private bool enabled;
	private bool only_from_source_app;

	/// <summary>
	/// Starts with <b>Remember</b> off and the link's default scope selected.
	/// </summary>
	/// <param name="url">The link being opened.</param>
	/// <param name="sourceApp">The detected source app, already normalised, or null when it is unknown.</param>
	public RememberChoice(UrlHandler url, string? sourceApp)
	{
		this.url = url;
		SourceApp = sourceApp;
		Scopes = GetScopes(url.DisplayURL);
		selected_scope = Scopes.FirstOrDefault();
		url.PropertyChanged += Url_PropertyChanged;
	}

	/// <summary>
	/// Gets or sets whether a rule is created for the browser the user picks. Turning it off also turns off
	/// <see cref="OnlyFromSourceApp"/>.
	/// </summary>
	public bool Enabled
	{
		get => enabled;
		set
		{
			if (SetProperty(ref enabled, value) && !value)
			{
				OnlyFromSourceApp = false;
			}
		}
	}

	/// <summary>
	/// What can be remembered for the current link, starting with the default; empty when nothing can.
	/// </summary>
	public IReadOnlyList<RememberScope> Scopes { get; private set; }

	/// <summary>
	/// Gets or sets what the rule covers. Choosing another scope turns on <see cref="Enabled"/>.
	/// A list control clears its selection while its items are replaced, so null is ignored.
	/// </summary>
	public RememberScope? SelectedScope
	{
		get => selected_scope;
		set
		{
			if (value == null || !SetProperty(ref selected_scope, value))
			{
				return;
			}
			OnPropertyChanged(nameof(Description));
			Enabled = true;
		}
	}

	/// <summary>
	/// Gets or sets whether the rule only applies to links from <see cref="SourceApp"/>. Turning it on also turns on
	/// <see cref="Enabled"/>.
	/// </summary>
	public bool OnlyFromSourceApp
	{
		get => only_from_source_app;
		set
		{
			if (SetProperty(ref only_from_source_app, value) && value)
			{
				Enabled = true;
			}
		}
	}

	/// <summary>
	/// The app the link came from, or null when it is unknown.
	/// </summary>
	public string? SourceApp { get; }

	/// <summary>
	/// True when the rule can be limited to <see cref="SourceApp"/>.
	/// </summary>
	public bool HasSourceApp => SourceApp != null;

	/// <summary>
	/// Label for <see cref="OnlyFromSourceApp"/>.
	/// </summary>
	public string OnlyFromSourceAppLabel => string.Format(Strings.Picker_RememberOnlyFromApp, SourceApp);

	/// <summary>
	/// Explains <see cref="OnlyFromSourceApp"/>.
	/// </summary>
	public string OnlyFromSourceAppToolTip => string.Format(Strings.Picker_RememberOnlyFromAppToolTip, SourceApp);

	/// <summary>
	/// True when there is something to remember for the current link.
	/// </summary>
	public bool CanRemember => Scopes.Count > 0;

	/// <summary>
	/// True when the current link is a file, which is remembered by its folder.
	/// </summary>
	public bool IsFolder => selected_scope?.Type == MatchType.Folder;

	/// <summary>
	/// True when there is more than one scope to choose from.
	/// </summary>
	public bool HasSeveralScopes => Scopes.Count > 1;

	/// <summary>
	/// True when there is a single scope, which is shown as text instead of a list.
	/// </summary>
	public bool HasSingleScope => Scopes.Count == 1;

	/// <summary>
	/// The label of <see cref="Enabled"/> for screen readers, including the pattern to remember.
	/// </summary>
	public string Description =>
		(IsFolder ? Strings.Picker_RememberFolder : Strings.Picker_Remember) + selected_scope?.Pattern;

	/// <summary>
	/// Builds the rule to add when the user has picked a browser.
	/// </summary>
	/// <param name="browser">Id of the browser the user picked.</param>
	/// <returns>The rule, or null when nothing should be remembered.</returns>
	public DefaultSetting? CreateRule(string browser) =>
		enabled && selected_scope is { } scope
			? new DefaultSetting(
				scope.Type,
				scope.Pattern,
				browser,
				initialSourceApp: only_from_source_app ? SourceApp : null
			)
			: null;

	private void Url_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(UrlHandler.DisplayURL))
		{
			return;
		}

		var previous = selected_scope;
		Scopes = GetScopes(url.DisplayURL);
		var match =
			Scopes.FirstOrDefault(scope => scope.Label == previous?.Label)
			?? Scopes.FirstOrDefault(scope => scope.Pattern == previous?.Pattern);
		selected_scope = match ?? Scopes.FirstOrDefault();
		if (match == null)
		{
			// The chosen scope is gone, and the default one may cover more than the user asked for.
			Enabled = false;
		}

		OnPropertyChanged(nameof(Scopes));
		OnPropertyChanged(nameof(CanRemember));
		OnPropertyChanged(nameof(IsFolder));
		OnPropertyChanged(nameof(HasSeveralScopes));
		OnPropertyChanged(nameof(HasSingleScope));
		OnPropertyChanged(nameof(Description));
		// After Scopes, so a list control selects from the new items.
		OnPropertyChanged(nameof(SelectedScope));
	}

	/// <summary>
	/// The scopes for a link. Files offer only their folder. Other links offer the host, then the domain and the
	/// path when they differ from it. Each one matches <paramref name="link"/>.
	/// </summary>
	private static List<RememberScope> GetScopes(string? link)
	{
		var scopes = new List<RememberScope>();
		if (!Uri.TryCreate(link, UriKind.Absolute, out var uri))
		{
			return scopes;
		}

		if (uri.IsFile)
		{
			if (FileFolder.Of(uri) is { } folder)
			{
				scopes.Add(new RememberScope(Strings.MatchType_Folder, MatchType.Folder, folder));
			}
			return scopes;
		}

		if (string.IsNullOrWhiteSpace(uri.Host))
		{
			return scopes;
		}
		scopes.Add(new RememberScope(Strings.Picker_RememberScopeHost, MatchType.Hostname, uri.Host));

		// Take the domain from the end of the host, which Hostname rules are compared with: the registrable domain is
		// in its ASCII form, which would not match a host such as www.bücher.example.
		if (UrlSecurityPresentation.FromDisplayUrl(link).RegistrableDomain is { } registrable)
		{
			var extraLabels = uri.Host.TrimEnd('.').Split('.').Length - registrable.Split('.').Length;
			if (extraLabels > 0)
			{
				var domain = string.Join('.', uri.Host.Split('.').Skip(extraLabels));
				scopes.Add(new RememberScope(Strings.Picker_RememberScopeDomain, MatchType.Hostname, domain));
			}
		}

		if (GetPathPrefix(link, uri.Scheme) is { } prefix)
		{
			scopes.Add(new RememberScope(Strings.Picker_RememberScopePath, MatchType.Prefix, prefix));
		}
		return scopes;
	}

	/// <summary>
	/// The link up to and including the last slash of its path, for example <c>https://example.com/wiki/</c> for
	/// <c>https://example.com/wiki/Home?edit=1</c>. It is cut from the link as written, because Prefix rules are
	/// compared with that text and match case.
	/// </summary>
	/// <returns>
	/// The prefix, or null when it would add nothing to the host, or when the link has a user name or password: a
	/// prefix without them would not match, and they must not end up in the settings file.
	/// </returns>
	private static string? GetPathPrefix(string link, string scheme)
	{
		if (!link.StartsWith(scheme + "://", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		var authority = scheme.Length + 3;
		var path = link.IndexOfAny(['/', '\\', '?', '#'], authority);
		if (path < 0 || link[path] != '/' || link.IndexOf('@', authority, path - authority) >= 0)
		{
			return null;
		}

		var end = link.IndexOfAny(['?', '#'], path);
		var lastSlash = link.LastIndexOf('/', (end < 0 ? link.Length : end) - 1);
		return lastSlash > path ? link[..(lastSlash + 1)] : null;
	}
}
