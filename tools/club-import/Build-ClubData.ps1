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
    [string]$GameIds = (Join-Path $PSScriptRoot '../../private/club-import/game-ids.json'),
    [string]$Sources = (Join-Path $PSScriptRoot '../../private/club-import/sources.json'),
    [string]$RawDir = (Join-Path $PSScriptRoot '../../private/club-import/raw'),
    # Weekly sign-up snapshots (Save-WeeklySignUp.ps1): each past night's nominations and ballots.
    [string]$WeeklyDir = (Join-Path $PSScriptRoot '../../private/club-import/weekly'),
    # What the past weeks left out (votes matching no game offered, games with no BGG id), with real names.
    [string]$UnmatchedOut = (Join-Path $PSScriptRoot '../../private/club-import/weekly-unmatched.json'),
    # Every game text typed in the sign-up sheet, matched once and kept (ClubSignUp.ps1, Read-GameMap). Only grows.
    [string]$GameMap = (Join-Path $PSScriptRoot '../../private/club-import/game-map.json'),
    [string]$BackupDir = (Join-Path $PSScriptRoot '../../private/backups/club-import')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubSignUp.ps1')
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outFull = [IO.Path]::GetFullPath($Out)
if (-not $Anonymise -and -not $outFull.StartsWith((Join-Path $repo 'private'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Without -Anonymise the file names real people: write it under private/.'
}
if ($Anonymise -and -not $CurrentFrom) { throw '-Anonymise needs -CurrentFrom: the scenario that holds this week, already anonymised.' }

$src = Get-Content $Sources -Raw | ConvertFrom-Json
# Names the club wrote whose BGG id is fixed by hand ("name": id, or null for none), so a later BGG search
# can't change a game the file already has.
$pins = @{}
if ($GameIds -and (Test-Path $GameIds)) { (Get-Content $GameIds -Raw | ConvertFrom-Json -AsHashtable).GetEnumerator() | ForEach-Object { $pins[$_.Key] = $_.Value } }
$sheetGames = Read-GameMap $GameMap
$gameMapBefore = $sheetGames.Count
if (-not $Organiser -and $src.signUp.PSObject.Properties['organiser']) { $Organiser = $src.signUp.organiser }
if (-not $CurrentDate -and -not $Anonymise) {
    # This week's night: the next meeting day, today included.
    $CurrentDate = Get-ClubNightDate $src.club.meetingDay
}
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

# Names already known locally, so a spelling of a known game isn't searched on BGG: the BGG cache's names (searched and
# primary) by key. Returns @{ id; exact } (exact: the whole text's key matched), or $null.
# A name the cache matched by a loose search (it has candidates) counts only if the game's name is the text's
# (Get-GameMatchKey, subtitle allowed): an older run took the first hit, which was often another game.
function Test-CachedMatch([string]$Name, $Cache) {
    if (-not $Cache.candidates -or -not $Cache.candidates.ContainsKey($Name)) { return $true }
    $g = $Cache.games["$($Cache.ids[$Name])"]
    if (-not $g -or -not $g.name) { return $false }
    $want = Get-GameMatchKey ((($Name -split '\s+\+\s+')[0]) -replace '\(.*?\)', '')
    (Get-GameMatchKey $g.name) -eq $want -or (Get-GameMatchKey (($g.name -split ':')[0])) -eq $want
}
$localIds = @{}
if ($BggCache -and (Test-Path $BggCache)) {
    $cached = Get-Content $BggCache -Raw | ConvertFrom-Json -AsHashtable
    foreach ($g in $cached.games.Values) { if ($g.name) { $localIds[(Get-Key $g.name)] = [int]$g.bggId } }
    foreach ($n in $cached.ids.Keys) { if ($cached.ids[$n] -and (Test-CachedMatch $n $cached)) { $localIds[(Get-Key $n)] = [int]$cached.ids[$n] } }
}
foreach ($y in $clubIds.Keys) { foreach ($k in $clubIds[$y].Keys) { if (-not $localIds.ContainsKey($k)) { $localIds[$k] = $clubIds[$y][$k] } } }
function Get-LocalId([string]$Game) {
    $k = Get-Key $Game
    if (-not $k) { return $null }
    if ($localIds.ContainsKey($k)) { return @{ id = $localIds[$k]; exact = $true } }
    $b = Get-Key (((($Game -split '\s+\+\s+|\s+w/\s+|\s+with\s+')[0]) -replace '\(.*?\)', ''))
    foreach ($c in @($b, ($b -replace '^the ', ''), ($b -replace '\s*(\d+(st|nd|rd|th) edition|edition|deluxe|big box|board ?game)$', ''))) {
        if ($c -and $localIds.ContainsKey($c)) { return @{ id = $localIds[$c]; exact = $false } }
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

# Past weeks' sign-ups: one snapshot per night before this week's, as the sheet's CSV (signup.csv) or already in the
# file's shape (signup.json: { nominations: [{ host, games }], ballots: [{ voter, top, happy }] }, BGG ids).
$snapshots = @()
if (-not $Anonymise -and $WeeklyDir -and (Test-Path $WeeklyDir)) {
    $snapshots = @(Get-ChildItem $WeeklyDir -Directory | Where-Object { $_.Name -match '^\d{4}-\d\d-\d\d$' -and (-not $CurrentDate -or $_.Name -lt $CurrentDate) } | Sort-Object Name | ForEach-Object {
        $csv = Join-Path $_.FullName 'signup.csv'; $json = Join-Path $_.FullName 'signup.json'; $wk = Join-Path $_.FullName 'week.json'
        if ((Test-Path $csv) -and (Test-Path $json)) { throw "The snapshot of $($_.Name) has both signup.csv and signup.json: one per week." }
        # week.json (the tab already read into hosts, attendees and votes) wins over the raw signup.csv beside it.
        if (Test-Path $wk) { [pscustomobject]@{ Date = $_.Name; Sheet = (ConvertFrom-WeekJson (Get-Content $wk -Raw | ConvertFrom-Json)); Json = $null } }
        elseif (Test-Path $csv) { [pscustomobject]@{ Date = $_.Name; Sheet = (Read-SignUpSheet @(Import-Csv $csv -Header (1..16 | ForEach-Object { "c$_" }))); Json = $null } }
        elseif (Test-Path $json) { [pscustomobject]@{ Date = $_.Name; Sheet = $null; Json = (Get-Content $json -Raw | ConvertFrom-Json) } }
    })
}

# Games: the club's ids, then BGG for the rest, and BGG details for all.
$unknown = @($tables | Where-Object { -not $pins.ContainsKey($_.Game) -and -not (Get-ClubId $_.Game ([int]$_.Date.Substring(0, 4))) } | ForEach-Object Game | Sort-Object -Unique)
$known = @($tables | ForEach-Object { Get-ClubId $_.Game ([int]$_.Date.Substring(0, 4)) } | Where-Object { $_ })
if ($current) { $known += @($current.hosts.games) }
if ($sheet) { $unknown = @($unknown) + @($currentNames | Where-Object { -not (Get-ClubId $_ ([int]$src.signUp.year)) }) | Sort-Object -Unique }
foreach ($snap in $snapshots | Where-Object Sheet) {
    # Only the hosts' games are searched on BGG: a vote is matched to a game offered that week by its name first,
    # so searching every free-typed vote (thousands over the weeks) would only slow the build.
    $names = @($snap.Sheet.Hosts | ForEach-Object Games)
    $unknown = @($unknown) + @($names | Where-Object { -not $sheetGames.Contains($_.Trim()) -and -not $pins.ContainsKey($_) -and -not (Get-ClubId $_ ([int]$snap.Date.Substring(0, 4))) }) | Sort-Object -Unique
}
# A text the game map already holds is never searched again (an unresolved one waits for a hand answer).
$unknown = @($unknown | Where-Object { -not $sheetGames.Contains("$_".Trim()) -and -not (Get-LocalId $_) })
$searched = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($u in $unknown) { [void]$searched.Add("$u".Trim()) }
# Loose matches an older rule took (another game, often): searched again under the strict rule, once (then in the map).
$refresh = @()
if ($cached -and $cached.candidates) {
    $refresh = @($cached.candidates.Keys | Where-Object { $cached.ids[$_] -and -not $sheetGames.Contains($_.Trim()) -and -not (Test-CachedMatch $_ $cached) })
}
foreach ($u in $refresh) { [void]$searched.Add("$u".Trim()) }
$bgg = & (Join-Path $PSScriptRoot 'Resolve-BggGames.ps1') -Names $unknown -Ids $known -Cache $BggCache -Refresh $refresh
if ($sheet -and ($sheet.Hosts.Count -or $sheet.Attendees.Count)) {
    $week = ConvertTo-CurrentWeek $sheet $Organiser -Person { param($n) Get-Person $n } -ResolveGame {
        param($g)
        if ($pins.ContainsKey($g)) { return $pins[$g] }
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
    # Counts only: the run never prints a person's name.
    if ($week.Reserves.Count) { Write-Host "  reserves, not imported (no place in the contract): $($week.Reserves.Count)" }
    if ($week.HostsWithoutSignUp.Count) { Write-Host "  hosts without a sign-up row: $($week.HostsWithoutSignUp.Count)" }
    foreach ($g in $week.Skipped | Group-Object { ($_ -split ' ', 2)[0] + $(if ($_ -match ': (\w+) ') { " $($Matches[1])" }) }) {
        Write-Host "  skipped: $($g.Count) $($g.Name) entries match no game offered or have no BGG id"
    }
}
# A game text from the sign-up sheet: the game map first; a text new to it is matched automatically (pins, the club's
# ids, the BGG cache) and added, matched or unresolved, so the next run reuses it and a wrong match is fixed once.
function Resolve-SheetGame([string]$Game, [int]$Year) {
    $t = $Game.Trim()
    if (-not $t) { return $null }
    if ($sheetGames.Contains($t)) { return $sheetGames[$t].bggId }
    if ($pins.ContainsKey($Game)) { return $pins[$Game] }
    # Sent to BGG this run but the search failed (no answer): leave it out of the map so the next run tries again.
    $cachedName = @($bgg.ids.Keys | Where-Object { $_ -eq $t }) | Select-Object -First 1
    if ($searched.Contains($t) -and -not $cachedName -and -not (Get-ClubId $t $Year) -and -not (Get-LocalId $t)) { return $null }
    $sheetGames[$t] = New-GameMapEntry $t {
        param($n)
        $id = Get-ClubId $n $Year
        if (-not $id) {
            $hit = @($bgg.ids.Keys | Where-Object { $_ -eq $n -and $bgg.ids[$_] }) | Select-Object -First 1
            if ($hit -and (Test-CachedMatch $hit $bgg)) { $id = [int]$bgg.ids[$hit] }
        }
        if (-not $id) { $l = Get-LocalId $n; if ($l) { $id = $l.id; if (-not $l.exact) { $script:loose = $true } } }
        $id
    } { param($i) if ($i -and $bgg.games.ContainsKey("$i")) { $bgg.games["$i"].name } }
    # A match by a shortened or partial name: Martin confirms it once.
    if ($script:loose -and $sheetGames[$t].bggId) { $sheetGames[$t].check = $true }
    $script:loose = $false
    # What BGG's loose search offered, for Martin to pick from (a later answer by hand replaces the entry).
    $cand = if ($bgg.candidates) { @($bgg.candidates.Keys | Where-Object { $_ -eq $t } | ForEach-Object { , $bgg.candidates[$_] } | Select-Object -First 1) }
    if ($cand -and ($sheetGames[$t].unresolved -or $sheetGames[$t].check)) { $sheetGames[$t].candidates = @($cand[0]) }
    $sheetGames[$t].bggId
}
$keepMatch = { param($text, $id) $t = "$text".Trim(); if ($t -and -not $sheetGames.Contains($t)) { $sheetGames[$t] = [ordered]@{ bggId = [int]$id; expansions = @(); auto = $true } } }
function Get-GameId([string]$Game, [string]$Date) {
    if ($pins.ContainsKey($Game)) { return $pins[$Game] }
    $t = $Game.Trim()
    # A hand answer in the game map wins; then the club's own id for that year; then the map (matching new texts).
    if ($sheetGames.Contains($t) -and -not $sheetGames[$t].auto) { return $sheetGames[$t].bggId }
    $id = Get-ClubId $Game ([int]$Date.Substring(0, 4))
    if ($id) { return $id }
    Resolve-SheetGame $Game ([int]$Date.Substring(0, 4))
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

# Each past night's nominations and ballots from its snapshot, parsed as this week is; people after history's, so
# the members keep their order.
if ($snapshots) {
    $byDate = @{}
    foreach ($n in $history) { $byDate[$n.date] = $n }
    $pastNoms = 0; $pastBallots = 0; $pastSkipped = 0
    $unmatched = [System.Collections.Generic.List[string]]::new()
    foreach ($snap in $snapshots) {
        $year = [int]$snap.Date.Substring(0, 4)
        $week = ConvertTo-PastWeek $snap -Person { param($n) Get-Person $n } -OnMatch $keepMatch -ResolveGame { param($g) Resolve-SheetGame $g $year }
        $pastSkipped += $week.Skipped
        foreach ($s in $week.SkippedList) { $unmatched.Add("$($snap.Date) $s") }
        $noms = $week.Nominations; $ballots = $week.Ballots
        if (-not $noms.Count -and -not $ballots.Count) { continue }
        $n = $byDate[$snap.Date]
        if (-not $n) {
            $n = [ordered]@{ date = $snap.Date; attendees = $null; cancelled = $null; tables = @() }
            $history = @(@($history) + $n | Sort-Object { $_.date })
            $byDate[$snap.Date] = $n
        }
        $n.nominations = $noms
        $n.ballots = $ballots
        $known += @($noms.games) + @($ballots.top) + @($ballots.happy)
        $pastNoms += @($noms.games).Count; $pastBallots += $ballots.Count
        Write-Host "  past week $($snap.Date): $(@($noms.games).Count) nominations by $($noms.Count) hosts, $($ballots.Count) ballots"
    }
    if ($pastSkipped) {
        Write-Host "  past weeks: $pastSkipped entries match no game offered or have no BGG id (listed, with real names, in $(Split-Path $UnmatchedOut -Leaf))"
        foreach ($g in $unmatched | Group-Object { if ($_ -match '^\S+ (\w+) .*?: (\w+) ') { "$($Matches[1]) $($Matches[2])" } }) { Write-Host "    $($g.Count) $($g.Name)" }
    }
    # Every entry left out, so none is dropped silently. It names real people: private/ only.
    if ($UnmatchedOut) { @($unmatched) | ConvertTo-Json | Set-Content $UnmatchedOut -Encoding utf8 }
    Write-Host "  past weeks in all: $pastNoms nominations, $pastBallots ballots"
    $missing = @($known | Where-Object { $_ -and -not $bgg.games.ContainsKey("$_") } | Sort-Object -Unique)
    if ($missing) { $more = & (Join-Path $PSScriptRoot 'Resolve-BggGames.ps1') -Names @() -Ids $missing -Cache $BggCache; foreach ($k in $more.games.Keys) { $bgg.games[$k] = $more.games[$k] } }
}

$usedIds = @($history.tables.bggId) + @($known) | Where-Object { $_ } | Sort-Object -Unique
$club = [ordered]@{}
$src.club.PSObject.Properties | ForEach-Object { $club[$_.Name] = $_.Value }
if ($Anonymise) { $club.name = 'Test Club'; $club.venue = 'Test Venue' }
$doc = [ordered]@{ club = $club }
# The club's weekly series and one-off nights, from sources.json (the sheets don't hold them).
foreach ($part in 'series', 'oneOffs') {
    if (-not $src.PSObject.Properties[$part]) { continue }
    $doc[$part] = @($src.$part | ForEach-Object {
        $o = [ordered]@{}
        $_.PSObject.Properties | ForEach-Object { $o[$_.Name] = $_.Value }
        if ($Anonymise -and $o.Contains('venue')) { $o.venue = 'Test Venue' }
        $o
    })
}
$doc.members = @($people.Values)
$doc.games = @($usedIds | ForEach-Object { $bgg.games["$_"] } | Where-Object { $_ })
$doc.history = @($history)
if ($current) { $doc.current = $current }

# Each member's BGG username, from the "Members' BGG Lists" tab (raw/bgg-lists.csv): real-names files only.
$listsFile = Join-Path $RawDir 'bgg-lists.csv'
if (-not $Anonymise -and (Test-Path $listsFile)) {
    $usernames = [ordered]@{}
    $notMember = 0; $notUser = 0; $shared = 0
    foreach ($r in Read-Raw 'bgg-lists.csv' 3 | Select-Object -Skip 3) {
        $who = "$($r.c1)".Trim(); $link = "$($r.c2)".Trim()
        if (-not $who -or -not $link) { continue }
        $user = Get-BggUsernameFromLink $link
        if (-not $user) { $notUser++; continue }
        # A list two people share ("A & B") goes to the first named, so the collection counts once.
        $first = (($who -split '&|\(')[0]).Trim()
        if ($first -ne $who) { $shared++ }
        $k = Get-Key $first
        if ($alias.ContainsKey($k)) { $k = $alias[$k] }
        if (-not $people.Contains($k)) {
            # A shorter or longer form of one member's name ("Sam" for "Sam B", "Sam Brown" for "Sam B"), when only one fits.
            $fits = @($people.Keys | Where-Object { $_.StartsWith("$k ") -or $k.StartsWith("$_ ") })
            if ($fits.Count -eq 1) { $k = $fits[0] } else { $notMember++; continue }
        }
        $usernames[$people[$k]] = $user
    }
    $doc.bggUsernames = $usernames
    Write-Host "  BGG usernames: $($usernames.Count) members ($notMember rows name nobody in the club, $notUser links are not a BGG user, $shared shared lists given to the first named)"
}
if ($GameMap -and $sheetGames.Count -ne $gameMapBefore) {
    . (Join-Path $PSScriptRoot 'ClubPeople.ps1')
    Backup-PrivateFile $GameMap $BackupDir
    Save-GameMap $sheetGames $GameMap
}
$gm = @($sheetGames.Values)
Write-Host "  game map: $($gm.Count) texts ($($sheetGames.Count - $gameMapBefore) new): $(@($gm | Where-Object { $_.bggId -and -not $_.auto }).Count) matched by hand, $(@($gm | Where-Object { $_.bggId -and $_.auto }).Count) automatically, $(@($gm | Where-Object { $_.unresolved }).Count) unresolved, $(@($gm | Where-Object { $_.notOnBgg }).Count) club games not on BGG, $(@($gm | Where-Object { -not $_.bggId -and -not $_.unresolved -and -not $_.notOnBgg }).Count) no game"
$doc | ConvertTo-Json -Depth 8 | Set-Content $Out -Encoding utf8
$t = @($history.tables)
Write-Host "  ${Out}: $($people.Count) people, $(@($history).Count) nights, $($t.Count) tables ($(@($t | Where-Object { -not $_.bggId }).Count) without a game id), $($doc.games.Count) games"
