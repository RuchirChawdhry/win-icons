#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$commit = git -C $root rev-parse --verify HEAD
if ($LASTEXITCODE) { throw 'No commit to release.' }

$changes = git -C $root status --porcelain --untracked-files=no
if ($LASTEXITCODE -or $changes) { throw 'Commit tracked changes before tagging.' }

$version = & "$PSScriptRoot/version.ps1"
if ($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw "Invalid release version: $version"
}

# Push a lightweight tag for this exact commit. Never force an existing tag.
git -C $root push origin "${commit}:refs/tags/v$version"
if ($LASTEXITCODE) { throw "Could not push v$version." }
