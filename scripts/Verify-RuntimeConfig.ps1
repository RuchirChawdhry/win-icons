#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string] $Path)

$ErrorActionPreference = 'Stop'
$options = (Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json).runtimeOptions
if ($options.rollForward -ne 'LatestPatch') {
    throw "Expected LatestPatch roll-forward in $Path; got '$($options.rollForward)'."
}

$frameworks = @($options.framework) + @($options.frameworks) |
    Where-Object { $null -ne $_ -and $_.name -in @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App') }
if (-not ($frameworks | Where-Object name -eq 'Microsoft.NETCore.App')) {
    throw "Expected a framework-dependent Microsoft.NETCore.App declaration in $Path."
}
foreach ($framework in $frameworks) {
    if ($framework.version -ne '10.0.0') {
        throw "Unexpected minimum runtime: $($framework.name) $($framework.version). Expected 10.0.0."
    }
}
Write-Host "Verified .NET 10.0 patch-flexible runtime configuration: $Path"
