using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using BrowserPicker.Common;
using BrowserPicker.Common.Framework;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

public enum ConnectionCheckIndicatorState
{
	NotScanned,
	Good,
	Warning,
	Error,
	Unresolved,
}

public sealed class ConnectionCheckViewModel : ModelBase
{
	private readonly Uri? uri;
	private readonly bool include_certificate_records;
	private readonly bool skip_confirmation;
	private readonly IReadOnlyList<IExternalLookup> lookups = [];
	private CancellationTokenSource? cancellation;
	private string status = Strings.ConnectionCheck_StatusReady;
	private string? reportText;
	private ConnectionCheckIndicatorState result_state;
	private bool has_summary;
	private bool is_running;
	private bool has_started;
	private bool can_start;

#if DEBUG
	public ConnectionCheckViewModel()
		: this(
			new Uri("https://github.com/mortenn/BrowserPicker"),
			includeCertificateRecords: true,
			skipConfirmation: false
		) { }
#endif

	public ConnectionCheckViewModel(
		Uri uri,
		bool includeCertificateRecords,
		bool skipConfirmation,
		IReadOnlyList<IExternalLookup>? externalLookups = null
	)
	{
		this.uri = uri;
		include_certificate_records = includeCertificateRecords;
		skip_confirmation = skipConfirmation;
		lookups = externalLookups ?? [];
		can_start = true;
		var connectionText = includeCertificateRecords
			? string.Format(Strings.ConnectionCheck_ConfirmWithRecords, uri.Host)
			: string.Format(Strings.ConnectionCheck_Confirm, uri.Host);
		ConfirmText = string.Join(
			" ",
			lookups.Select(lookup => lookup.DescribeRequest(uri)).Where(text => text != null).Prepend(connectionText)
		);
	}

	public ConnectionCheckViewModel(string unavailableReason)
	{
		ConfirmText = unavailableReason;
		Status = Strings.ConnectionCheck_StatusUnavailable;
		ReportText = unavailableReason;
		HasStarted = true;
		can_start = false;
	}

	public event EventHandler? CloseRequested;

	public string ConfirmText { get; }

	public bool SkipConfirmation => skip_confirmation;

	public ConnectionCheckIndicatorState ResultState
	{
		get => result_state;
		private set => SetProperty(ref result_state, value);
	}

	public ObservableCollection<ConnectionCheckDetailViewModel> Details { get; } = [];

	public ObservableCollection<ConnectionCheckSectionViewModel> Sections { get; } = [];

	public ConnectionCheckSectionViewModel? OverviewSection => Sections.FirstOrDefault(section => section.IsOverview);

	public IEnumerable<ConnectionCheckSectionViewModel> CollapsibleSections =>
		Sections.Where(section => !section.IsOverview);

	public string Status
	{
		get => status;
		private set => SetProperty(ref status, value);
	}

	public string? ReportText
	{
		get => reportText;
		private set
		{
			if (SetProperty(ref reportText, value))
			{
				OnPropertyChanged(nameof(HasReportText));
			}
		}
	}

	public bool HasReportText => !string.IsNullOrWhiteSpace(ReportText);

	public bool HasSummary
	{
		get => has_summary;
		private set
		{
			if (SetProperty(ref has_summary, value))
			{
				OnPropertyChanged(nameof(OverviewSection));
				OnPropertyChanged(nameof(CollapsibleSections));
			}
		}
	}

	public bool IsRunning
	{
		get => is_running;
		private set
		{
			if (SetProperty(ref is_running, value))
			{
				start?.RaiseCanExecuteChanged();
				cancel?.RaiseCanExecuteChanged();
				close?.RaiseCanExecuteChanged();
			}
		}
	}

	public bool HasStarted
	{
		get => has_started;
		private set
		{
			if (SetProperty(ref has_started, value))
			{
				start?.RaiseCanExecuteChanged();
			}
		}
	}

	public ICommand Start => start ??= new DelegateCommand(() => _ = StartAsync(), () => can_start && !HasStarted);

	public ICommand Cancel => cancel ??= new DelegateCommand(CancelCheck, () => IsRunning);

	public ICommand Close => close ??= new DelegateCommand(RequestClose, () => !IsRunning);

	public void StartIfRequested()
	{
		if (SkipConfirmation)
		{
			_ = StartAsync();
		}
	}

