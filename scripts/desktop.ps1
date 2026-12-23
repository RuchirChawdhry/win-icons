#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory, Position=0)]
    [ValidateSet('doctor','restore','build','test','smoke','run','release','build-release','publish-release','audit')]
    [string]$Action)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$art = Join-Path $root '.artifacts'
$exe = Join-Path $art 'bin/Desktop/debug_win-x64/WinIcons.exe'

# Apply Windows SDK properties only to Desktop. Core is platform neutral.
$desktopProps = @(
    '-p:DesktopRunner=true'
    '-p:TargetPlatformVersion=10.0.26100.0'
    '-p:_GlobalPropertiesToRemoveFromProjectReferences=TargetPlatformVersion'
)

function Build-Desktop([string]$Configuration) {
    Invoke-DotNet build tests/Core.Tests/Core.Tests.csproj -c $Configuration --no-restore '-p:DesktopRunner=true'
    Invoke-DotNet build src/Desktop/Desktop.csproj -c $Configuration --no-restore --no-dependencies @desktopProps
}

function Publish-Desktop {
    Invoke-DotNet publish src/Desktop/Desktop.csproj -c Release --no-build --no-restore @desktopProps
}

function Invoke-DotNet {
    if ($env:GITHUB_STEP_SUMMARY) {
        $diagnostic = $null
        $resourceError = $false
        & dotnet @args 2>&1 | ForEach-Object {
            $line = "$_"
            if ((!$diagnostic -and $line -match '\berror\b|^Failed ') -or (!$resourceError -and $line -match 'PRI277:')) {
                $diagnostic = $line
                $resourceError = $line -match 'PRI277:'
            }
            $_
        }
        if ($LASTEXITCODE -and $diagnostic) {
            $hint = switch -Regex ($diagnostic) {
                'PRI175|PRI277|WINICO001' { 'Check duplicate Content and Link paths for SDK-discovered assets.'; break }
                'MSB4184' { 'Check that Windows SDK properties stay scoped to Desktop.'; break }
                default { 'Inspect the first failing project and diagnostic below.' }
            }
            "### dotnet $($args[0]) failed`n`n$hint`n`n    $diagnostic" >> $env:GITHUB_STEP_SUMMARY
        }
    } else { & dotnet @args }
    if ($LASTEXITCODE) { throw "dotnet exited $LASTEXITCODE. Fix the cause in place. No alternate directories." }
}

function Assert-Layout {
    $allowed = 'bin','obj','publish','results'
    foreach ($dir in Get-ChildItem $art -Directory -Force) {
        if ($dir.Name -notin $allowed) { throw "Unexpected folder $dir" }
        if ($dir.Name -eq 'results') { continue }
        foreach ($project in Get-ChildItem $dir.FullName -Directory) {
            $slots = switch ($project.Name) {
                'Desktop' { 'debug_win-x64','release_win-x64' }
                'WinIcons' { 'debug','release' }
                'Core' { 'debug','release' }
                'Core.Tests' { 'debug','release' }
                default { throw "Unregistered project $project" }
            }
            foreach ($slot in Get-ChildItem $project.FullName -Directory) {
                if ($slot.Name -notin $slots) { throw "Unexpected build destination $slot" }
            }
        }
    }
}

Push-Location $root
$lock = $null
try {
    if (-not $IsWindows) { throw 'Use Windows 11 x64 with PowerShell 7.' }
    if ($Action -eq 'doctor') {
        foreach ($tool in 'git','task','dotnet','winapp') {
            if (!(Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Install $tool and add it to PATH." }
            (Get-Command $tool).Source
        }
        if ((dotnet --version) -ne '10.0.405') { throw 'Install .NET SDK 10.0.405 x64.' }
        $installed = dotnet --list-runtimes --arch x64
        foreach ($name in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
            $pattern = '^' + [regex]::Escape($name) + ' 10\.0\.\d+ \['
            if (!($installed | Select-String -Pattern $pattern)) {
                throw "Install $name 10.0.x x64."
            }
        }

        if (!(Get-AppxPackage -Name Microsoft.WindowsAppRuntime.2 | Where-Object Architecture -eq X64)) {
            throw 'Install the x64 Windows App Runtime for Windows App SDK 2.7.2.'
        }

        Write-Host 'Windows SDK BuildTools 10.0.28000.3231 is provisioned by task restore.'
        return
    }
    $null = New-Item -ItemType Directory -Force -Path $art
    try {
        $lock = [IO.File]::Open("$art/runner.lock",'OpenOrCreate','ReadWrite','None')
    } catch [IO.IOException] { throw 'Runner busy. Wait for the active command.' }
    Assert-Layout
    switch ($Action) {
        restore {
            $locks = @(Get-ChildItem src,tests -Filter packages.lock.json -Recurse)
            if ($locks.Count -eq 0) { Invoke-DotNet restore Desktop.slnx }
            else { Invoke-DotNet restore Desktop.slnx --locked-mode }
        }
        build {
            $busy = Get-Process -Name 'WinIcons' -ErrorAction SilentlyContinue |
                Where-Object Path -eq $exe
            if ($busy) { throw "Close $exe (PID $($busy.Id)) before building." }
            Build-Desktop Debug
        }
        test {
            Invoke-DotNet test --project tests/Core.Tests/Core.Tests.csproj --configuration Debug --no-build --no-restore --minimum-expected-tests 2 --results-directory "$art/results"
        }
        run { Start-Process -FilePath $exe }
        smoke { & "$PSScriptRoot/smoke.ps1" -Exe $exe }
        build-release { Build-Desktop Release }
        publish-release { Publish-Desktop }
        release {
            Build-Desktop Release
            Publish-Desktop
        }
        audit { Get-ChildItem $art -File -Recurse | Measure-Object Length -Sum }
    }
    Assert-Layout
} finally {
    if ($lock) { $lock.Dispose() }
    Pop-Location
}
