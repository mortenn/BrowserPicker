# Browser Picker
A default browser replacement for Windows to let you pick your preferred browser on the fly or in accordance with your own rules.

![Screenshot of the Browser Picker window with four browsers, one of them running](docs/selector.png)

You can easily configure it to use Firefox for `github.com` and `slashdot.org`, but leave Edge to handle `microsoft.com`  
and even let Internet Explorer handle that old internal LOB app you'd rather not use but must.

For step-by-step help, see the [user guide](https://mortenn.github.io/BrowserPicker/). It also covers [corporate networks, proxies and DNS filters](https://mortenn.github.io/BrowserPicker/enterprise-networks.html).

## Installation
You can find the latest release on [GitHub](https://github.com/mortenn/BrowserPicker/releases).

### Default browser
To enable the browser picker window, you need to set Browser Picker as your default browser.
Windows does not let apps do this themselves, but Browser Picker can take you to the right page: see [Manual steps](#manual-steps).

### .NET Runtime dependent binary
BrowserPicker.msi and Dependent.zip are JIT compiled and require you have the [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) installed.
Direct links: [64bit systems](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-10.0.5-windows-x64-installer), [32bit systems](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-10.0.5-windows-x86-installer).

#### Native image generation
As part of installation, `BrowserPicker.msi` will execute ngen to build a native image for your computer.  
This significantly enhances launch times for the executable.  
If you prefer the bundle, you may run `ngen install BrowserPicker.exe` to get the same benefit.

### Portable binary
If you do not want to have the .net runtime installed on your computer, you may download the Portable version, which includes the runtime.

`BrowserPicker-Portable.msi` and `Portable.zip` contain a win-x64 binary executable with embedded .NET runtime.  
This makes the file sizes quite significantly larger, but you do not need an additional runtime to use these.

#### Portable default browser registration
The portable build can register itself for the current Windows user as `Browser Picker (Portable)`, using `HKCU` rather than requiring administrator access. This keeps it distinct from the normal installed `Browser Picker` registration.

When the release portable app starts, it automatically adds this current-user registration if Browser Picker is not already installed for the machine, or if the installed machine-wide registration points to a different executable. This behavior is only built into portable builds. If a portable registration already exists and points somewhere else, Browser Picker leaves it alone; use the settings window to change it manually.

You can manage this from `Behaviour` -> `Windows integration`. The button registers `Browser Picker (Portable)` when it is missing, and changes to an unregister action when the current user registration exists. This option is hidden when the running executable is already the machine-wide `Browser Picker` install.

### Signing certificate
To avoid warnings about unknown publisher, you may [import](https://stackoverflow.com/questions/49039136/powershell-script-to-install-trusted-publisher-certificates) the provided certificate into your certificate store first.

### Manual steps
Open Browser Picker from the start menu, go to `Behaviour` -> `Windows integration` and click `Open Windows Default apps` (the welcome page shows the same button on first start).
This opens Browser Picker's page in Windows Settings, where you choose it for HTTP and HTTPS. `Windows integration` then shows whether Browser Picker opens web links.

On older Windows versions the button opens the Default apps list; select Browser Picker there, or change the Web browser to Browser Picker.  
Please ensure Browser Picker can be started before you do this.

## Usage

When you open a link outside a browser, one of these things will happen, in order:

1. If you have previously selected `Always ask`, or you hold the keys set in *Hold to show the picker* in Behaviour (`[alt]` by default) when the link opens, the browser selection window is shown.
2. If you have set up a configuration rule matching the URL being opened (and, when the rule names a source app, the app the link was opened from), the selected browser will be launched with the URL (when that browser is already running, or when *Use defaults even when browser is not running* is checked in Behaviour).
3. If you only have one browser running, the link will be opened in that browser.
4. If you have configured a fallback default browser, it will be used to open the URL (again only when running, or when the option above is checked).
5. Otherwise, you will be presented with a simple window asking you which browser you want to use.  

The URL is shown at the top of the window, and if it matches a list of known URL shorteners, Browser Picker will expand this address and show you the real one after a short delay.
If you do not want Browser Picker to perform this operation (it will call the internet), you may disable this feature in the settings.

### Copy URL
You can click the clipboard icon at the top to copy the URL without opening it

### Edit URL
You can click the pencil icon at the top of the window to edit or copy the URL before visiting it or cancelling:

![Screenshot of truncated URL being edited](docs/selector_edit_url.png)
![Screenshot of updated URL in window](docs/selector_edited_url.png)

### Keyboard shortcuts

When this window is open and has focus, you can use the following keyboard shortcuts:

`[enter]` or `[1]` Pick the first browser in the list

`[2]` Pick the second browser in the list

...

`[9]` Pick the ninth browser in the list

If you keep `[alt]` pressed while hitting one of these, the browser will be opened in privacy mode.

`[esc]` Abort and close window

If you click outside the window such that it loses focus, it will close without opening the URL in any browser.

Each browser that supports it, has a blue shield button on the right side.
Browsers currently supporting privacy mode are Firefox, Internet Explorer, Chrome, Edge, Vivaldi, Opera, Zen and Brave.

Currently running browsers will have their name in bold, whilst browsers not currently running will have their names in cursive.

As you use the application, it keeps count of how many times you selected each browser. This information is used to show you your browsers in your preferred order automatically.

At the bottom of the window, there is a checkbox to enable "always ask" and a hyperlink to open settings.

## Settings
By simply launching Browser Picker from the start menu or double clicking the `BrowserPicker.exe` file, you will be presented with a GUI to configure the behaviour.
The configuration is saved in `%LOCALAPPDATA%\BrowserPicker\settings.json`, or in `settings.json` next to `BrowserPicker.exe` for the portable version, if you ever need to manually edit it or make a backup.
Older versions saved it in the Windows registry (`HKEY_CURRENT_USER\Software\BrowserPicker`); that configuration is copied to the JSON file the first time a newer version starts.

![Screenshot of the browser configuration interface with three browsers](docs/config_list.png)

### Browsers

The browser list shows you the browsers Browser Picker has been configured or detected to use.

#### Disabling browsers
You can disable a browser by clicking `Enabled`, this will hide the browser from the selection list.

![Screenshot of a red hyperlink saying Disabled](docs/config_disabled.png)

#### Removing browsers
If you click the red X, you may remove a browser.

Do note that if it was automatically detected, it will return to the list the next time auto configuration is performed.

#### Automatic configuration
The `Refresh browser list` function gets automatically executed in the background when you use Browser Picker.
This helps it discovering newly installed browsers, and keeps the command and icon of detected browsers up to date when a browser moves or updates.
Arguments you entered yourself are kept. If you also want to keep your own command or icon for a detected browser, edit it and check `Disable automatic updates`.

#### Manually adding browser
You may click the hyperlink `Add browser` to open a popup where you may manually add a browser that has not been detected - or some other tool that isn't a browser.

You can click the buttons behind the input boxes to bring up the file picker interface of windows to select the executable or icon file you want to use.

![Screenshot of user interface for entering parameters for a new browser](docs/config_add_browser.png)
![Screenshot of filled user interface](docs/config_add_browser_exe_picked.png)

![List of configured browsers including notepad as an option](docs/config_list_with_notepad.png)

If you browse for the command first, the application will assume the executable also has an icon, and prefill that box.

The name of the application will be attempted to be set automatically based on information in the executable.

##### Chrome profiles

Tip for Chrome Users: If you are using multiple Chrome profiles, by default if you choose Chrome it will launch in the last
profile you launched Chrome with. To make it possible for Browser Picker to select a profile you can create a new browser 
for each profile, set the program to the chrome executable, and add a command line argument to specify which profile to launch:
`--profile-directory=Default` for the first profile, `--profile-directory="Profile 1"` for the second profile, and so on.

Another tip for Chrome Users: If you're using multiple Chrome profiles and the profile list shown in BrowserPicker doesn't match the list shown when in your browser: Chrome stored profile data in 2x places: "Local State" file and in the Preferences file with the Profile subfolder. BrowserPicker uses the Preferences file, whereas Chrome uses the LocalState file. These 2 can become out of sync. If that happens, then identify which profiles aren't shown in BrowerPicker and rename them in Chrome - this should cause the Preferences file to refresh and the Profiles to show correctly.

Please note that arguments with spaces do require "" around them to be properly passed to chrome.

##### Firefox profiles

Browser Picker reads `profiles.ini` under `%AppData%\Mozilla\Firefox` and finds the profiles last used by each Firefox installation. When an installation has more than one profile, each profile is offered as a choice and launched with `-P "Profile name"`. With container support enabled, each profile is followed by its containers, shown as `Profile › Container`. Containers of the installation's default profile open without `-P`. A profile appears once it has been started with that installation, and the container extension must be installed in every profile whose containers you use.

##### Zen Browser containers

Zen Browser uses the existing Firefox profile and container discovery and launch support. Browser Picker reads profiles and containers under `%AppData%\zen`.

Edit the Zen Browser entry and enable **Enable container support (Firefox / Zen)**, then refresh the browser list. Install [Open external links in a container](https://addons.mozilla.org/en-US/firefox/addon/open-url-in-container/) in the Zen profile you use. This extension handles the `ext+container:` links used by Browser Picker; the link format is not a built-in Zen command.

### Behaviour
This tab contains various settings that govern how Browser Picker operates.

![Screenshot of all the options under the behaviour tab](docs/config_behaviour.png)

> [ ] Turn off transparency

This will make Browser Picker have a simple black background, to help with legibility

> [ ] Always show browser selection window

This option is also available on the browser selection window. When enabled, Browser Picker will always ask the user to make a choice.

> [ ] When no default is configured matching the URL, use: [__v]

When configured, Browser Picker will always use this browser unless a default browser has been configured for that URL.

> [ ] Always ask when no default is matching URL

This option makes it so Browser Picker will only pick matched default browsers and otherwise show the selection window.

> [ ] Use defaults even when browser is not running

When unchecked, the selection window is shown if your default browser is not running (so you can choose which profile or browser to start). When checked, links always open in your default or fallback browser without showing the selection window, even when no instance is running.

> [ ] Only count browsers with a window on this virtual desktop

When checked, a browser only counts as running when one of its windows is on the virtual desktop you are using. If you keep a different browser on each desktop, links that no rule picks open in the browser on the current desktop. If Windows can't tell which desktop a window is on, this setting has no effect.

> Hold to show the picker: [Alt v]

Holding these keys when a link opens shows the selection window, even when a rule would open the link automatically. The default is `[alt]`; choose Ctrl+Shift, Ctrl+Alt or Alt+Shift if your apps use Alt for their menus. With *Caps Lock on*, *Num Lock on* or *Scroll Lock on*, links show the selection window while that key is on; Num Lock is on by default on most keyboards, so pick it only if you normally keep it off.

> [ ] Update order in browser list based on usage

This option will make your list of browsers automatically sorted by how often you pick them.

> URL resolution timeout: [_____]

The longest Browser Picker waits for short-link expansion and browser detection before it shows the picker (2000 ms by default; 0 also means 2000 ms). If it runs out, the picker opens anyway and fills in what arrives later.

### Security

The security tab controls the automatic network lookups Browser Picker may perform while preparing the picker UI.

> [ ] Probe URL shorteners / redirects
>> [ ] Only for known URL shorteners

When enabled, Browser Picker may request the URL to discover whether it redirects somewhere else before matching defaults or showing the final target. By default this is restricted to configured shortener hosts only.

> [ ] Probe favicon
>> [ ] Only for URLs matching defaults

When enabled, Browser Picker may request the resolved page to discover a favicon for the URL bar in the picker. By default this only happens when the URL matches one of your configured Defaults rules.

> [ ] Open original Safe Links URL

Browser Picker unwraps Outlook and Teams Safe Links so your rules see the real target. When this option is enabled, rules still match the unwrapped URL, but the browser opens the original Safe Links URL, so your organisation's click-time link scanning still applies. It is off by default.

> Disable all

Use this button to turn off both automatic probe types at once.

> [ ] Look up domain registration (RDAP)

Off by default. When enabled, the manual connection check (the padlock in the picker) also shows when the domain was registered, when it expires, its registrar and its status. A domain registered only days ago is a common sign of a phishing site.

Only the registrable domain is sent (for example `example.com` for `https://www.example.com/account`), never the full URL. Browser Picker downloads IANA's list of RDAP services from `data.iana.org` and asks the registry listed for the domain's top-level domain; that registry may see the lookup. Nothing is looked up when the picker opens, even for URLs that match your Defaults. A lookup that fails, is rate limited, or covers a top-level domain without RDAP shows as "Not available" and isn't treated as a warning.

> [ ] Look up certificate history (crt.sh)

Off by default. When enabled, the manual connection check also shows the host's public certificate transparency history from [crt.sh](https://crt.sh), a search run by Sectigo: how many certificates have been issued, when the first and latest were issued, and by which certificate authorities. A host whose first certificate is only days old deserves a closer look.

Only the host name is sent (for example `www.example.com`), never the full URL. crt.sh is often busy; a failed or rate-limited lookup shows as "Not available" and isn't treated as a warning. A host covered only by a wildcard certificate (such as `*.example.com`) has no history under its own name.

This is separate from **Include DNS CAA and certificate transparency evidence**, which reads the proofs embedded in the certificate itself and sends nothing extra.

### Defaults
The defaults tab lets you configure rules to map certain URLs to certain browsers.

![Illustration of the empty list of default browser choices](docs/config_defaults_empty.png)

##### Match types
There exists four different match types, but you cannot use Default, that is reserved for use elsewhere.  
The option will eventually get hidden in the interface, but for now it becomes Hostname when selected.

![Illustration of a dropdown showing the four match types Hostname, Prefix, Regex and Default](docs/config_defaults_match_type.png)

###### Hostname match
The pattern will match the hostname part of the URL, or its end at a dot, ignoring case, ie. `github.com` would match `https://github.com/mortenn/BrowserPicker` and `https://www.github.com/mortenn/BrowserPicker`, but not `https://example.com/cgi-bin/github.com`. `hub.com` would not match `https://github.com`. Start the pattern with a dot, ie. `.github.com`, to match only subdomains.

###### Prefix match
The pattern will match the beginning of the URL, ie. `https://github.com/mortenn` would match `https://github.com/mortenn/BrowserPicker` but not `https://www.github.com/mortenn/BrowserPicker`

###### Regex match
The pattern is a .NET regular expression and will be executed against the URL, see [.NET regular expressions](https://learn.microsoft.com/en-us/dotnet/standard/base-types/regular-expressions) for details.

###### Folder match
For local and network files. The pattern is a folder, ie. `C:\Program Files\Palo Alto Networks\GlobalProtect` would match `C:\Program Files\Palo Alto Networks\GlobalProtect\welcome.html` and files in its subfolders, whether the app opens it as a path or as a `file:///` URL. Case does not matter, and `C:\Temp` does not match `C:\Temp2\page.html`.

When the picker opens a local or network file, it offers `Remember folder` instead of `Remember` for the host name; checking it adds this rule for the browser you pick.

##### Browser
The selected browser will be the one to launch for matched URLs.

![Illustration of a dropdown showing each browser icon](docs/config_defaults_browsers.png)

### Test defaults
There is even a handy dandy tool for verifying your settings,  
just paste that URL into the big white text box and get instant feedback on the browser selection process:

![Example of the test defaults interface in use](docs/config_defaults_test_no_match.png)

### Logging
Browser Picker uses ILogger with EventLog support.

### Adjusting log levels
Browser Picker uses the standard .NET logging configuration from `appsettings.json`.

The most useful settings are:

- `Logging:LogLevel:Default` controls the general runtime log level used by the app, including what ends up in the in-app feedback log.
- `Logging:EventLog:LogLevel:BrowserPicker` controls what is written to the Windows Event Log for the `BrowserPicker` source.

The shipped defaults are:

- `Logging:LogLevel:Default = Information`
- `Logging:EventLog:LogLevel:BrowserPicker = Warning`

If you want more detailed logs while troubleshooting, you can raise one or both of those levels in `appsettings.json`, for example:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "System": "Information",
      "Microsoft": "Information"
    },
    "EventLog": {
      "LogLevel": {
        "Default": "Warning",
        "BrowserPicker": "Information"
      }
    }
  }
}
```

You can also override those values using standard .NET configuration environment variables such as:

- `Logging__LogLevel__Default=Debug`
- `Logging__EventLog__LogLevel__BrowserPicker=Information`

The Feedback tab also has a log level dropdown, but that only filters what is shown in the viewer. It does not change what the application captures at startup.

If you are using the archived version rather than the installer package,
you will need to run this powershell command before logs will appear:

```powershell
New-EventLog -LogName Application -Source BrowserPicker
```

## Languages

Browser Picker uses the Windows display language. English and Simplified Chinese are included; other languages fall back to English.

To add a translation:

1. Copy `src/BrowserPicker.Common/Resources/Strings.resx` to `Strings.<culture>.resx` in the same folder, for example `Strings.de.resx`.
2. Translate each `<value>`. Keep placeholders such as `{0}` in place.
3. Add the culture to `StringsTests.Translations` in `tests/BrowserPicker.Common.Tests/StringsTests.cs`. The tests then check that every string has a translation and that the placeholders match.
