---
title: Rules (Defaults)
nav_order: 5
---

# Rules (Defaults)

Rules send matching URLs straight to a browser, without showing the picker. Manage them in the **Defaults** tab of the settings window, or tick **Remember** in the [picker](picker.md) to create one.

![The Defaults tab with Hostname, Prefix and Folder rules](config_defaults_rules.png)

Each rule has a match type, a pattern, a browser and, optionally, a source app and a profile or container of that browser. When several rules match a URL, the one with the longest match wins, but a rule with a source app beats a rule without one (see [Source app](#source-app)). If two or more rules have the same match length but differ in browser, profile, private mode, [action](#action) or [arguments](#arguments), one of them is used without asking, unless **Show the picker when rules tie** is on in [Behaviour](behaviour.md). Only rules that could win count: when a rule with a source app matches, rules without one can't tie with it.

The grid shows each rule's match type, pattern, browser and profile, with its delete button, across the width of the window. Scroll the grid sideways to reach the [action](#action), source app, [private mode](#private-mode) and [arguments](#arguments).

Rules are checked against the real target: wrapped links (Outlook Safe Links, Teams, Facebook) are unwrapped first, and short links are expanded first when [short link expansion](security.md#automatic-probes) is on and finishes within the **URL resolution timeout**. So a rule for `github.com` also applies to a Safe Links link that leads to GitHub.

## Match types

![The match type list](config_defaults_match_type.png)

| Type | Matches | Example pattern | Matches | Doesn't match |
| --- | --- | --- | --- | --- |
| **Hostname** | The host name or the end of it, at a dot | `github.com` | `https://www.github.com/mortenn` | `https://example.com/github.com` |
| **Prefix** | The start of the URL | `https://github.com/mortenn` | `https://github.com/mortenn/BrowserPicker` | `https://www.github.com/mortenn` |
| **Regex** | A [.NET regular expression](https://learn.microsoft.com/en-us/dotnet/standard/base-types/regular-expressions) run against the URL | `^https://[a-z]+\.example\.com/` | `https://dev.example.com/app` | `https://example.com/` |
| **Contains** | Any part of the URL, matching case | `/wiki/` | `https://example.com/wiki/Home` | `https://example.com/Wiki/Home` |
| **Folder** | Local or network files in a folder and its subfolders | `C:\Reports` | `C:\Reports\2026\q1.html` or `file:///C:/Reports/q1.html` | `C:\Reports2\q1.html` |

Folder rules ignore case, match whole folder names only, and work for network shares such as `\\server\share\reports`. They match a file whether an app passes it as a path or as a `file:///` link.

**Default** is reserved for the fallback browser and becomes **Hostname** if you select it.

A Hostname pattern matches the host name itself and its subdomains, ignoring case: `hub.com` matches `hub.com` and `www.hub.com`, but not `github.com`. Start the pattern with a dot (`.example.com`) to match only subdomains, or use a Regex rule to match one exact host.

## Source app

The **Source app** column limits a rule to links opened from one app. Enter the app's process name, the name of its `.exe` without the extension, for example `ms-teams` for the new Teams, `Teams` for classic Teams, `olk` for the new Outlook, `outlook` or `slack`. Case doesn't matter, and a trailing `.exe` is ignored. To give a new rule a source app, add the rule first and then enter the source app in its row.

- A rule with both a pattern and a source app needs both to match.
- Clear the pattern of a rule with a source app to send every link from that app to the rule's browser. For example, a rule with an empty pattern, source app `ms-teams` and Microsoft Edge with your work profile opens all links from Teams in that profile.
- A rule with a source app beats any rule without one. Among rules with a source app, the longest match wins, so a `github.com` rule for `ms-teams` beats an empty-pattern rule for `ms-teams`.
- Leave the source app empty for a rule that applies whichever app opened the link.

Windows doesn't tell Browser Picker which app opened a link, so it works it out from two signals, in this order:

1. **The window in front** when Browser Picker started. That is the app you clicked the link in.
2. **The app that started Browser Picker**, when no app's window is in front: the focus is on nothing, on a part of Windows such as the desktop, a folder, the taskbar, Start, search or the notification center, or on Browser Picker itself. This covers links that an app opens in the background.

Processes that only pass links on, such as `explorer`, `rundll32`, `svchost`, `cmd` and `pwsh`, don't count as the app that started Browser Picker. When they did start it, a part of Windows that is in front is the source app after all: `explorer` for a link opened from the desktop or a folder. With nothing in front, the source app is unknown and rules with a source app don't match.

This can't find the right app every time:

- When a background app or a notification opens a link while you work in another app, Browser Picker takes the app you are working in as the source app.
- Some apps, such as Firefox, and most Store apps open links through Windows, and scripts often do so through a command shell. Those links have only the window in front to go by.
- An app that closes right after opening a link can be gone before Browser Picker looks.

Find an app's process name in the **Test defaults** section, which shows the app detected for the current link and which signal found it, or on the **Details** tab of Task Manager.

## Pick the browser

![The browser list for a rule](config_defaults_browsers.png)

The rule opens the selected browser. The **Profile** column picks one of its profiles or containers, or **(none)** to open the browser without choosing one. The column is hidden while none of your browsers has profiles. Changing the browser clears a profile the new browser doesn't have. By default the rule only applies when that browser is already running; see **Use defaults even when browser is not running** in [Behaviour](behaviour.md).

## Private mode

Tick **Private** on a rule, or next to the browser when you add one, to open its links in the browser's private mode (incognito or InPrivate, depending on the browser). This uses the same private-mode arguments as the shield button in the [picker](picker.md). The box is greyed out for a browser that has no private-mode arguments; hover over it to see why. If such a rule asks for private mode anyway, for example after a hand edit of the settings file, the browser opens the link normally and the log notes it.

## Action

The **Action** column says what a rule does with a matching link:

| Action | What happens |
|---|---|
| **Open** (the default) | The link opens in the rule's browser and profile. |
| **Show picker** | The picker is shown, even when the fallback browser or the only running browser would otherwise open the link. Use it for sites where you want to choose each time. |
| **Do nothing** | The link is ignored: no browser opens and the picker isn't shown. Use it to block links you never want to open. |

**Show picker** and **Do nothing** ignore the rule's browser, profile and private mode.

## Arguments

The **Arguments** column adds extra command-line arguments for that rule, placed right before the URL. For example:

- `--new-window` opens the link in a new window in most browsers.
- `--app=` opens the link in an app window in Chromium-based browsers (Chrome, Edge, Brave), which suits meeting links. An argument ending with `=` is joined to the URL.

The arguments are added after the browser's own arguments, the profile's and, for private mode, the private mode arguments. Leave the column empty for none.

## Test your rules

The **Test defaults** section shows which rule matches a URL and which browser would open it, with "(private mode)" after the browser when it opens in private mode. Paste a URL to try it.

The **Source app** box starts with the app detected when Browser Picker started. The line below it shows that app and whether its window was in front or it started Browser Picker. Type another process name to test rules for that app, or clear it to test with an unknown source app.

![Testing a URL that matches no rule](config_defaults_test_no_match.png)

## Fallback browser

For URLs that match no rule, you can set a fallback browser in [Behaviour](behaviour.md) > **When no URL rule matches**.
