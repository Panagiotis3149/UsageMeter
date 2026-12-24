# Meter

A C# NativeAOT usage meter for the primary horizontal Windows 10 taskbar. Tested on Windows 10 build 19045 with TaskbarX. The Win32 child follows TrayNotifyWnd, including auto-hide. It occupies the gap beside the tray without reserving Explorer layout space. Crowded taskbars can overlap. Windows 11 uses a different shell layout and is unverified.

![Popup with Codex and Claude](Live.png) ![Settings](Settings.png)

![Taskbar, two rows](Stack.png) ![Taskbar, all six providers](Compact.png)

## Run

Keep the release directory together. Run Meter.exe, hover a provider for reset times, click for details, or right-click for settings. Settings → Quit stops the widget. Preferences are stored in HKCU\Software\UsageMeter. No startup task is installed.

For sample data choose Settings → Sample data → Two providers → Done. The arrow cycles through ten scenarios. Choose Live or restart to leave preview. Launching Meter.exe --demo while Meter is closed starts the sample grid.

Settings → Taskbar weekly shows the weekly balance as a Dot or in Full beside the 5-hour one. In Bar mode the 5-hour bar is on top and the weekly bar below. In Dots mode both windows are always dots.

Settings → Popup style shows Both (bar and percentage), Percent or Bar.

Settings → Reset times offers None, Compact (time remaining, such as 3h or 3d 3h) and Expanded (full date and time).

Settings → Bars per column snaps to 1, 2, or 3 rows. Max width (px) caps the whole widget in physical pixels from 48 to 2048. Clear the field for Auto. Meter shortens bars to fit the estimated TaskbarX gap, then falls back to logos and fewer columns if necessary. The flyout retains all enabled providers. A dashed track indicates unavailable data. The bar shows remaining capacity. If the short window is empty, the bar switches to the weekly balance and the short window gets a red dot. In Dots mode the short window comes first. Gold dots represent banked Codex resets with one dot per reset.

## Memory and responsiveness

Meter.exe owns the taskbar and provider refreshes. It runs a short-lived Meter.Panel.exe --read process for provider checks and starts Meter.Panel.exe --panel as the pointer approaches the meter and passes snapshots over private redirected streams. The WinUI process exits ten seconds after dismissal. Direct clicks without pointer approach can incur cold startup. Keep both executables in the same folder. The Codex CLI may run briefly during refresh.

## Providers

See [Connections.txt](Connections.txt). Codex requests account/rateLimits/read from your local app-server at startup, every two minutes and on refresh. It reads no session logs and never consumes resets. The forecast is optional, separate from account resets and fetched from [Codex Reset](https://codex-reset.com/api/forecast).

Claude Code needs [status line input](https://code.claude.com/docs/en/statusline). Claude data can age between updates. Connection instructions are bundled.

OpenCode 2 and Antigravity use CLI quota reports. Grok Build and Muse Code require a running local T3 server with [usage access](https://t3.codes/docs/usage). The first matching cached account with reported limits is used. T3 is also a fallback for Claude, OpenCode and Antigravity. Codex remains live-only.

## Build

Use a Windows x64 .NET 10 or later SDK, MSVC x64 build tools and Windows SDK. Run .\publish.ps1 from a developer PowerShell. A local msvc-kit installation is detected if available. The release includes the Windows App Runtime and compiled XAML resources.

Provider marks are derived from the OpenAI ChatGPT web icon, the Claude favicon, and the OpenCode, Grok Build, Muse Code and Antigravity marks from T3 harness assets. All marks belong to their owners. Review redistribution permissions before publishing.



