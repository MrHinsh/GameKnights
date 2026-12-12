#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Keep this week's snapshot of the sign-up sheet's "Sign Up Here" tab: one file per club night, under
    private/club-import/weekly/<night date>/signup.csv.
.DESCRIPTION
    The night is the meeting date the tab is for: the next meeting day, today included (Get-ClubNightDate, the rule
    Build-ClubData.ps1 uses). While the sheet still shows that night, each run replaces the night's snapshot with the
    latest sheet data, so it stays up to date through voting; the copy it replaces goes first to
    private/backups/club-import/weekly/<night date>/ with the time in its name. Once the sheet moves on to the next
    night, the old night's snapshot is final: this script only ever writes the night the sheet shows now, and refuses
    any other (-NightDate).

    A snapshot with fewer sign-ups or ballots than the one it would replace is not written (a sheet reset mid-week
    must not wipe a good snapshot): it reports that and stops, unless -Force is given. Nothing it prints names a
    person. It returns what it did: written, replaced, unchanged, kept or refused.

    The tab is downloaded with Export-ClubSheets.ps1's gviz export by tab name (ClubSheets.ps1); -SourceCsv takes a
    CSV already exported instead.
.EXAMPLE
    ./Save-WeeklySignUp.ps1
#>
[CmdletBinding()]
param(
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$WeeklyDir = (Join-Path $PSScriptRoot '../../private/club-import/weekly'),
    [string]$BackupDir = (Join-Path $PSScriptRoot '../../private/backups/club-import/weekly'),
    [string]$SourceCsv,
    [string]$NightDate,
    [datetime]$Today = (Get-Date),
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubSignUp.ps1')
. (Join-Path $PSScriptRoot 'ClubSheets.ps1')
$src = Get-Content $Sources -Raw | ConvertFrom-Json

$night = Get-ClubNightDate $src.club.meetingDay $Today
if ($NightDate -and $NightDate -ne $night) {
    Write-Host "  refused: the sheet shows the night of $night; the snapshot of $NightDate is not written (a past week's snapshot is final)."
    return 'refused'
}

$dir = Join-Path $WeeklyDir $night
$target = Join-Path $dir 'signup.csv'
if (Test-Path (Join-Path $dir 'signup.json')) {
    Write-Host "  refused: $night already has a snapshot (signup.json); one snapshot per week."
    return 'refused'
}
New-Item -ItemType Directory -Force $dir | Out-Null
$tmp = "$target.download"
if ($SourceCsv) { Copy-Item $SourceCsv $tmp -Force } else { [void](Save-SheetTabCsv $src.signUp.sheetId $src.signUp.tabs.signUp $tmp) }

function Measure-Csv([string]$Path) { Measure-SignUpSheet (Read-SignUpSheet @(Import-Csv $Path -Header (1..16 | ForEach-Object { "c$_" }))) }
$new = Measure-Csv $tmp
if (-not (Test-Path $target)) {
    Move-Item $tmp $target
    Write-Host "  ${night}: snapshot written ($($new.SignUps) sign-ups, $($new.Ballots) ballots)"
    return 'written'
}

if ((Get-FileHash $tmp).Hash -eq (Get-FileHash $target).Hash) {
    Remove-Item $tmp
    Write-Host "  ${night}: snapshot unchanged ($($new.SignUps) sign-ups, $($new.Ballots) ballots)"
    return 'unchanged'
}

$old = Measure-Csv $target
if (($new.SignUps -lt $old.SignUps -or $new.Ballots -lt $old.Ballots) -and -not $Force) {
    Remove-Item $tmp
    Write-Host "  ${night}: snapshot kept: the sheet has $($new.SignUps) sign-ups and $($new.Ballots) ballots, fewer than the snapshot's $($old.SignUps) and $($old.Ballots). Use -Force to replace it."
    return 'kept'
}

$backupNight = Join-Path $BackupDir $night
New-Item -ItemType Directory -Force $backupNight | Out-Null
Copy-Item $target (Join-Path $backupNight ('signup.{0}.csv' -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
Move-Item $tmp $target -Force
Write-Host "  ${night}: snapshot replaced ($($old.SignUps) -> $($new.SignUps) sign-ups, $($old.Ballots) -> $($new.Ballots) ballots; the previous copy is backed up)"
'replaced'
