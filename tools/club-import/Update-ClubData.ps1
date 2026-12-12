#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Refresh the club's data in one go: export the sheets, rebuild the real-names import file, then rebuild the
    anonymised test scenario from it.
.DESCRIPTION
    1. Export-ClubSheets.ps1 downloads every tab in private/club-import/sources.json (the BGG Lists tab included).
    2. Build-ClubData.ps1 writes private/ssbg-import-current.json: the real club, with history, series, one-offs,
       this week (nominations, ballots, registrations), members and their BGG usernames.
    3. ConvertTo-ClubScenario.ps1 writes tests/assets/senario-democracy-01.json from it through the permanent
       people map (private/club-import/people-map.json), so everyone keeps their made-up name.

    Before any private file is replaced, a copy goes to private/backups/club-import/ with the time in its name.
    Nothing it prints names a person. With no new sheet data, a refresh leaves the scenario unchanged.
.EXAMPLE
    ./Update-ClubData.ps1
.EXAMPLE
    ./Update-ClubData.ps1 -SkipExport -CurrentDate 2026-12-14
#>
[CmdletBinding()]
param(
    [switch]$SkipExport,
    [string]$CurrentDate,
    [string]$Organiser,
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$RealOut = (Join-Path $PSScriptRoot '../../private/ssbg-import-current.json'),
    [string]$Scenario = (Join-Path $PSScriptRoot '../../tests/assets/senario-democracy-01.json'),
    [string]$Map = (Join-Path $PSScriptRoot '../../private/club-import/people-map.json'),
    [string]$BackupDir = (Join-Path $PSScriptRoot '../../private/backups/club-import')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')
$src = Get-Content $Sources -Raw | ConvertFrom-Json
$privateDir = Split-Path $Sources -Parent

if (-not $SkipExport) {
    Write-Host 'Export the sheets'
    & (Join-Path $PSScriptRoot 'Export-ClubSheets.ps1') -Sources $Sources -BackupDir (Join-Path $BackupDir 'raw')
}

Write-Host 'Build the real-names import file'
$cache = Join-Path $privateDir $(if ($src.PSObject.Properties['bggCache']) { $src.bggCache } else { 'bgg-cache.json' })
Backup-PrivateFile $cache $BackupDir
$new = "$RealOut.new"
$build = @{ Out = $new; Sources = $Sources; BggCache = $cache }
if ($CurrentDate) { $build.CurrentDate = $CurrentDate }
if ($Organiser) { $build.Organiser = $Organiser }
& (Join-Path $PSScriptRoot 'Build-ClubData.ps1') @build
Backup-PrivateFile $RealOut $BackupDir
Move-Item $new $RealOut -Force

Write-Host 'Build the anonymised scenario'
$convert = @{ Real = $RealOut; Scenario = $Scenario; Map = $Map; BackupDir = $BackupDir }
if (-not (Test-Path $Map)) { $convert.SeedFrom = $Scenario }
& (Join-Path $PSScriptRoot 'ConvertTo-ClubScenario.ps1') @convert
