---
title: The picker window
nav_order: 3
---

# The picker window

## What happens when you open a link

Browser Picker checks these in order and stops at the first one that applies:

1. If **Always ask** is on, or you hold the keys set in **Hold to show the picker** in [Behaviour](behaviour.md) (Alt by default), the picker window opens.
2. If a [rule](rules.md) matches the URL, the rule's browser opens it. By default this only happens when that browser is already running. Turn on **Use defaults even when browser is not running** in [Behaviour](behaviour.md) to open it anyway.
3. If exactly one browser is running, the link opens in that browser. With **Only count browsers with a window on this virtual desktop** in [Behaviour](behaviour.md), only browsers with a window on the current virtual desktop count.
4. If you set a fallback browser in [Behaviour](behaviour.md), it opens the link (with the same "running" condition as rules).
5. Otherwise, the picker window opens.

## The address bar

The top of the window shows the URL that will open.

- **Wrapped links** from Outlook Safe Links, Teams Safe Links and Facebook are unwrapped on your computer, without a network request, so you see the real target. To open the original Safe Links URL instead, see [Wrapped links](security.md#wrapped-links).
- **Short links** from known URL shorteners can be expanded to show where they lead. This sends a request to the shortener. See [Security and network lookups](security.md) to change or turn this off.
- The **clipboard** button copies the URL without opening it.
- The **pencil** button lets you edit the URL before you open it.
- The **padlock** button runs a manual [connection check](security.md#manual-connection-check).
- The **pin** button keeps the window open when it loses focus.

![Editing a long URL](selector_edit_url.png)
![The edited URL in the picker](selector_edited_url.png)

## Picking a browser

- Running browsers are shown in **bold**; browsers that aren't running are shown in *italics*.
- Browsers with profiles show a button that expands the profile list. See [Browsers and profiles](browsers.md).
- The shield button opens the browser in private mode, where the browser supports it.
- Tick **Remember** before you pick to create a [rule](rules.md) for the link. The next link to that site opens in the same browser without asking. See [Choose what to remember](#choose-what-to-remember).

![The picker for a local file, offering Remember folder](selector_remember_folder.png)

## Choose what to remember

**Remember** creates a rule for the host name of the link. The list next to it offers the other choices for the link. Choosing one ticks **Remember** for you.

| Choice | Rule | For `https://www.example.com/wiki/Home?edit=1` |
| --- | --- | --- |
| **Host** | [Hostname](rules.md#match-types) | `www.example.com` |
| **Whole domain** | Hostname | `example.com`, which also covers `www.example.com` |
| **This path** | Prefix | `https://www.example.com/wiki/` |

- **This path** is the link up to the last `/` of its path. It never includes the query (`?…`) or the fragment (`#…`), and it matches case, like every Prefix rule. It isn't offered for a page directly under the host, such as `https://example.com/page`, or for a link that contains a user name or password.
- When only the host can be remembered, it's shown without a list.
- For a local or network file, the picker offers **Remember folder** instead. It creates a [Folder rule](rules.md#match-types) for the file's folder and its subfolders.
- Tick **Only from** *app* to limit the rule to links from the app this link came from. This also ticks **Remember**. It's shown when Browser Picker could tell which app that was. See [Source app](rules.md#source-app).
- The choices follow the address bar: when you edit the URL or a short link is expanded, they are for the new URL. If what you chose isn't available for the new URL, **Remember** is cleared.

You can change or remove the rule later in the **Defaults** tab.

## Keyboard shortcuts

| Key | Action |
| --- | --- |
| `Enter` or `1` | Open the first browser in the list |
| `2` to `9` | Open the second to ninth browser |
| `Alt` + one of the keys above | Open that browser in private mode |
| `Esc` | Close the picker without opening the link |
| `F1` | Open this page of the user guide, and pin the picker so it stays open with its link |

These keys don't open a browser or close the picker while the **Remember** list is open. There, use the arrow keys, `Enter` and `Esc`.

You can give a browser its own key in the browser editor (**Hotkey**). See [Browsers and profiles](browsers.md#add-or-edit-a-browser).

If the window loses focus, it closes without opening the link, unless you turned off **Auto close on focus lost** or pinned the window.

## Links at the bottom

- **Always ask** makes the picker open for every link, even when a rule matches.
- **Configure browser list** opens the settings window.
- **Feedback** opens the settings window on the Feedback tab.
