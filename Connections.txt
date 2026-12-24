Meter connections

Sign in to each provider with its CLI or with T3, then enable the provider in Settings. A dashed bar means the provider reported no usage limit.

Codex: Run "codex login" and sign in with ChatGPT. Meter reads live results only. If Meter cannot find the CLI, set METER_CODEX to the path of codex.exe.

Claude: Run "claude auth login". Then send Claude Code's status line JSON to Claude.ps1, or enable Claude usage in T3. Status line data is as old as the last Claude Code update. See https://code.claude.com/docs/en/statusline

OpenCode: Run "opencode auth login" with an eligible subscription. Meter uses OpenCode 2 to read Go windows and Console budgets. If Meter cannot find the CLI, set METER_OPENCODE to the path of opencode.exe.

Grok Build and Muse Code: Connect them in T3, grant Usage access and keep the T3 server running. Sign in to Grok Build in your browser. For Muse Code, run "muse login" and use a thread in T3 after each restart.

Antigravity: Sign in with Google in Antigravity CLI 1.5.22 or newer. If Meter cannot find the CLI, set METER_AGY to the path of agy.exe. Each model group has its own limit.

T3: Meter runs "t3 usage limits" for Grok Build and Muse Code, and as a backup for Claude, OpenCode and Antigravity. It uses the first account that reports limits. Set METER_T3 to the path of t3.exe or t3.cmd if Meter cannot find it, and set T3CODE_HOME to choose the T3 data folder. Some T3 versions have no "usage limits" command. For Claude, Meter then reads the usage that T3 has cached. Hover over a logo to see where the numbers came from and when.

Restart Meter after you change an environment variable. The optional reset forecast contacts codex-reset.com and sends no account details.
