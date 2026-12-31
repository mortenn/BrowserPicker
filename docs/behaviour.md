---
title: Behaviour settings
nav_order: 6
---

# Behaviour settings

The **Behaviour** tab of the settings window controls how the picker looks and when it appears.

![The Behaviour tab](config_behaviour.png)

## Appearance

- **Theme** and **Font size** change how Browser Picker looks.
- **Auto size window** fits the picker to its content. Resize the picker window to give it a fixed size; this turns the option off and saves the size.
- **Always open on primary monitor** opens the picker centered on the primary monitor. When it's off, the picker opens on the monitor under the mouse cursor.
- **Turn off transparency** uses a solid background, which can be easier to read. **Window opacity** sets how transparent the window is otherwise.

## List order

Choose **Sort list manually**, **Sort list based on usage** (most-used browsers first) or **Sort list alphabetically**.

## Profile display

- **Group profiles under browser** shows one entry per browser with an expandable profile list.
- **Show profiles as separate entries** shows every profile as its own entry.
- **Remember expanded profile groups between launches** keeps groups open or closed the way you left them.

## When to show the picker

- **Always show browser selection window**: always ask, even when a rule matches. The picker has the same option as **Always ask**.
- **Auto close on focus lost**: close the picker without opening the link when you switch to another window.
- **Always ask when no default is matching URL**: only open links automatically when a [rule](rules.md) matches. Otherwise always show the picker, even if only one browser is running.
- **Show the picker when rules tie**: show the picker when two or more [rules](rules.md) match a URL equally well but differ in browser, profile, private mode, action or arguments. When this is off, one of them is used without asking.
- **Use defaults even when browser is not running**: open the rule's (or fallback) browser even when it isn't running. When this is off, the picker appears instead, so you can choose a browser or profile to start.
- **Hold to show the picker**: hold these keys when you open a link to show the picker, even when a rule would open the link automatically. The default is **Alt**. If your apps use Alt for their menus, choose **Ctrl+Shift**, **Ctrl+Alt** or **Alt+Shift** instead. The keys must match exactly, so Alt+Shift doesn't count as Alt. With **Caps Lock on**, **Num Lock on** or **Scroll Lock on**, every link shows the picker while that key is on. Num Lock is on by default on most keyboards, so choose it only if you normally keep it off.
- **Only count browsers with a window on this virtual desktop**: a browser only counts as running when one of its windows is on the virtual desktop you are using. If you keep a different browser on each desktop (for example one for personal use and one for work), links that no rule picks open in the browser on the current desktop, and a rule's browser only opens without asking when it has a window there. Browsers on other desktops are shown as not running in the picker. Off by default. If Windows can't tell which desktop a window is on, Browser Picker ignores this setting.
- **Show a notification after opening a link automatically**: when a [rule](rules.md), the fallback browser or the only running browser opens a link without the picker, a Windows notification says where it went, for example "Opened in Firefox (Work)". It names the profile when there is one. The browser starts first, and the notification never takes the focus from it. If a link went to the wrong browser, click the notification to open the log on the **Feedback** tab and see why. Browser Picker stays running, with an icon in the notification area, until the notification goes away. Windows controls how long that takes, and it may not show the notification while **Do not disturb** is on. Off by default; when it is off, Browser Picker closes as soon as the browser starts.

## Lookup timeout

**URL resolution timeout** sets the longest Browser Picker waits for short-link expansion and browser detection before it shows the picker (2000 ms by default; 0 also means 2000 ms). If the time runs out, the picker opens anyway and fills in what arrives later. Rules and the only-running-browser check use what is known at that moment.

## When no URL rule matches

Turn on **Use a fallback default browser** and choose a **Fallback browser** to open every link that no rule matches. Tick **Open in private mode** to open those links in the fallback browser's private mode, where the browser supports it.

## Windows integration

For the portable build, this section registers or unregisters **Browser Picker (Portable)** as a browser for the current user. See [Install and set as default](installation.md#portable-registration).
