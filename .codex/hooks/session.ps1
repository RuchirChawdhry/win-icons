$ErrorActionPreference = 'Stop'
$event = [Console]::In.ReadToEnd() | ConvertFrom-Json
if ($event.hook_event_name -ne 'SessionStart') { return }
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$rules = Get-Content (Join-Path $root 'AGENTS.md') -Raw
@{
    hookSpecificOutput = @{
        hookEventName = 'SessionStart'
        additionalContext = "Desktop workflow ($($event.source)). $rules"
    }
} | ConvertTo-Json -Depth 4 -Compress
