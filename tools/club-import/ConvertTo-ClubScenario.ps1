#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Write the anonymised test scenario from the real-names club data file, through the permanent people map.
.DESCRIPTION
    Every real person becomes the made-up name the people map gives them (ClubPeople.ps1): the same person
    keeps the same name on every rebuild, and anyone new gets the next number. The map only ever grows.
    The scenario keeps every person the map holds, the games of the scenario it replaces (in their order,
    with any new ones after), and takes the club, series, one-offs, history and this week from the real
    file, with the club named "Test Club" at "Test Venue". It never carries BGG usernames.

    With no map yet, -SeedFrom pairs the real file's people with an existing scenario's made-up names by
    their place in history and this week (both must come from the same sheets), so today's names hold.

    Fails, writing nothing, if a real name would reach the scenario. Prints counts, never names.
.EXAMPLE
    ./ConvertTo-ClubScenario.ps1 -Real ../../private/ssbg-import-current.json -Scenario ../../tests/assets/senario-democracy-01.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Real,
    [Parameter(Mandatory)][string]$Scenario,
    [string]$Map = (Join-Path $PSScriptRoot '../../private/club-import/people-map.json'),
    [string]$SeedFrom,
    [string]$BackupDir = (Join-Path $PSScriptRoot '../../private/backups/club-import')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')

$r = Get-Content $Real -Raw | ConvertFrom-Json
$previous = if (Test-Path $Scenario) { Get-Content $Scenario -Raw | ConvertFrom-Json }
$people = Read-PeopleMap $Map
$mapBefore = if ($people.Count) { ConvertTo-PeopleMapJson $people } else { '' }

if (-not $people.Count -and $SeedFrom) {
    # Seed: pair real names with the scenario's made-up names by place, then number them as the scenario does.
    $s = Get-Content $SeedFrom -Raw | ConvertFrom-Json
    $pairs = @{}
    function Add-Pair([string]$RealName, [string]$Made, [string]$Where) {
        if (-not $RealName -and -not $Made) { return }
        if (-not $RealName -or -not $Made) { throw "The scenario and the real file don't line up ($Where)." }
        $k = Get-ClubNameKey $RealName
        if ($pairs.ContainsKey($k) -and $pairs[$k].Made -ne $Made) { throw "The scenario and the real file don't line up: one person has two names ($Where)." }
        $pairs[$k] = [pscustomobject]@{ Real = $RealName.Trim(); Made = $Made }
    }
    if (@($r.history).Count -ne @($s.history).Count) { throw "The scenario and the real file don't line up: different number of nights." }
    for ($i = 0; $i -lt @($r.history).Count; $i++) {
        $a = $r.history[$i]; $b = $s.history[$i]
        if ($a.date -ne $b.date -or @($a.tables).Count -ne @($b.tables).Count) { throw "The scenario and the real file don't line up on $($a.date)." }
        for ($j = 0; $j -lt @($a.tables).Count; $j++) {
            $ta = $a.tables[$j]; $tb = $b.tables[$j]
            if (@($ta.players).Count -ne @($tb.players).Count) { throw "The scenario and the real file don't line up on $($a.date), table $($j + 1)." }
            Add-Pair $ta.host $tb.host "$($a.date) table $($j + 1)"
            for ($p = 0; $p -lt @($ta.players).Count; $p++) { Add-Pair $ta.players[$p] $tb.players[$p] "$($a.date) table $($j + 1)" }
        }
    }
    if ($r.current -and $s.current) {
        Add-Pair $r.current.organiser $s.current.organiser 'organiser'
        if (@($r.current.hosts).Count -ne @($s.current.hosts).Count -or @($r.current.ballots).Count -ne @($s.current.ballots).Count) { throw "The scenario and the real file don't line up this week." }
        for ($i = 0; $i -lt @($r.current.hosts).Count; $i++) { Add-Pair $r.current.hosts[$i].name $s.current.hosts[$i].name "host $($i + 1)" }
        for ($i = 0; $i -lt @($r.current.ballots).Count; $i++) { Add-Pair $r.current.ballots[$i].voter $s.current.ballots[$i].voter "ballot $($i + 1)" }
    }
    $byMade = @{}
    foreach ($p in $pairs.Values) { $byMade[$p.Made] = $p }
    for ($i = 0; $i -lt @($s.members).Count; $i++) {
        $made = $s.members[$i]
        if ((Get-FakeName ($i + 1)) -ne $made) { throw "The scenario's members are not in Person NN order (member $($i + 1))." }
        $p = $byMade[$made]
        $people.Add([pscustomobject]@{ number = $i + 1; name = $made; real = $(if ($p) { $p.Real }); key = $(if ($p) { Get-ClubNameKey $p.Real }) })
    }
    $unknown = @($pairs.Values | Where-Object { $_.Made -notin $s.members })
    if ($unknown) { throw "$($unknown.Count) people in the scenario's history are not in its members." }
    Write-Host "  seeded the people map from $(Split-Path $SeedFrom -Leaf): $($people.Count) people, $(@($people | Where-Object { -not $_.real }).Count) with no real person in the file"
}

