using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BrowserPicker.Common.Tests;

public sealed class FaviconLookupTests : IDisposable
{
	private const string OneTimeLink = "/reset/abc?token=secret";

	private const int MaxIconBytes = 512 * 1024;

	private static readonly byte[] Icon = [0, 0, 1, 0, 1, 0, 16, 16];
	private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10];

	private readonly string cache_folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

	[Fact]
	public async Task LoadsFaviconIcoWithoutRequestingTheLink()
	{
		using var server = new SiteServer(new() { ["/favicon.ico"] = Icon });

		var handler = await LookUp(server);

		handler.FavIcon.Should().Equal(Icon);
		server.Requests.Should().Equal("/favicon.ico");
	}

	[Theory]
	[InlineData("<link rel=\"icon\" href=\"/img/icon.png\">")]
	[InlineData("<link rel='shortcut icon' type='image/png' href='img/icon.png' />")]
	[InlineData("<link href=/img/icon.png rel=icon>")]
	[InlineData("<link rel=\"icon\" href=\"/icon.svg\"><link rel=\"icon\" href=\"/img/icon.png\">")]
	[InlineData("<link rel=\"icon\" href=\"https://cdn.example/icon.png\"><link rel=\"icon\" href=\"/img/icon.png\">")]
	[InlineData("<link rel=\"apple-touch-icon\" href=\"/touch.png\"><link rel=\"icon\" href=\"/img/icon.png\">")]
	public async Task FallsBackToTheIconDeclaredOnTheRootPage(string head)
	{
		using var server = new SiteServer(new() { ["/"] = Html(head), ["/img/icon.png"] = Png });

		var handler = await LookUp(server);

		handler.FavIcon.Should().Equal(Png);
		server.Requests.Should().Equal("/favicon.ico", "/", "/img/icon.png");
	}

	[Fact]
	public async Task FallsBackWhenFaviconIcoIsAnHtmlPage()
	{
		var page = Html("<link rel=\"icon\" href=\"/icon.png\">");
		using var server = new SiteServer(
			new()
			{
				["/favicon.ico"] = page,
				["/"] = page,
				["/icon.png"] = Png,
			}
		);

		var handler = await LookUp(server);

		handler.FavIcon.Should().Equal(Png);
		server.Requests.Should().Equal("/favicon.ico", "/", "/icon.png");
	}

	[Theory]
	[InlineData("")]
	[InlineData("<link rel=\"icon\" href=\"https://cdn.example/icon.png\">")]
	[InlineData("<link rel=\"icon\" href=\"file:///c:/icon.png\">")]
	[InlineData("<link rel=\"icon\" href=\"data:image/png;base64,iVBORw0KGgo=\">")]
	public async Task RequestsNothingElseWhenTheRootPageHasNoUsableIcon(string head)
	{
		using var server = new SiteServer(new() { ["/"] = Html(head) });

		var handler = await LookUp(server);

		handler.FavIcon.Should().BeNull();
		server.Requests.Should().Equal("/favicon.ico", "/");
	}

	[Fact]
	public async Task DoesNotRequestTheLinkWhileThePickerPrepares()
	{
		using var server = new SiteServer([]);
		var handler = CreateHandler(server);

		await handler.Start(TestContext.Current.CancellationToken);

		// The lookup runs in the background; without an icon it ends with the root page.
		var requested = SpinWait.SpinUntil(() => server.Requests.Length >= 2, TimeSpan.FromSeconds(5));
		requested.Should().BeTrue();
		server.Requests.Should().Equal("/favicon.ico", "/");
	}

	[Fact]
	public async Task StopsReadingThePageOnceTheIconIsFound()
	{
		// The page never ends, so reading all of it would run into the timeout.
		using var server = new SiteServer(
			new() { ["/"] = Html("<link rel=\"icon\" href=\"/icon.png\">"), ["/icon.png"] = Png },
			endless: "/"
		);

		var handler = await LookUp(server);

		handler.FavIcon.Should().Equal(Png);
	}

	[Theory]
	[InlineData(1000)] // The link crosses the end of the first 1 KB chunk.
	[InlineData(60 * 1024)]
	public async Task FindsAnIconDeclaredFurtherDownTheHead(int offset)
	{
		using var server = new SiteServer(
			new()
			{
				["/"] = Html(new string(' ', offset) + "<link rel=\"icon\" href=\"/icon.png\">"),
				["/icon.png"] = Png,
			}
		);

		var handler = await LookUp(server);

		handler.FavIcon.Should().Equal(Png);
	}

	[Theory]
	[InlineData("", 64 * 1024)] // Beyond the size limit.
	[InlineData("</head>", 2 * 1024)] // Beyond the head.
	public async Task IgnoresAnIconDeclaredBeyondTheLimits(string before, int offset)
	{
		using var server = new SiteServer(
			new()
			{
				["/"] = Html(before + new string(' ', offset) + "<link rel=\"icon\" href=\"/icon.png\">"),
				["/icon.png"] = Png,
			}
		);

		var handler = await LookUp(server);

		handler.FavIcon.Should().BeNull();
		server.Requests.Should().Equal("/favicon.ico", "/");
	}

	[Fact]
	public async Task IgnoresARootPageThatIsNotHtml()
	{
		using var server = new SiteServer(
			new() { ["/"] = Html("<link rel=\"icon\" href=\"/icon.png\">"), ["/icon.png"] = Png },
			contentType: "text/plain"
		);

		var handler = await LookUp(server);

		handler.FavIcon.Should().BeNull();
		server.Requests.Should().Equal("/favicon.ico", "/");
	}

	[Theory]
	[InlineData(MaxIconBytes, true)]
	[InlineData(MaxIconBytes + 1, false)]
	public async Task LoadsIconsUpToTheSizeLimit(int size, bool loaded)
	{
		var icon = new byte[size];
		Icon.CopyTo(icon, 0);
		using var server = new SiteServer(new() { ["/favicon.ico"] = icon });

		var handler = await LookUp(server);

		(handler.FavIcon?.Length).Should().Be(loaded ? size : null);
	}

	[Fact]
	public async Task StopsReadingAnIconOfUnknownLengthAtTheSizeLimit()
	{
		using var server = new SiteServer(new() { ["/favicon.ico"] = Icon }, endless: "/favicon.ico");

		var handler = await LookUp(server);

		handler.FavIcon.Should().BeNull();
		// Going on to the root page shows that the icon was given up at the limit, not at the timeout.
		server.Requests.Should().Equal("/favicon.ico", "/");
	}

	[Theory]
	[InlineData("/favicon.ico")]
	[InlineData("/")]
	public async Task IgnoresAConnectionLostWhileReading(string path)
	{
		using var server = new SiteServer(new() { [path] = path == "/" ? Html("") : Icon }, truncated: path);

		var handler = await LookUp(server);

		handler.FavIcon.Should().BeNull();
	}

	private async Task<UrlHandler> LookUp(SiteServer server)
	{
		var handler = CreateHandler(server);
		await handler.RefreshFavicon(FaviconSettings(), TestContext.Current.CancellationToken);
		return handler;
	}

	private UrlHandler CreateHandler(SiteServer server) =>
		new(NullLogger<UrlHandler>.Instance, server.Url(OneTimeLink), FaviconSettings())
		{
			FaviconCacheFolder = cache_folder,
		};

	private static SerializableSettings FaviconSettings() =>
		new()
		{
			ProbeRedirects = false,
			ProbeFavicons = true,
			FaviconsForDefaults = false,
		};

	private static byte[] Html(string head) =>
		Encoding.UTF8.GetBytes($"<!DOCTYPE html><html><head>{head}</head><body></body></html>");

	public void Dispose()
	{
		if (Directory.Exists(cache_folder))
		{
			Directory.Delete(cache_folder, recursive: true);
		}
	}

	/// <summary>
	/// A minimal HTTP server on the loopback address that records the path and query of each request and answers with
	/// the content for it, or with 404 Not Found when there is none. The content of the <c>endless</c> path is followed by
	/// zeros until the client disconnects; for the <c>truncated</c> path the connection closes before the declared length.
	/// </summary>
	private sealed class SiteServer : IDisposable
	{
		private readonly TcpListener listener = new(IPAddress.Loopback, 0);
		private readonly Dictionary<string, byte[]> content;
		private readonly string content_type;
		private readonly string? endless_path;
		private readonly string? truncated_path;
		private readonly ConcurrentQueue<string> requests = [];

		public SiteServer(
			Dictionary<string, byte[]> content,
			string contentType = "text/html; charset=utf-8",
			string? endless = null,
			string? truncated = null
		)
		{
			this.content = content;
			content_type = contentType;
			endless_path = endless;
			truncated_path = truncated;
			listener.Start();
			Serve();
		}

		public string[] Requests => [.. requests];

		public string Url(string path) => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{path}";

		private async void Serve()
		{
			try
			{
				while (true)
				{
					using var client = await listener.AcceptTcpClientAsync();
					try
					{
						await Answer(client.GetStream());
					}
					catch (IOException)
					{
						// The client stopped reading.
					}
				}
			}
			catch (Exception)
			{
				// The server was stopped. After any other error, the test that waits for an answer fails.
			}
		}

		private async Task Answer(NetworkStream stream)
		{
			using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
			var requestLine = await reader.ReadLineAsync() ?? string.Empty;
			while (!string.IsNullOrEmpty(await reader.ReadLineAsync())) { }

			var path = requestLine.Split(' ')[1];
			requests.Enqueue(path);
			var found = content.TryGetValue(path, out var body);
			body ??= [];
			var length = path == truncated_path ? body.Length + 100 : body.Length;
			var headers =
				$"HTTP/1.1 {(found ? "200 OK" : "404 Not Found")}\r\nContent-Type: {content_type}\r\n"
				+ (path == endless_path ? "" : $"Content-Length: {length}\r\n")
				+ "Connection: close\r\n\r\n";
			await stream.WriteAsync((byte[])[.. Encoding.ASCII.GetBytes(headers), .. body]);
			while (path == endless_path)
			{
				await stream.WriteAsync(new byte[4096]);
			}
		}

		public void Dispose() => listener.Stop();
	}
}