	private async Task StartAsync()
	{
		if (uri == null || IsRunning)
		{
			return;
		}

		HasStarted = true;
		IsRunning = true;
		Status = Strings.ConnectionCheck_StatusRunning;
		ReportText = null;
		HasSummary = false;
		Details.Clear();
		Sections.Clear();
		cancellation = new CancellationTokenSource();

		try
		{
			try
			{
				var summary = await TlsCertificateSummary.InspectAsync(
					uri,
					include_certificate_records,
					cancellation.Token
				);
				Status = Strings.ConnectionCheck_StatusComplete;
				SetSummary(summary);
			}
			catch (OperationCanceledException) when (!cancellation.Token.IsCancellationRequested)
			{
				// Timed out rather than canceled by the user: still run the lookups.
				Status = Strings.ConnectionCheck_StatusCanceled;
				ReportText = Strings.ConnectionCheck_ReportCanceled;
				ResultState = ConnectionCheckIndicatorState.NotScanned;
			}
			catch (SocketException ex)
			{
				Status = Strings.ConnectionCheck_StatusFailed;
				ReportText = string.Format(Strings.ConnectionCheck_ReportFailed, ex.Message);
				ResultState = IsDnsResolutionFailure(ex)
					? ConnectionCheckIndicatorState.Unresolved
					: ConnectionCheckIndicatorState.Error;
			}
			catch (Exception ex) when (ex is AuthenticationException or IOException or InvalidOperationException)
			{
				Status = Strings.ConnectionCheck_StatusFailed;
				ReportText = string.Format(Strings.ConnectionCheck_ReportFailed, ex.Message);
				ResultState = ConnectionCheckIndicatorState.Error;
			}

			await RunExternalLookupsAsync(uri, cancellation.Token);
		}
		catch (OperationCanceledException)
		{
			Status = Strings.ConnectionCheck_StatusCanceled;
			ReportText = Strings.ConnectionCheck_ReportCanceled;
			ResultState = ConnectionCheckIndicatorState.NotScanned;
		}
		finally
		{
			cancellation?.Dispose();
			cancellation = null;
			IsRunning = false;
		}
	}

