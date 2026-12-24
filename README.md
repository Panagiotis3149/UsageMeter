# Meter

Meter shows how much AI usage you have left on the primary horizontal Windows 10 taskbar. It is written in C# and compiled with NativeAOT. It is tested on Windows 10 build 19045 with TaskbarX. Windows 11 has a different taskbar and is untested.

The widget sits beside the notification area and follows it when the taskbar hides. It does not reserve space on the taskbar, so a crowded taskbar can overlap it.

![Popup with Codex and Claude](screenshots/Live.png) ![Settings](screenshots/Settings.png)

![Taskbar, two rows](screenshots/Stack.png) ![Taskbar, all six providers](screenshots/Compact.png)

## Run

Run `Meter.exe` and keep the files in the release folder together. Hover over a provider to open the popup. Click to keep the popup open. Right-click to open Settings. To stop the widget, choose Quit in Settings.

Meter does not add itself to Windows startup. It stores preferences in `HKCU\Software\UsageMeter`.

## Settings

| Setting | What it changes |
| --- | --- |
| Sample data | Shows one of ten sample scenarios. The arrow in the popup shows the next one. Choose Live to return to your usage. |
| Taskbar style | Shows each provider on the taskbar as Bar, Percent or Dots. |
| Taskbar weekly | Dot shows the weekly balance as a dot. Full shows it as a second bar below the 5-hour bar, or as a second percentage. Dots style always uses dots, with the 5-hour one first. |
| Bars per column | Stacks 1, 2 or 3 providers in each column. |
| Max width (px) | Limits the widget to 48 to 2048 physical pixels. Clear the field for Auto. |
| Popup style | Shows Both (bar and percentage), Percent or Bar. |
| Reset times | None hides them. Compact shows the time left, such as 3h or 3d 3h. Expanded shows the date and time. |
| Extra reset forecast | Shows the odds of an extra Codex reset. |

Running `Meter.exe --demo` while Meter is closed starts with sample data.

## Reading the widget

A bar shows the capacity you have left. A dashed track means there is no data. When the 5-hour window is empty, the bar shows the weekly balance and the 5-hour dot turns red. Each gold dot is one banked Codex reset.

If the widget does not fit, Meter shortens the bars first. It then shows only the logos, and then fewer columns. The popup always lists every enabled provider.

## Processes

`Meter.exe` draws the taskbar widget and starts provider checks. It runs `Meter.Panel.exe --read` to read usage, and that process exits when it finishes. It starts `Meter.Panel.exe --panel` when the pointer approaches the widget. The popup process exits ten seconds after the popup closes. A click that arrives before the process has started opens more slowly. The Codex CLI may run briefly during a refresh.

## Providers

[Connections.txt](Connections.txt) explains how to connect each provider.

- Codex. Meter asks your local Codex app server for `account/rateLimits/read` at startup, every two minutes and when you refresh. It reads no session logs and never uses a reset.
- Claude. Meter reads [status line input](https://code.claude.com/docs/en/statusline) from Claude Code, or usage that T3 has cached. The numbers can be older than your last request.
- OpenCode 2 and Antigravity. Meter reads the usage report from each CLI.
- Grok Build and Muse Code. Meter needs a running local T3 server with [usage access](https://t3.codes/docs/usage). It uses the first account that reports limits.

The reset forecast comes from [Codex Reset](https://codex-reset.com/api/forecast) and is separate from your account's resets.

## Build

You need a Windows x64 .NET SDK, version 10 or later, the MSVC x64 build tools and the Windows SDK. Run `.\publish.ps1` from a developer PowerShell. The script also finds a local msvc-kit installation. The release folder includes the Windows App Runtime and the compiled XAML resources.

## Logos

The provider logos come from the OpenAI ChatGPT web icon, the Claude favicon and the T3 assets for OpenCode, Grok Build, Muse Code and Antigravity. Each logo belongs to its owner. Check the redistribution permissions before you publish.
