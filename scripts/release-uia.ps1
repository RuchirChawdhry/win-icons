# Runs in the same STA as scripts/smoke.ps1 with its process-scoped UIA helpers.
$ErrorActionPreference = 'Stop'
function Wait-State([string]$description, [scriptblock]$check) {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        Assert-Running
        try {
            if (& $check) { Write-Host "PASS - $description"; return }
        } catch [Windows.Automation.ElementNotAvailableException] { }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "UIA timeout - $description"
}

function Get-NamedControl([string]$id) {
    $control = Wait-Control $id
    if ([string]::IsNullOrWhiteSpace($control.Current.Name)) { throw "Missing accessible name on $id" }
    Write-Host "$id - $($control.Current.Name)"
    return $control
}

function Test-Toggle([string]$id) {
    $control = Get-NamedControl $id
    $toggle = $control.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
    $original = $toggle.Current.ToggleState
    $toggle.Toggle()
    Wait-State "$id changes" { $toggle.Current.ToggleState -ne $original }
    $toggle.Toggle()
    Wait-State "$id restored" { $toggle.Current.ToggleState -eq $original }
}

function Select-Scope([string]$id, [string]$heading) {
    $control = Get-NamedControl $id
    $selection = $control.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
    $selection.Select()
    Wait-State "$heading selected" {
        $selection.Current.IsSelected -and (Wait-Control Heading).Current.Name -eq $heading
    }
}

foreach ($id in 'OpenSettings','QuickActions','MenuHelp','ToggleSidebar','Tiles') {
    $null = Get-NamedControl $id
}
Invoke-Control OpenSettings
Test-Toggle ThemeSwitch
Test-Toggle Ink
$size = Get-NamedControl PixelSize
$picker = $size.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
$picker.Expand()
Wait-State 'Export sizes expanded' { $picker.Current.ExpandCollapseState -eq 'Expanded' }
$picker.Collapse()
Wait-State 'Export sizes collapsed' { $picker.Current.ExpandCollapseState -eq 'Collapsed' }
Invoke-Control CloseSettings
Wait-Control SettingsHeading $false

# A narrow window starts with its navigation pane closed.
$window = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
$nav = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,
    [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'Scopes'))
if (!$nav -or $nav.Current.IsOffscreen) { Invoke-Control ToggleSidebar }
$filter = (Get-NamedControl SourceFilter).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern)
$filter.SetValue('Segoe')
Wait-State 'Source filter accepts text' { $filter.Current.Value -eq 'Segoe' }
$filter.SetValue('')
Wait-State 'Source filter clears' { $filter.Current.Value -eq '' }

Select-Scope ScopeCurated 'All curated'
$null = Get-NamedControl CuratedChoice
Select-Scope ScopeFavorites 'Favorites'
Wait-Control CuratedChoice $false
Select-Scope ScopeAllIcons 'All icons'
Wait-Control ResetButton $false
$grid = Get-NamedControl Tiles
$selection = $grid.GetCurrentPattern([Windows.Automation.SelectionPattern]::Pattern)
Wait-State 'Result grid exposes a selected icon with a readable name and stable ID' {
    $items = $selection.Current.GetSelection()
    $items.Count -gt 0 -and $items[0].Current.AutomationId -like 'Icon-*' -and
        ![string]::IsNullOrWhiteSpace($items[0].Current.Name)
}
$null = Get-NamedControl PageLabel
$null = Get-NamedControl Status
Write-Host 'Installed Win Icons UI Automation checks passed.'
