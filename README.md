# Browser Picker

[![CI](https://github.com/mortenn/BrowserPicker/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mortenn/BrowserPicker/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/mortenn/BrowserPicker)](https://github.com/mortenn/BrowserPicker/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/mortenn/BrowserPicker/total)](https://github.com/mortenn/BrowserPicker/releases)
[![WinGet](https://img.shields.io/winget/v/mortenn.BrowserPicker)](https://github.com/microsoft/winget-pkgs/tree/master/manifests/m/mortenn/BrowserPicker)
[![License](https://img.shields.io/github/license/mortenn/BrowserPicker)](LICENSE)

Browser Picker is a default browser replacement for Windows. When you open a link outside a browser, it lets you pick which browser, profile or container opens it, or follows rules you set up.

![The picker window with three browsers. Firefox is running and shows its containers, and Chrome shows its profiles](docs/selector.png)

## Features

- **Pick per link**: choose a browser with the mouse or a key, optionally in private mode. See [The picker window](https://mortenn.github.io/BrowserPicker/picker.html).
- **Rules**: send links to a browser by host name, URL prefix, regular expression, folder or the app the link came from. See [Rules](https://mortenn.github.io/BrowserPicker/rules.html).
- **Profiles and containers**: installed browsers, Chromium profiles and Firefox profiles and containers are detected automatically. See [Browsers and profiles](https://mortenn.github.io/BrowserPicker/browsers.html).
- **The real target**: Safe Links are unwrapped locally and short links can be expanded, and you decide which network lookups happen. See [Security and network lookups](https://mortenn.github.io/BrowserPicker/security.html).
- **Portable**: run it without installing, with settings stored next to the executable. See [Install and set as default](https://mortenn.github.io/BrowserPicker/installation.html).

## Similar tools

Browser Picker is one of several link routers. It focuses on Windows, choosing a browser profile or Firefox container per link, preferring browsers that are already running, and checking links locally before any network lookup. If it doesn't fit your setup, these solve a similar problem:

- **Windows**
  - [Browser Chooser 2](https://bitbucket.org/gmyx/browserchooser2/src/master/) (no updates since 2018)
  - [BrowserSelect](https://github.com/zumoshi/BrowserSelect)
  - [BrowserSelector](https://apps.microsoft.com/detail/9p7fsldkdxh3) by Nikolas Fragkos (Microsoft Store)
  - [Hurl](https://github.com/U-C-S/Hurl)
- **Windows and Linux**
  - [Browser Tamer](https://www.aloneguid.uk/projects/bt/)
- **macOS**
  - [BrowserPicker](https://github.com/maoxiaoke/BrowserPicker) by maoxiaoke (a separate project from this one)
  - [Finicky](https://github.com/johnste/finicky)
  - [Browserosaurus](https://github.com/will-stone/browserosaurus) (archived), and projects based on it:
    - [Browseratops](https://github.com/riotrah/browseratops): a Windows fork (no updates since 2022)
    - [Browserino](https://github.com/AlexStrNik/Browserino): inspired by Browserosaurus

More alternatives are listed on [AlternativeTo](https://alternativeto.net/software/browser-select/).

## Install

```powershell
winget install mortenn.BrowserPicker
```

Or download an installer or a portable build from [GitHub releases](https://github.com/mortenn/BrowserPicker/releases). Then set Browser Picker as your default browser in Windows. [Install and set as default](https://mortenn.github.io/BrowserPicker/installation.html) explains the packages and each step.

## Documentation

The [user guide](https://mortenn.github.io/BrowserPicker/) covers everything else:

- [Install and set as default](https://mortenn.github.io/BrowserPicker/installation.html)
- [The picker window](https://mortenn.github.io/BrowserPicker/picker.html)
- [Browsers and profiles](https://mortenn.github.io/BrowserPicker/browsers.html)
- [Rules (Defaults)](https://mortenn.github.io/BrowserPicker/rules.html)
- [Behaviour settings](https://mortenn.github.io/BrowserPicker/behaviour.html)
- [Security and network lookups](https://mortenn.github.io/BrowserPicker/security.html)
- [Corporate networks, proxies and DNS filters](https://mortenn.github.io/BrowserPicker/enterprise-networks.html)
- [Settings file, backup and logs](https://mortenn.github.io/BrowserPicker/settings-and-logs.html)
- [Troubleshooting](https://mortenn.github.io/BrowserPicker/troubleshooting.html)

The guide is built from [`docs/`](docs/). Found a problem? [Open an issue](https://github.com/mortenn/BrowserPicker/issues).

## Building from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). [`global.json`](global.json) selects Microsoft.Testing.Platform as the test runner.

```powershell
dotnet tool restore
dotnet build BrowserPicker.sln
dotnet test
```

C# is formatted with CSharpier and XAML with XAML Styler; see [docs/csharpier.md](docs/csharpier.md) and [docs/xaml-styler.md](docs/xaml-styler.md).

## Languages

Browser Picker uses the Windows display language. English and Simplified Chinese are included; other languages fall back to English.

To add a translation:

1. Copy `src/BrowserPicker.Common/Resources/Strings.resx` to `Strings.<culture>.resx` in the same folder, for example `Strings.de.resx`.
2. Translate each `<value>`. Keep placeholders such as `{0}` in place.
3. Add the culture to `StringsTests.Translations` in `tests/BrowserPicker.Common.Tests/StringsTests.cs`. The tests then check that every string has a translation and that the placeholders match.

## License

Browser Picker is released under the [MIT License](LICENSE).
