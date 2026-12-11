#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Turn the exported sheets into one club data file: club, members, games, history and (for a test
    scenario) this week.
.DESCRIPTION
    Run Export-ClubSheets.ps1 first. Names are matched ignoring case, punctuation and spacing, and the
    sheet's own merges (Stat Check, "Combine with?") join two spellings of one person. Game ids come from
    the club's own sheets first (Stat Check, yearly Game Details, also by base name without "+ ..."), then
    from a BGG search (Resolve-BggGames.ps1), which also supplies each game's details.

    -Anonymise writes a test scenario: people become "Person NN", numbered like -CurrentFrom (this week's
    hosts, then everyone else in sign-up order, then the rest of history), the club is renamed "Test Club" at
    "Test Venue", and this week is taken from -CurrentFrom. Without it the file keeps real names and has no
    current week; it must then stay in private/.
.EXAMPLE
    ./Build-ClubData.ps1 -Anonymise -CurrentFrom ../../tests/assets/test-senario-1.json -Out ../../tests/assets/senario-democracy-01.json
.EXAMPLE
    ./Build-ClubData.ps1 -Out ../../private/club-import/club-data.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Out,
    [switch]$Anonymise,
    [string]$CurrentFrom,
    [string]$Organiser,
    [string]$CurrentDate,
    [string]$BggCache = (Join-Path $PSScriptRoot '../../private/club-import/bgg-cache.json'),
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$RawDir = (Join-Path $PSScriptRoot '../../private/club-import/raw')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubSignUp.ps1')
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outFull = [IO.Path]::GetFullPath($Out)
if (-not $Anonymise -and -not $outFull.StartsWith((Join-Path $repo 'private'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Without -Anonymise the file names real people: write it under private/.'
}
if ($Anonymise -and -not $CurrentFrom) { throw '-Anonymise needs -CurrentFrom: the scenario that holds this week, already anonymised.' }

$src = Get-Content $Sources -Raw | ConvertFrom-Json
function Read-Raw([string]$File, [int]$Cols) { Import-Csv (Join-Path $RawDir $File) -Header (1..$Cols | ForEach-Object { "c$_" }) }
function Get-Key([string]$s) { ($s -replace '[^\p{L}\p{N} ]', '' -replace '\s+', ' ').Trim().ToLowerInvariant() }
function Get-Date2([string]$s, [int]$Year) { ([datetime]::ParseExact("$($s.Trim()) $Year", 'dd MMM yyyy', [cultureinfo]::InvariantCulture)).ToString('yyyy-MM-dd') }

# People: one key per person, after the sheet's merges (listed both ways: the first seen wins).
$check = Read-Raw 'check.csv' 18 | Select-Object -Skip 3
$alias = @{}
foreach ($r in $check | Where-Object { $_.c4 -and $_.c4 -notmatch 'Correct' }) {
    $a = Get-Key $r.c2; $b = Get-Key $r.c4
    if (-not $alias.ContainsKey($b)) { $alias[$a] = $b }
}
$people = [ordered]@{}
function Get-Person([string]$Name) {
    $k = Get-Key $Name
    if (-not $k) { return $null }
    if ($alias.ContainsKey($k)) { $k = $alias[$k] }
    if (-not $people.Contains($k)) { $people[$k] = if ($Anonymise) { 'Person {0:D2}' -f ($people.Count + 1) } else { $Name.Trim() } }
    $people[$k]
}

# Game ids the club recorded itself, by year: one name can mean different editions in different years.
$clubIds = @{}
$clubIds[[int]$src.signUp.year] = @{}
foreach ($r in $check | Where-Object { $_.c12 -and $_.c13 -match '^\d+$' }) { $clubIds[[int]$src.signUp.year][(Get-Key $r.c12)] = [int]$r.c13 }
foreach ($y in $src.yearly) {
    $clubIds[[int]$y.year] = @{}
    foreach ($r in Read-Raw "games-$($y.year).csv" 11 | Where-Object { $_.c3 -match '^\d+$' }) { $clubIds[[int]$y.year][(Get-Key $r.c1)] = [int]$r.c3 }
}
function Get-ClubId([string]$Game, [int]$Year) {
    $k = Get-Key $Game
    $b = Get-Key ((($Game -split ' \+ ')[0]) -replace '\(.*?\)', '')
    # The night's own year first, then the others, newest first.
    foreach ($y in @($Year) + @($clubIds.Keys | Where-Object { $_ -ne $Year } | Sort-Object -Descending)) {
        if (-not $clubIds.ContainsKey($y)) { continue }
        if ($clubIds[$y].ContainsKey($k)) { return $clubIds[$y][$k] }
        if ($clubIds[$y].ContainsKey($b)) { return $clubIds[$y][$b] }
    }
    $null
}

# This week first, so a test scenario keeps -CurrentFrom's numbering.
$current = $null
if ($Anonymise) {
    $s1 = Get-Content $CurrentFrom -Raw | ConvertFrom-Json
    $su = Read-Raw 'signup.csv' 16
    $hosts = @($su | Where-Object { $_.c2 -match '^Host \d+' } | ForEach-Object { $_.c3.Trim() } | Where-Object { $_ })
    $others = @($su | Where-Object { $_.c6 -match '^(Attendee|Reserve) \d+' -and $_.c7.Trim() -and $_.c7.Trim() -notin $hosts } | ForEach-Object { $_.c7.Trim() })
    $ballots = if ($s1.PSObject.Properties['current']) { $s1.current.ballots } else { $s1.ballots }
    foreach ($n in @($hosts + $others)[0..($ballots.Count - 1)]) { [void](Get-Person $n) }
    $current = if ($s1.PSObject.Properties['current']) { $s1.current } else { [ordered]@{ organiser = $s1.organiser; hosts = $s1.hosts; ballots = $s1.ballots } }
} else {
    # A real export: this week straight from the sign-up sheet.
    $sheet = Read-SignUpSheet @(Read-Raw 'signup.csv' 16)
    if ($sheet.Hosts.Count -or $sheet.Attendees.Count) {
        if (-not $Organiser) { $Organiser = $sheet.Hosts[0].Name; Write-Warning "No -Organiser: using the first host." }
        foreach ($n in @($sheet.Hosts.Name) + @($sheet.Attendees.Name)) { [void](Get-Person $n) }
        $currentNames = @($sheet.Hosts | ForEach-Object Games) + @($sheet.Attendees | ForEach-Object Choices)
    }
}

# History. Tables are (night, game) with a host and the players seated.
$tables = [System.Collections.Generic.List[object]]::new()
$s = $src.signUp
$hostOf = @{}
foreach ($h in Read-Raw "hosts-$($s.year).csv" 9 | Select-Object -Skip 2 | Where-Object { $_.c7 -and $_.c9 -and $_.c9 -ne '-' }) {
    $hostOf["$(Get-Key $h.c7)|$(Get-Key $h.c8)"] = $h.c9
}
$seatRows = Read-Raw "seats-$($s.year).csv" 28 | Select-Object -Skip 2
$nightStats = @{}
foreach ($r in $seatRows | Where-Object { $_.c21 }) { $nightStats[$r.c21.Trim()] = $r }
foreach ($night in $seatRows | Where-Object { $_.c17 -and $_.c19 -and $_.c19 -ne '-' } | Group-Object { $_.c17.Trim() }) {
    foreach ($t in $night.Group | Group-Object { $_.c18.Trim() }) {
        $tables.Add([pscustomobject]@{
            Date = Get-Date2 $night.Name $s.year; Game = $t.Name
            Host = $hostOf["$(Get-Key $night.Name)|$(Get-Key $t.Name)"]; Players = @($t.Group | ForEach-Object { $_.c19 })
            Stats = $nightStats[$night.Name]
        })
    }
}
foreach ($y in $src.yearly) {
    foreach ($r in Read-Raw "hosts-$($y.year).csv" 18 | Where-Object { $_.c12 -match '^\d\d \w{3}' -and $_.c13 }) {
        $h = $r.c14.Trim()
        $tables.Add([pscustomobject]@{ Date = Get-Date2 $r.c12 $y.year; Game = $r.c13.Trim(); Host = $(if ($h -and $h -ne '-') { $h }); Players = @(); Stats = $null })
    }
}

# Games: the club's ids, then BGG for the rest, and BGG details for all.
$unknown = @($tables | Where-Object { -not (Get-ClubId $_.Game ([int]$_.Date.Substring(0, 4))) } | ForEach-Object Game | Sort-Object -Unique)
$known = @($tables | ForEach-Object { Get-ClubId $_.Game ([int]$_.Date.Substring(0, 4)) } | Where-Object { $_ })
if ($current) { $known += @($current.hosts.games) }
if ($sheet) { $unknown = @($unknown) + @($currentNames | Where-Object { -not (Get-ClubId $_ ([int]$src.signUp.year)) }) | Sort-Object -Unique }
$bgg = & (Join-Path $PSScriptRoot 'Resolve-BggGames.ps1') -Names $unknown -Ids $known -Cache $BggCache
if ($sheet -and ($sheet.Hosts.Count -or $sheet.Attendees.Count)) {
    $week = ConvertTo-CurrentWeek $sheet $Organiser -Person { param($n) Get-Person $n } -ResolveGame {
        param($g)
        $id = Get-ClubId $g ([int]$src.signUp.year)
        # The cache's names keep their first spelling: match them ignoring case.
        if (-not $id) { $id = @($bgg.ids.Keys | Where-Object { $_ -eq $g -and $bgg.ids[$_] } | ForEach-Object { [int]$bgg.ids[$_] })[0] }
        $id
    }
    $current = $week.Current
    if ($CurrentDate) { $current.date = $CurrentDate }
    $known += @($current.hosts.games)
    $missing = @($known | Where-Object { $_ -and -not $bgg.games.ContainsKey("$_") } | Sort-Object -Unique)
    if ($missing) { $more = & (Join-Path $PSScriptRoot 'Resolve-BggGames.ps1') -Names @() -Ids $missing -Cache $BggCache; foreach ($k in $more.games.Keys) { $bgg.games[$k] = $more.games[$k] } }
    Write-Host "  current: $(@($current.hosts).Count) hosts, $(@($current.hosts.games | Sort-Object -Unique).Count) games, $(@($current.ballots).Count) sign-ups ($(@($current.ballots | Where-Object { $_.top.Count -or $_.happy.Count }).Count) with votes)"
    foreach ($r in $week.Reserves) { Write-Host "  reserve, not imported (no place in the contract): $r" }
    foreach ($r in $week.HostsWithoutSignUp) { Write-Host "  host without a sign-up row: $r" }
    foreach ($r in $week.Skipped) { Write-Host "  skipped: $r" }
}
function Get-GameId([string]$Game, [string]$Date) {
    $id = Get-ClubId $Game ([int]$Date.Substring(0, 4))
    if ($id) { return $id }
    if ($bgg.ids.ContainsKey($Game) -and $bgg.ids[$Game]) { return [int]$bgg.ids[$Game] }
    $null
}

$history = foreach ($night in $tables | Sort-Object Date | Group-Object Date) {
    $stats = ($night.Group | Where-Object Stats | Select-Object -First 1).Stats
    [ordered]@{
        date = $night.Name
        attendees = $(if ($stats) { [int]$stats.c23 } else { $null })
        cancelled = $(if ($stats) { [int]$stats.c24 } else { $null })
        tables = @($night.Group | ForEach-Object {
            [ordered]@{
                game = $_.Game; bggId = (Get-GameId $_.Game $_.Date)
                host = $(if ($_.Host) { Get-Person $_.Host })
                players = @($_.Players | ForEach-Object { Get-Person $_ } | Select-Object -Unique)
            }
        })
    }
}

$usedIds = @($history.tables.bggId) + @($known) | Where-Object { $_ } | Sort-Object -Unique
$club = [ordered]@{}
$src.club.PSObject.Properties | ForEach-Object { $club[$_.Name] = $_.Value }
if ($Anonymise) { $club.name = 'Test Club'; $club.venue = 'Test Venue' }
$doc = [ordered]@{
    club = $club
    members = @($people.Values)
    games = @($usedIds | ForEach-Object { $bgg.games["$_"] } | Where-Object { $_ })
    history = @($history)
}
if ($current) { $doc.current = $current }
$doc | ConvertTo-Json -Depth 8 | Set-Content $Out -Encoding utf8
$t = @($history.tables)
Write-Host "  ${Out}: $($people.Count) people, $(@($history).Count) nights, $($t.Count) tables ($(@($t | Where-Object { -not $_.bggId }).Count) without a game id), $($doc.games.Count) games"
