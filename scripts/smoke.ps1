param([Parameter(Mandatory)][string]$Exe, [switch]$Full)
$ErrorActionPreference = 'Stop'
# Windows PowerShell carries the desktop UI Automation assemblies.
if ($PSVersionTable.PSEdition -eq 'Core') {
    $options = @()
    if ($Full) { $options += '-Full' }
    & powershell.exe -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File $PSCommandPath -Exe $Exe @options
    if ($LASTEXITCODE) { throw "Settings smoke failed ($LASTEXITCODE)." }
    return
}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$started = Get-Date
$process = Start-Process -FilePath $Exe -WorkingDirectory (Split-Path $Exe) -PassThru
function Assert-Running {
    $process.Refresh()
    if ($process.HasExited) { throw "Win Icons exited with code $($process.ExitCode)." }
}
function Wait-Control([string]$id, [bool]$visible = $true) {
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 150
        Assert-Running
        if (!$process.MainWindowHandle -or $process.MainWindowTitle -cne 'Win Icons') { continue }
        try {
            $window = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
            $item = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            $shown = $item -and !$item.Current.IsOffscreen
            if (!$visible -and !$shown) { return }
            if ($visible -and $shown -and $item.Current.IsEnabled) { return $item }
        } catch [Windows.Automation.ElementNotAvailableException] { continue }
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $id visible=$visible."
}
function Invoke-Control([string]$id) {
    $button = Wait-Control $id
    Write-Host "Invoking $id"
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
try {
    foreach ($cycle in 1,2) {
        Invoke-Control OpenSettings
        $null = Wait-Control SettingsHeading
        $null = Wait-Control ThemeSwitch
        Invoke-Control CloseSettings
        Wait-Control SettingsHeading $false
        Write-Host "Settings cycle $cycle passed."
    }
    if ($Full) { & "$PSScriptRoot/release-uia.ps1" }
    Start-Sleep -Seconds 5
    Assert-Running
} catch {
    Start-Sleep -Seconds 2
    Get-WinEvent -FilterHashtable @{ LogName='Application'; StartTime=$started; Id=1000,1026 } -ErrorAction SilentlyContinue |
        Where-Object Message -Match 'WinIcons' | Select-Object -First 3 -ExpandProperty Message | Out-Host
    throw
} finally {
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(3000)) { $process.Kill() }
    }
    $process.Dispose()
}