	/// <summary>
	/// Adds one section per opt-in external lookup. Their results never change <see cref="ResultState"/>:
	/// a lookup that fails or finds nothing is not a sign that the connection is unsafe.
	/// </summary>
	private async Task RunExternalLookupsAsync(Uri target, CancellationToken cancellationToken)
	{
		if (lookups.Count == 0)
		{
			return;
		}

		var connectionStatus = Status;
		Status = Strings.ConnectionCheck_StatusLookingUp;
		var results = await Task.WhenAll(lookups.Select(lookup => lookup.LookupAsync(target, cancellationToken)));
		Status = connectionStatus;

		if (!HasSummary)
		{
			// The TLS check failed, so there is no overview yet; keep its error next to the lookup results.
			AddSection(
				Strings.ConnectionCheck_SectionOverview,
				string.Empty,
				[
					new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelTarget, target.ToString()),
					new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_RowConnection, ReportText),
				],
				isOverview: true
			);
			ReportText = null;
		}

		foreach (var result in results)
		{
			AddSection(
				result.Title,
				result.Summary,
				result.Details.Select(detail => new ConnectionCheckDetailViewModel(detail.Key, detail.Value))
			);
		}

		HasSummary = true;
		OnPropertyChanged(nameof(OverviewSection));
		OnPropertyChanged(nameof(CollapsibleSections));
	}

	private void CancelCheck()
	{
		cancellation?.Cancel();
	}

	private void RequestClose()
	{
		CloseRequested?.Invoke(this, EventArgs.Empty);
	}

	private void SetSummary(TlsCertificateSummary summary)
	{
		Details.Clear();
		Sections.Clear();
		AddSection(
			Strings.ConnectionCheck_SectionOverview,
			string.Empty,
			[
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelTarget, summary.Uri.ToString()),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelValidation, summary.ValidationText),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelHostMatch, summary.HostMatchText),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelChain, summary.ChainText),
			],
			isOverview: true
		);
		AddSection(
			Strings.ConnectionCheck_SectionCertificate,
			FormatCertificateValidity(GetCertificateValidity(summary)),
			[
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelIssuer, summary.Issuer),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelSubject, summary.Subject),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelCommonName, summary.CommonName),
				new ConnectionCheckDetailViewModel(
					Strings.ConnectionCheck_LabelSanDnsNames,
					summary.SubjectAlternativeNamesText
				),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelValidFrom, summary.ValidFromText),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelExpires, summary.ExpiresText),
			]
		);
		AddSection(
			Strings.ConnectionCheck_SectionEncryption,
			summary.CipherStrengthName ?? Strings.ConnectionCheck_CipherUnknown,
			[
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelProtocol, summary.ProtocolText),
				new ConnectionCheckDetailViewModel(
					Strings.ConnectionCheck_LabelCipherStrength,
					summary.CipherStrengthText
				),
				new ConnectionCheckDetailViewModel(Strings.ConnectionCheck_LabelCipherSuite, summary.CipherSuiteText),
			]
		);
		AddSection(
			Strings.ConnectionCheck_SectionTransparency,
			FormatRecordsSummary(summary.CertificateAuthorityAuthorization, summary.TransparencyState),
			[
				new ConnectionCheckDetailViewModel(
					Strings.ConnectionCheck_LabelCaa,
					summary.CertificateAuthorityAuthorizationText
				),
				new ConnectionCheckDetailViewModel(
					Strings.ConnectionCheck_LabelCertificateTransparency,
					summary.CertificateTransparencyText
				),
			]
		);
		ReportText = null;
		ResultState = ClassifySummary(summary);
		HasSummary = true;
	}

	/// <summary>
	/// Adds a section with the rows that have a value. The overview section is shown above the others
	/// and is found by <paramref name="isOverview"/>, not by its title, because the title is translated.
	/// </summary>
	private void AddSection(
		string title,
		string summary,
		IEnumerable<ConnectionCheckDetailViewModel> details,
		bool isOverview = false
	)
	{
		var rows = details.Where(detail => !string.IsNullOrWhiteSpace(detail.Value)).ToArray();
		if (rows.Length > 0)
		{
			Sections.Add(new ConnectionCheckSectionViewModel(title, summary, rows, isOverview));
			foreach (var row in rows)
			{
				Details.Add(row);
			}
		}
	}

	private static CertificateValidity GetCertificateValidity(TlsCertificateSummary summary)
	{
		var now = DateTimeOffset.Now;
		if (summary.ValidFrom > now)
		{
			return CertificateValidity.NotYetValid;
		}

		return summary.Expires <= now.AddDays(30) ? CertificateValidity.Expiring : CertificateValidity.Valid;
	}

	private static string FormatCertificateValidity(CertificateValidity validity) =>
		validity switch
		{
			CertificateValidity.NotYetValid => Strings.ConnectionCheck_CertificateNotYetValid,
			CertificateValidity.Expiring => Strings.ConnectionCheck_CertificateExpiring,
			_ => Strings.ConnectionCheck_Valid,
		};

	private static string FormatRecordsSummary(
		CertificateAuthorityAuthorizationStatus caa,
		CertificateTransparencyState ct
	)
	{
		if (caa == CertificateAuthorityAuthorizationStatus.Aligned && ct == CertificateTransparencyState.LooksNormal)
		{
			return Strings.ConnectionCheck_CaaAligned;
		}

		if (caa == CertificateAuthorityAuthorizationStatus.NotChecked || ct == CertificateTransparencyState.NotChecked)
		{
			return Strings.ConnectionCheck_NotChecked;
		}

		return caa == CertificateAuthorityAuthorizationStatus.None
			? Strings.ConnectionCheck_RecordsNoCaa
			: Strings.ConnectionCheck_RecordsReview;
	}

	private static ConnectionCheckIndicatorState ClassifySummary(TlsCertificateSummary summary)
	{
		if (
			summary.PolicyErrors != System.Net.Security.SslPolicyErrors.None
			|| !summary.HostNameMatchesCertificate
			|| summary.ChainStatus.Count > 0
			|| summary.CipherStrength is TlsCipherStrength.Insecure or TlsCipherStrength.Weak
			|| summary.CertificateAuthorityAuthorization == CertificateAuthorityAuthorizationStatus.Unaligned
		)
		{
			return ConnectionCheckIndicatorState.Error;
		}

		if (
			GetCertificateValidity(summary) != CertificateValidity.Valid
			|| IsIncompleteTransparency(summary.CertificateAuthorityAuthorization, summary.TransparencyState)
			|| summary.CipherStrength is TlsCipherStrength.Unknown or TlsCipherStrength.NotPostQuantum
		)
		{
			return ConnectionCheckIndicatorState.Warning;
		}

		return ConnectionCheckIndicatorState.Good;
	}

	private static bool IsIncompleteTransparency(
		CertificateAuthorityAuthorizationStatus caa,
		CertificateTransparencyState ct
	)
	{
		return caa is CertificateAuthorityAuthorizationStatus.None or CertificateAuthorityAuthorizationStatus.NotChecked
			|| ct
				is CertificateTransparencyState.NotChecked
					or CertificateTransparencyState.NoEmbeddedTimestamps
					or CertificateTransparencyState.Inconclusive;
	}

	private static bool IsDnsResolutionFailure(SocketException ex)
	{
		return ex.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain;
	}

	private DelegateCommand? start;
	private DelegateCommand? cancel;
	private DelegateCommand? close;

	private enum CertificateValidity
	{
		Valid,
		Expiring,
		NotYetValid,
	}
}

public sealed record ConnectionCheckDetailViewModel(string Label, string? Value);

public sealed record ConnectionCheckSectionViewModel(
	string Title,
	string Summary,
	IReadOnlyList<ConnectionCheckDetailViewModel> Details,
	bool IsOverview = false
);
