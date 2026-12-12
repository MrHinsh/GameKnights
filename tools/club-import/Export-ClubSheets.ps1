#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Download the club's sheets as CSV, one file per tab, into the private raw folder.
.DESCRIPTION
    Reads private/club-import/sources.json (see sources.example.json). Uses the sheets' public CSV export,
    so each sheet must be readable by anyone with the link. Writes only to private/: the data names real people.
    Each file it replaces is copied first to private/backups/club-import/raw/, with the time in its name.
#>
[CmdletBinding()]
param(
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$RawDir = (Join-Path $PSScriptRoot '../../private/club-import/raw'),
    [string]$BackupDir = (Join-Path $PSScriptRoot '../../private/backups/club-import/raw')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')
$src = Get-Content $Sources -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Force $RawDir | Out-Null

function Save-Tab([string]$SheetId, [string]$Tab, [string]$File) {
    # The gviz CSV export, by tab name (a tab's gid in the sheet's own links can point at another tab).
    $url = "https://docs.google.com/spreadsheets/d/$SheetId/gviz/tq?tqx=out:csv&headers=0&sheet=" + [uri]::EscapeDataString($Tab)
    $path = Join-Path $RawDir $File
    $tmp = "$path.download"
    Invoke-WebRequest $url -OutFile $tmp
    Backup-PrivateFile $path $BackupDir
    Move-Item $tmp $path -Force
    Write-Host "  $File  ($Tab)"
}

$s = $src.signUp
Save-Tab $s.sheetId $s.tabs.signUp 'signup.csv'
Save-Tab $s.sheetId $s.tabs.seats "seats-$($s.year).csv"
Save-Tab $s.sheetId $s.tabs.hosts "hosts-$($s.year).csv"
Save-Tab $s.sheetId $s.tabs.check 'check.csv'
if ($s.tabs.PSObject.Properties['bggLists']) { Save-Tab $s.sheetId $s.tabs.bggLists 'bgg-lists.csv' }
foreach ($y in $src.yearly) {
    Save-Tab $y.sheetId $y.tabs.hosts "hosts-$($y.year).csv"
    Save-Tab $y.sheetId $y.tabs.games "games-$($y.year).csv"
}
