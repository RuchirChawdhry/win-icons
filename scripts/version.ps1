#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$NextVersion
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$propsPath = Join-Path $root 'Directory.Build.props'
$variablesPath = Join-Path $root 'packaging' 'variables.yml'
$versionPattern = '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$'

function Get-RepositoryVersion {
    $versionLine = Select-String -LiteralPath $propsPath -Pattern '<Version>\s*(?<version>[^<]+?)\s*</Version>'
    if (-not $versionLine) { throw "No <Version> property found in $propsPath." }
    return $versionLine.Matches[0].Groups['version'].Value
}

$current = Get-RepositoryVersion

if (-not $NextVersion) {
    Write-Host $current
    return
}

$version = [version]$current
switch ($NextVersion) {
    'patch' { $NextVersion = "$($version.Major).$($version.Minor).$($version.Build + 1)" }
    'minor' { $NextVersion = "$($version.Major).$($version.Minor + 1).0" }
    'major' { $NextVersion = "$($version.Major + 1).0.0" }
}

if ($NextVersion -notmatch $versionPattern) {
    throw "Use patch, minor, major, or major.minor.patch. Received '$NextVersion'."
}

if ($NextVersion -eq $current) {
    Write-Host "Repository is already at $current."
    return
}

$props = Get-Content -LiteralPath $propsPath -Raw
$newProps = $props -replace '<Version>[^<]*</Version>', ('<Version>' + $NextVersion + '</Version>')
if ($newProps -eq $props) { throw "Failed to update <Version> in $propsPath." }
Set-Content -LiteralPath $propsPath -Value $newProps -NoNewline

$lines = Get-Content -LiteralPath $variablesPath
$matched = $false
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match "^ProductVersion:\s*'[^']*'\s*$") {
        $lines[$i] = "ProductVersion: '$NextVersion'"
        $matched = $true
    }
}
if (-not $matched) { throw "No ProductVersion entry found in $variablesPath." }
Set-Content -LiteralPath $variablesPath -Value $lines

& (Join-Path $root 'packaging' 'Generate-Variables.ps1')

Write-Host "Bumped $current -> $NextVersion."
Write-Host "Updated Directory.Build.props and packaging/variables.yml, and regenerated packaging/Variables.wxi."
Write-Host "Commit as 'chore(release): v$NextVersion' on main to tag and publish after validation."
