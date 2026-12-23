#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $SourceDir,
    [Parameter(Mandatory)] [string] $OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $SourceDir).Path
if (-not (Test-Path -LiteralPath (Join-Path $root 'WinIcons.exe') -PathType Leaf)) {
    throw "Missing WinIcons.exe in published application: $root"
}

# Framework-dependent WinUI apps still need their own resource index.
if (-not (Test-Path -LiteralPath (Join-Path $root 'WinIcons.pri') -PathType Leaf) -and
    -not (Test-Path -LiteralPath (Join-Path $root 'resources.pri') -PathType Leaf)) {
    throw "Published payload lacks the app's PRI: $root"
}

$namespace = 'http://wixtoolset.org/schemas/v4/wxs'
$registryKey = 'Software\RuchirChawdhry\WinIcons\Installer'
$doc = [System.Xml.XmlDocument]::new()

function Add-Element($Parent, [string]$Name, [hashtable]$Attributes) {
    $element = $doc.CreateElement($Name, $namespace)
    foreach ($key in ($Attributes.Keys | Sort-Object)) {
        $element.SetAttribute([string]$key, [string]$Attributes[$key])
    }
    [void]$Parent.AppendChild($element)
    return $element
}

function Get-Hash([string]$RelativePath) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($RelativePath.ToLowerInvariant())
    )).ToLowerInvariant()
}

function Get-ComponentGuid([string]$RelativePath) {
    $hash = [Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes("WinIcons/payload/$($RelativePath.ToLowerInvariant())")
    )
    return [Guid]::new([byte[]]($hash[0..15])).ToString('D')
}

function Add-KeyPath($Component, [string]$Name) {
    [void](Add-Element $Component 'RegistryValue' @{
        Root = 'HKCU'; Key = $registryKey; Name = $Name
        Type = 'integer'; Value = '1'; KeyPath = 'yes'
    })
}

$wix = Add-Element $doc 'Wix' @{}
$fragment = Add-Element $wix 'Fragment' @{}
$directoryRef = Add-Element $fragment 'DirectoryRef' @{Id = 'INSTALLFOLDER'}
$group = Add-Element $fragment 'ComponentGroup' @{Id = 'ApplicationFiles'}
$directoryIds = @{ '' = 'INSTALLFOLDER' }
$directoryNodes = @{ '' = $directoryRef }

function Add-Directory([string]$RelativePath) {
    if ($directoryIds.ContainsKey($RelativePath)) { return }
    $parent = [IO.Path]::GetDirectoryName($RelativePath)
    if ($null -eq $parent) { $parent = '' }
    Add-Directory $parent
    $id = 'dir_' + (Get-Hash $RelativePath).Substring(0,32)
    $directoryNodes[$RelativePath] = Add-Element $directoryNodes[$parent] 'Directory' @{
        Id = $id; Name = [IO.Path]::GetFileName($RelativePath)
    }
    $directoryIds[$RelativePath] = $id
}

$excludedExtensions = '.pdb','.xml','.map','.dbg','.tmp','.bak'
$files = @(Get-ChildItem -LiteralPath $root -File -Recurse |
    Where-Object { $_.Extension -notin $excludedExtensions } |
    Sort-Object FullName)

foreach ($file in $files) {
    $relative = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('/','\')
    $directory = [IO.Path]::GetDirectoryName($relative)
    if ($null -eq $directory) { $directory = '' }
    Add-Directory $directory

    $id = 'file_' + (Get-Hash $relative).Substring(0,32)
    $component = Add-Element $group 'Component' @{
        Id = $id; Directory = $directoryIds[$directory]; Guid = (Get-ComponentGuid $relative)
    }
    [void](Add-Element $component 'File' @{
        Id = $id; Source = ('$(var.SourceDir)\' + $relative); KeyPath = 'no'
    })
    Add-KeyPath $component $id
}

foreach ($directory in ($directoryIds.Keys | Sort-Object)) {
    $id = 'cleanup_' + (Get-Hash $directory).Substring(0,32)
    $component = Add-Element $group 'Component' @{
        Id = $id; Directory = $directoryIds[$directory]; Guid = '*'
    }
    Add-KeyPath $component $id
    [void](Add-Element $component 'RemoveFolder' @{Id = $id; On = 'uninstall'})
}

$destination = [IO.Path]::GetFullPath($OutputPath)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
$settings = [System.Xml.XmlWriterSettings]::new()
$settings.Indent = $true
$settings.Encoding = [Text.UTF8Encoding]::new($false)
$writer = [System.Xml.XmlWriter]::Create($destination, $settings)
try { $doc.Save($writer) } finally { $writer.Dispose() }
Write-Host "Generated $($files.Count) per-user payload components in $destination."
