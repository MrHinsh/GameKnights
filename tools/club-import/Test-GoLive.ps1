#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Rehearse going live: import the real club file into a fresh, empty local database and report the counts.
.DESCRIPTION
    Runs the go-live rehearsal test (tests/E2E/GoLiveImportTests.cs) with GK_GOLIVE_FILE set: the app starts on a
    new SQLite file with no seed, its first account sets the club up (and so is organiser and system admin), and
    the file goes through the import's MCP tool (POST /api/import), a dry run first, as on go-live day. The
    database is deleted afterwards. Prints counts only (people, nights, tables, nominations, BGG usernames),
    never a name or a username; the report is kept in private/club-import/golive-report.json.
.EXAMPLE
    ./Test-GoLive.ps1
#>
[CmdletBinding()]
param(
    [string]$File = (Join-Path $PSScriptRoot '../../private/ssbg-import-current.json'),
    [string]$Report = (Join-Path $PSScriptRoot '../../private/club-import/golive-report.json')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$File = (Resolve-Path $File).Path
if (-not $File.StartsWith((Join-Path $repo 'private'), [StringComparison]::OrdinalIgnoreCase)) { throw 'The real file names people: it must be under private/.' }
$Report = [IO.Path]::GetFullPath($Report)
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')
Backup-PrivateFile $Report (Join-Path $repo 'private/backups/club-import')
Remove-Item $Report -ErrorAction SilentlyContinue

$env:GK_GOLIVE_FILE = $File
$env:GK_GOLIVE_REPORT = $Report
try {
    # Only pass or fail is shown: the test's own output could carry the app's log.
    $out = dotnet test (Join-Path $repo 'tests/E2E/E2E.csproj') -- --filter-method 'GameKnights.Tests.E2E.GoLiveImportTests.Go_live_rehearsal_imports_the_real_file_into_a_fresh_database' 2>&1
    $ok = $LASTEXITCODE -eq 0
}
finally {
    Remove-Item Env:GK_GOLIVE_FILE, Env:GK_GOLIVE_REPORT -ErrorAction SilentlyContinue
}
if (-not $ok -or -not (Test-Path $Report)) { throw "The rehearsal failed: run tests/E2E GoLiveImportTests yourself to see why (its output may name people)." }
Get-Content $Report -Raw
