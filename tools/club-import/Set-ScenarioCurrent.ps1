#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Give an anonymised scenario this week's night, keeping its numbering.
.DESCRIPTION
    Reads `current` from a real-names club data file (Build-ClubData.ps1 without -Anonymise, with
    -CurrentDate), and writes it into the scenario under the scenario's own "Person NN" names. The two
    files' history must be built from the same sheets: the people are paired by their place in history
    (hosts and players, table by table), so the same person keeps the same number. Anyone new gets the
    next free number. Games the scenario lacks are copied from the real-names file. Fails, writing
    nothing, if the histories don't line up or any real name would be left in the scenario.
.EXAMPLE
    ./Set-ScenarioCurrent.ps1 -Real ../../private/club-import/club-data-with-current.json -Scenario ../../tests/assets/senario-democracy-01.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Real,
    [Parameter(Mandatory)][string]$Scenario
)
$ErrorActionPreference = 'Stop'
$r = Get-Content $Real -Raw | ConvertFrom-Json
$s = Get-Content $Scenario -Raw | ConvertFrom-Json
if (-not $r.current) { throw "$Real has no current week." }

# Pair the people by place in history.
$map = @{}
function Add-Pair([string]$Name, [string]$Placeholder) {
    if (-not $Name) { return }
    $k = $Name.ToLowerInvariant()
    if ($map.ContainsKey($k) -and $map[$k] -ne $Placeholder) { throw "History doesn't line up: '$Name' is both $($map[$k]) and $Placeholder." }
    $map[$k] = $Placeholder
}
if (@($r.history).Count -ne @($s.history).Count) { throw 'History doesn''t line up: different number of nights.' }
for ($i = 0; $i -lt @($r.history).Count; $i++) {
    $a = $r.history[$i]; $b = $s.history[$i]
    if ($a.date -ne $b.date -or @($a.tables).Count -ne @($b.tables).Count) { throw "History doesn't line up on $($a.date)." }
    for ($j = 0; $j -lt @($a.tables).Count; $j++) {
        $ta = $a.tables[$j]; $tb = $b.tables[$j]
        if ($ta.game -ne $tb.game -or @($ta.players).Count -ne @($tb.players).Count -or [bool]$ta.host -ne [bool]$tb.host) { throw "History doesn't line up on $($a.date), $($ta.game)." }
        Add-Pair $ta.host $tb.host
        for ($p = 0; $p -lt @($ta.players).Count; $p++) { Add-Pair $ta.players[$p] $tb.players[$p] }
    }
}
$members = [System.Collections.Generic.List[string]]::new([string[]]@($s.members))
$next = 1 + [int](@($members | ForEach-Object { if ($_ -match '^Person (\d+)$') { [int]$Matches[1] } }) | Measure-Object -Maximum).Maximum
$added = [System.Collections.Generic.List[string]]::new()
function Get-Placeholder([string]$Name) {
    $k = $Name.ToLowerInvariant()
    if (-not $map.ContainsKey($k)) {
        $map[$k] = 'Person {0:D2}' -f $script:next; $script:next++
        $members.Add($map[$k]); $added.Add($map[$k])
    }
    $map[$k]
}

$c = $r.current
$current = [ordered]@{}
if ($c.date) { $current.date = $c.date }
$current.organiser = Get-Placeholder $c.organiser
$current.hosts = @($c.hosts | ForEach-Object { [ordered]@{ name = (Get-Placeholder $_.name); games = @($_.games) } })
$current.ballots = @($c.ballots | ForEach-Object { [ordered]@{ voter = (Get-Placeholder $_.voter); top = @($_.top); happy = @($_.happy) } })

$have = @($s.games | ForEach-Object bggId)
$games = @($s.games) + @($r.games | Where-Object { $_.bggId -in @($current.hosts.games) -and $_.bggId -notin $have })

$doc = [ordered]@{}
$s.PSObject.Properties | ForEach-Object { $doc[$_.Name] = $_.Value }
$doc.members = @($members); $doc.games = $games; $doc.current = $current
$json = $doc | ConvertTo-Json -Depth 8

# No real name may reach the scenario: every person is a placeholder.
$o = $json | ConvertFrom-Json
$names = @($o.members) + @($o.history.tables.host) + @($o.history.tables.players) + @($o.current.organiser) + @($o.current.hosts.name) + @($o.current.ballots.voter)
$leaks = @($names | Where-Object { $_ -and $_ -notmatch '^Person \d+$' } | Sort-Object -Unique)
if ($leaks) { throw "$($leaks.Count) names in the scenario are not placeholders." }
$json | Set-Content $Scenario -Encoding utf8
Write-Host "  ${Scenario}: current $($current.date), $(@($current.hosts).Count) hosts, $(@($current.ballots).Count) sign-ups, $($added.Count) new people ($($added -join ', '))"