# Everyone the real file names gets their map entry (a new number if new).
$before = $people.Count
$names = @($r.members) + @($r.history.tables.host) + @($r.history.tables.players) +
    @($r.history | ForEach-Object { if ($_.PSObject.Properties['nominations']) { $_.nominations.host }; if ($_.PSObject.Properties['ballots']) { $_.ballots.voter } }) +
    @($r.current.organiser) + @($r.current.hosts.name) + @($r.current.ballots.voter) + @($r.current.registered)
foreach ($n in $names | Where-Object { $_ }) { [void](Get-PeopleMapEntry $people $n) }
$added = $people.Count - $before
$byKey = @{}
foreach ($p in $people | Where-Object key) { $byKey[$p.key] = $p.name }
function Get-Made([string]$Name) { if ($Name) { $byKey[(Get-ClubNameKey $Name)] } }

$club = [ordered]@{}
$r.club.PSObject.Properties | ForEach-Object { $club[$_.Name] = $_.Value }
$club.name = 'Test Club'; $club.venue = 'Test Venue'
$doc = [ordered]@{ club = $club }
foreach ($part in 'series', 'oneOffs') {
    if (-not $r.PSObject.Properties[$part]) { continue }
    $doc[$part] = @($r.$part | ForEach-Object {
        $o = [ordered]@{}
        $_.PSObject.Properties | ForEach-Object { $o[$_.Name] = $_.Value }
        if ($o.Contains('venue')) { $o.venue = 'Test Venue' }
        $o
    })
}
$doc.members = @($people | Sort-Object number | ForEach-Object name)
# Games: the previous scenario's, in their order, then any new ones the real file brings.
$have = @{}
$games = [System.Collections.Generic.List[object]]::new()
foreach ($g in @($previous.games) + @($r.games) | Where-Object { $_ }) {
    if (-not $have.ContainsKey("$($g.bggId)")) { $have["$($g.bggId)"] = $true; $games.Add($g) }
}
$doc.games = @($games)
$doc.history = @($r.history | ForEach-Object {
    $n = [ordered]@{}
    $_.PSObject.Properties | ForEach-Object { $n[$_.Name] = $_.Value }
    $n.tables = @($_.tables | ForEach-Object {
        [ordered]@{ game = $_.game; bggId = $_.bggId; host = (Get-Made $_.host); players = @($_.players | ForEach-Object { Get-Made $_ }) }
    })
    # A past night's nominations and ballots (from the weekly snapshots), when it has them.
    if ($_.PSObject.Properties['nominations']) { $n.nominations = @($_.nominations | ForEach-Object { [ordered]@{ host = (Get-Made $_.host); games = @($_.games) } }) }
    if ($_.PSObject.Properties['ballots']) { $n.ballots = @($_.ballots | ForEach-Object { [ordered]@{ voter = (Get-Made $_.voter); top = @($_.top); happy = @($_.happy) } }) }
    $n
})
if ($r.current) {
    $c = $r.current
    $current = [ordered]@{}
    if ($c.date) { $current.date = $c.date }
    $current.organiser = Get-Made $c.organiser
    $current.hosts = @($c.hosts | ForEach-Object { [ordered]@{ name = (Get-Made $_.name); games = @($_.games) } })
    $current.ballots = @($c.ballots | ForEach-Object { [ordered]@{ voter = (Get-Made $_.voter); top = @($_.top); happy = @($_.happy) } })
    if ($c.PSObject.Properties['registered']) { $current.registered = @($c.registered | ForEach-Object { Get-Made $_ }) }
    $doc.current = $current
}
$json = $doc | ConvertTo-Json -Depth 8

# No real name may reach the scenario: every person is a made-up name from the map, and no string in it is a
# real name (unless that name is also someone's made-up name).
$o = $json | ConvertFrom-Json
$madeNames = @{}
foreach ($p in $people) { $madeNames[$p.name] = $true }
$persons = @($o.members) + @($o.history.tables.host) + @($o.history.tables.players) +
    @($o.history | ForEach-Object { if ($_.PSObject.Properties['nominations']) { $_.nominations.host }; if ($_.PSObject.Properties['ballots']) { $_.ballots.voter } }) +@($o.current.organiser) + @($o.current.hosts.name) + @($o.current.ballots.voter)
if (@($persons | Where-Object { $_ -and -not $madeNames.ContainsKey($_) }).Count) { throw 'A person in the scenario has no made-up name.' }
$realNames = @{}
foreach ($p in $people | Where-Object real) { if (-not $madeNames.ContainsKey($p.real)) { $realNames[$p.real] = $true } }
$strings = [regex]::Matches($json, '"((?:[^"\\]|\\.)*)"') | ForEach-Object { $_.Groups[1].Value }
if (@($strings | Where-Object { $realNames.ContainsKey($_) }).Count) { throw 'A real name would reach the scenario; nothing written.' }
if ($o.PSObject.Properties['bggUsernames']) { throw 'The scenario would carry BGG usernames; nothing written.' }

$mapAfter = ConvertTo-PeopleMapJson $people
if ($mapAfter -ne $mapBefore) {
    Backup-PrivateFile $Map $BackupDir
    $mapAfter | Set-Content $Map -Encoding utf8
}
$json | Set-Content $Scenario -Encoding utf8
Write-Host "  ${Scenario}: $(@($doc.members).Count) people ($added new), $(@($doc.history).Count) nights, $(@($doc.games).Count) games$(if ($doc.Contains('current')) { ", this week $($doc.current.date)" })"
