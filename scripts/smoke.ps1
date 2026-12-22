param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$process = Start-Process -FilePath $Exe -PassThru
try {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
        if ($process.HasExited) { throw "Early exit $($process.ExitCode)" }
        if ($timer.Elapsed.TotalSeconds -gt 20) { throw 'UI smoke timeout' }
        if (!$process.MainWindowHandle) { continue }
        $window = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
        $button = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'OpenSettings'))
    } until ($button)
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    do {
        Start-Sleep -Milliseconds 100
        $heading = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'SettingsHeading'))
        if ($timer.Elapsed.TotalSeconds -gt 25) { throw 'Settings pane missing' }
    } until ($heading)
} finally {
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(3000)) { $process.Kill() }
    }
    $process.Dispose()
}
