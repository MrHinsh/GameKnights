#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Download the club's sheets as CSV, one file per tab, into the private raw folder.
.DESCRIPTION
    Reads private/club-import/sources.json (see sources.example.json). Uses the sheets' public CSV export,
    so each sheet must be readable by anyone with the link. Writes only to private/: the data names real people.
#>
[CmdletBinding()]
param(
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$RawDir = (Join-Path $PSScriptRoot '../../private/club-import/raw')
)
$ErrorActionPreference = 'Stop'
$src = Get-Content $Sources -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Force $RawDir | Out-Null

function Save-Tab([string]$SheetId, [string]$Tab, [string]$File) {
    $url = "https://docs.google.com/spreadsheets/d/$SheetId/gviz/tq?tqx=out:csv&headers=0&sheet=" + [uri]::EscapeDataString($Tab)
    Invoke-WebRequest $url -OutFile (Join-Path $RawDir $File)
    Write-Host "  $File  ($Tab)"
}

$s = $src.signUp
Save-Tab $s.sheetId $s.tabs.signUp 'signup.csv'
Save-Tab $s.sheetId $s.tabs.seats "seats-$($s.year).csv"
Save-Tab $s.sheetId $s.tabs.hosts "hosts-$($s.year).csv"
Save-Tab $s.sheetId $s.tabs.check 'check.csv'
foreach ($y in $src.yearly) {
    Save-Tab $y.sheetId $y.tabs.hosts "hosts-$($y.year).csv"
    Save-Tab $y.sheetId $y.tabs.games "games-$($y.year).csv"
}
