---
title: Rules (Defaults)
nav_order: 5
---

# Rules (Defaults)

Rules send matching URLs straight to a browser, without showing the picker. Manage them in the **Defaults** tab of the settings window, or tick **Remember** in the [picker](picker.md) to create one.

![The Defaults tab with Hostname, Prefix and Folder rules](config_defaults_rules.png)

Each rule has a match type, a pattern, a browser and, optionally, a source app and a profile or container of that browser. When several rules match a URL, the one with the longest match wins, but a rule with a source app beats a rule without one (see [Source app](#source-app)). If two or more rules have the same match length but differ in browser, profile, private mode, [action](#action) or [arguments](#arguments), one of them is used without asking, unless **Show the picker when rules tie** is on in [Behaviour](behaviour.md). Only rules that could win count: when a rule with a source app matches, rules without one can't tie with it.

The grid shows each rule's match type, pattern, browser and profile, with its delete button, across the width of the window. Scroll the grid sideways to [turn a rule off](#turn-a-rule-off) and to reach the [action](#action), source app, [private mode](#private-mode) and [arguments](#arguments).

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

Windows doesn't tell Browser Picker which app opened a link, so it uses the app whose window was in front when Browser Picker started. That is the app you clicked the link in. When it can't tell, for example for a link opened by a script in the background, the source app is unknown and rules with a source app don't match. Find an app's process name in the **Test defaults** section, which shows the app detected for the current link, or on the **Details** tab of Task Manager.

## Turn a rule off

Clear **Enabled** on a rule to stop using it without deleting it, for example while you try out other rules. The rule stays in the list, dimmed, and keeps all its options. Links it would have matched go to the next matching rule, the fallback browser or the picker, and it doesn't count as a tie. Tick **Enabled** to use the rule again. To turn a rule on or off at certain times, use a [schedule](#schedules).

New rules are enabled. In the [settings file](settings-and-logs.md), a disabled rule has `"Enabled": false`; enabled rules have no `Enabled` entry.

## Schedules

The **Schedules** tab turns rules on or off at certain times, for example to open work links in your work browser only during office hours.

![The Schedules tab with an office hours schedule](config_schedules.png)

1. Pick a starting point next to **Add**, such as **Office hours**, **Weekend** or **Night**, and select **Add**.
2. Change the name, the days and the times to suit you. Changes are saved straight away.
3. Pick a rule at the bottom, and select **Add** next to it. A rule can be in several schedules.
4. Set what the rule does: **During** is whether it's on during the scheduled time, and **Otherwise** is whether it's on the rest of the time. **Otherwise** is the same setting as [**Enabled**](#turn-a-rule-off) on the Defaults tab.

A schedule works like this:

- Times are in the computer's local time. The start time is included and the end time isn't, so 09:00 to 17:00 ends just before 17:00.
- When the end time isn't later than the start time, the schedule ends the next day. The days are the ones it starts on: 22:00 to 06:00 on Friday runs from Friday evening to Saturday morning.
- The same start and end time means 24 hours, so 00:00 to 00:00 is the whole day.
- A schedule with no days is never active.
- When several schedules are active and disagree about a rule, the rule is off.
- When daylight saving time starts or ends, only the time on the clock counts. A time that is skipped doesn't happen, and an hour that is repeated counts both times.

The time is checked when you open a link. Removing a schedule keeps its rules, which then follow their **Enabled** box only. The fallback browser can't be scheduled.

In the [settings file](settings-and-logs.md), schedules are listed under `Schedules`, and each rule says what it does during them, by the `Id` of the schedule: `true` for on and `false` for off. Files without schedules have neither entry. A schedule that can't be read, for example because a day is misspelled, is skipped with a warning in the log, and is gone from the file the next time the settings are saved.

```json
"Schedules": [
  {
    "Id": "office-hours",
    "Name": "Office hours",
    "Days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],
    "From": "09:00:00",
    "To": "17:00:00"
  }
],
"Defaults": [
  {
    "Type": "Hostname",
    "Pattern": "example.com",
    "Browser": "work-browser",
    "Enabled": false,
    "Schedules": { "office-hours": true }
  }
]
```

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

The **Test defaults** section shows which rule matches a URL and which browser would open it, with "(private mode)" after the browser when it opens in private mode. Paste a URL to try it. [Disabled rules](#turn-a-rule-off) are skipped. If one of them matches the URL, it's shown below the result, so you can see why it wasn't used. When a [schedule](#schedules) turned a rule on or off, the schedule is named too. The test uses the current time.

The **Source app** box starts with the app detected when Browser Picker started, shown below it. Type another process name to test rules for that app, or clear it to test with an unknown source app.

![Testing a URL that matches no rule](config_defaults_test_no_match.png)

## Fallback browser

For URLs that match no rule, you can set a fallback browser in [Behaviour](behaviour.md) > **When no URL rule matches**.
