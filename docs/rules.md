---
title: Rules (Defaults)
nav_order: 5
---

# Rules (Defaults)

Rules send matching URLs straight to a browser, without showing the picker. Manage them in the **Defaults** tab of the settings window, or tick **Remember** in the [picker](picker.md) to create one.

![The Defaults tab with Hostname, Prefix and Folder rules](config_defaults_rules.png)

Each rule has a match type, a pattern, a browser and, optionally, a profile or container of that browser. When several rules match a URL, the one with the longest match wins.

Rules are checked against the real target: wrapped links (Outlook Safe Links, Teams, Facebook) are unwrapped first, and short links are expanded first when [short link expansion](security.md#automatic-probes) is on and finishes within the **URL resolution timeout**. So a rule for `github.com` also applies to a Safe Links link that leads to GitHub.

## Match types

![The match type list](config_defaults_match_type.png)

| Type | Matches | Example pattern | Matches | Doesn't match |
| --- | --- | --- | --- | --- |
| **Hostname** | The host name or the end of it, at a dot | `github.com` | `https://www.github.com/mortenn` | `https://example.com/github.com` |
| **Prefix** | The start of the URL | `https://github.com/mortenn` | `https://github.com/mortenn/BrowserPicker` | `https://www.github.com/mortenn` |
| **Regex** | A [.NET regular expression](https://learn.microsoft.com/en-us/dotnet/standard/base-types/regular-expressions) run against the URL | `^https://[a-z]+\.example\.com/` | `https://dev.example.com/app` | `https://example.com/` |

| **Folder** | Local or network files in a folder and its subfolders | `C:\Reports` | `C:\Reports\2026\q1.html` or `file:///C:/Reports/q1.html` | `C:\Reports2\q1.html` |

Folder rules ignore case, match whole folder names only, and work for network shares such as `\\server\share\reports`. They match a file whether an app passes it as a path or as a `file:///` link.

**Default** is reserved for the fallback browser and becomes **Hostname** if you select it.

A Hostname pattern matches the host name itself and its subdomains, ignoring case: `hub.com` matches `hub.com` and `www.hub.com`, but not `github.com`. Start the pattern with a dot (`.example.com`) to match only subdomains, or use a Regex rule to match one exact host.

## Pick the browser

![The browser list for a rule](config_defaults_browsers.png)

The rule opens the selected browser. The **Profile** column picks one of its profiles or containers, or **(none)** to open the browser without choosing one. Changing the browser clears a profile the new browser doesn't have. By default the rule only applies when that browser is already running; see **Use defaults even when browser is not running** in [Behaviour](behaviour.md).

## Test your rules

The **Test defaults** section shows which rule matches a URL and which browser would open it. Paste a URL to try it.

![Testing a URL that matches no rule](config_defaults_test_no_match.png)

## Fallback browser

For URLs that match no rule, you can set a fallback browser in [Behaviour](behaviour.md) > **When no URL rule matches**.
