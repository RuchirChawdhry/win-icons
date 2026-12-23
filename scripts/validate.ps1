#requires -Version 7.0
[CmdletBinding()]
param([switch]$Staged)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$temp = Join-Path ([IO.Path]::GetTempPath()) ("winicons-" + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $temp
Push-Location $root
try {
    $files = @(git -c core.quotepath=false ls-files --cached)
    if ($LASTEXITCODE) { throw 'Cannot read the Git index.' }
    $xmlFiles = @($files | Where-Object { $_ -match '\.(xml|xaml|csproj|props|targets|slnx|wixproj|wxs|wxl|wxi|svg)$' })
    $workflows = @($files | Where-Object { $_ -match '^\.github/workflows/[^/]+\.ya?ml$' })
    if (!$workflows.Count) { throw 'No GitHub workflows found.' }
    if ($Staged) {
        # Use the Git index even for partially staged files. Never touch the working tree.
        $snapshot = Join-Path $temp 'index'
        $inputs = $xmlFiles + $workflows + @('packaging/variables.yml','packaging/Generate-Variables.ps1')
        $inputs | git checkout-index "--prefix=$snapshot/" --stdin
        if ($LASTEXITCODE) { throw 'Cannot read staged validation inputs.' }
        Set-Location $snapshot
    }

    foreach ($file in $xmlFiles) {
        try {
            $doc = [xml](Get-Content -LiteralPath $file -Raw)
            if (!$doc.DocumentElement) { throw 'Missing XML root.' }
            if ($file -match '\.wxs$' -and $doc.DocumentElement.LocalName -ne 'Wix') { throw 'Expected Wix root.' }
        } catch { throw "$file - $($_.Exception.Message)" }
    }

    $desktop = [xml](Get-Content src/Desktop/Desktop.csproj -Raw)
    foreach ($item in $desktop.SelectNodes('//Content[@Include and not(ancestor::Target)]')) {
        foreach ($path in $item.GetAttribute('Include').Split(';')) {
            $normalized = $path.Trim().Replace('\','/') -replace '^\./',''
            if ($normalized -match '^Assets/.*\.(png|ico|jpg|jpeg|gif|bmp|svg)$' -or $normalized -match '^Assets/.*\*$') {
                throw "Desktop.csproj: use Content Update for SDK asset '$path' to avoid PRI277."
            }
        }
    }

    $wix = [xml](Get-Content packaging/WinIcons.wixproj -Raw)
    if (!$wix.SelectSingleNode('/Project/PropertyGroup/AcceptEula[text()="wix7"]')) {
        throw 'WinIcons.wixproj must select the WiX 7 EULA.'
    }
    $generated = Join-Path $temp 'Variables.wxi'
    & ./packaging/Generate-Variables.ps1 -OutputPath $generated
    $expected = (Get-Content $generated -Raw).Replace("`r", '')
    $current = (Get-Content packaging/Variables.wxi -Raw).Replace("`r", '')
    if ($expected -cne $current) { throw 'Stale Variables.wxi. Run pwsh -File packaging/Generate-Variables.ps1 and stage the output.' }
    foreach ($asset in 'src/Desktop/Assets/WinIcons.png','src/Desktop/Assets/Taskbar.ico','packaging/assets/WinIcons.png') {
        if ($asset -cnotin $files) { throw "Missing tracked branding asset: $asset" }
    }

    if (Get-Command actionlint -ErrorAction SilentlyContinue) {
        actionlint @workflows
    } elseif ($env:GITHUB_ACTIONS -eq 'true') {
        $env:GOBIN = Join-Path $env:RUNNER_TEMP 'winicons-lint'
        $lint = Join-Path $env:GOBIN 'actionlint.exe'
        if (!(Test-Path $lint)) {
            go install github.com/rhysd/actionlint/cmd/actionlint@v1.7.9
            if ($LASTEXITCODE) { throw 'Could not install actionlint.' }
        }
        & $lint @workflows
    } else { throw 'Install actionlint and add it to PATH. See README.md.' }
    if ($LASTEXITCODE) { throw 'Workflow validation failed. See actionlint diagnostics above.' }
    Write-Host "Validated $($workflows.Count) workflows, $($xmlFiles.Count) XML files and WiX packaging."
} catch {
    if ($env:GITHUB_STEP_SUMMARY) {
        "### Repository validation failed`n`n    $($_.Exception.Message)" >> $env:GITHUB_STEP_SUMMARY
    }
    throw
} finally {
    Pop-Location
    Remove-Item -LiteralPath $temp -Recurse -Force
}
