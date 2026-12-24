$status = ($input | Out-String) | ConvertFrom-Json
if ($status.rate_limits) {
 $path = Join-Path $env:LOCALAPPDATA UsageMeter
 New-Item -ItemType Directory -Force $path | Out-Null
 [IO.File]::WriteAllText((Join-Path $path claude.json), ($status.rate_limits | ConvertTo-Json -Depth 6))
}
$status.model.display_name
