#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Find BGG ids for game names and fetch BGG details for ids, keeping what it learns in a cache.
.DESCRIPTION
    Only asks BGG for what the cache lacks, so re-running is cheap. Needs $env:BGG_API_KEY.
    Names are searched without their "+ expansion" part; an exact match wins, else the first close one.
    Returns the cache: { ids: { name: bggId }, games: { bggId: details } }.
#>
[CmdletBinding()]
param(
    [string[]]$Names = @(),
    [int[]]$Ids = @(),
    # Names searched again although the cache has them (a match an older, looser rule made).
    [string[]]$Refresh = @(),
    [string]$Cache = (Join-Path $PSScriptRoot '../../private/club-import/bgg-cache.json')
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # no progress bar: a run with no console can stall on it
if (-not $env:BGG_API_KEY) { throw 'Set $env:BGG_API_KEY to call the BGG XML API.' }
$headers = @{ Authorization = "Bearer $env:BGG_API_KEY" }

$store = if (Test-Path $Cache) { Get-Content $Cache -Raw | ConvertFrom-Json -AsHashtable } else { @{ ids = @{}; games = @{} } }

. (Join-Path $PSScriptRoot 'ClubSignUp.ps1')

function Get-Xml([string]$Url) {
    for ($i = 0; $i -lt 6; $i++) {
        try {
            $r = Invoke-WebRequest $Url -Headers $headers -ConnectionTimeoutSeconds 30 -OperationTimeoutSeconds 60
            if ($r.StatusCode -eq 200 -and $r.Content -notmatch '<message>') { return [xml]$r.Content }
        }
        catch { Write-Verbose $_ }
        Start-Sleep -Seconds (3 * ($i + 1))
    }
    $null
}

function Get-SearchName([string]$Name) {
    $n = ($Name -split ' \+ | with | w/ ')[0]
    ($n -replace '\(.*?\)', '' -replace '[^\p{L}\p{N}:''&\- ]', ' ' -replace '\s+', ' ').Trim()
}

# A cached 0 is a search that failed: try it again.
$toSearch = @(@($Names | Where-Object { $_ -and -not $store.ids[$_] }) + @($Refresh | Where-Object { $_ }) | Sort-Object -Unique)
if ($toSearch.Count) { Write-Host "  BGG search: $($toSearch.Count) names" }
$done = 0
# One query answers every spelling that searches the same; a loose (non-exact) search keeps its first hits as candidates
# for a person to confirm: candidates: { name: [ { bggId, name, year } ] }.
if (-not $store.ContainsKey('candidates')) { $store.candidates = @{} }
$byQuery = @{}
foreach ($name in $toSearch) {
    if ((++$done % 25) -eq 0) { Write-Host "  BGG search: $done of $($toSearch.Count)"; $store | ConvertTo-Json -Depth 6 | Set-Content $Cache -Encoding utf8 }
    $q = Get-SearchName $name
    if ($byQuery.ContainsKey($q)) {
        $prev = $byQuery[$q]
        $store.ids[$name] = $(if ($prev.Id) { $prev.Id } else { 0 })
        if ($prev.Candidates) { $store.candidates[$name] = $prev.Candidates }
        continue
    }
    # One loose search (BGG limits the rate). Only a confident match is taken: a base game (else any hit) whose name is
    # the text's, ignoring case, accents, punctuation, a leading "The" and a ": subtitle" (oldest first). Otherwise
    # nothing is matched and the best three hits are kept as candidates for a person to choose from. A search
    # that failed (no answer) records nothing, so the next run tries again; one that found nothing records 0.
    $x = Get-Xml ('https://boardgamegeek.com/xmlapi2/search?type=boardgame&query=' + [uri]::EscapeDataString($q))
    Start-Sleep -Seconds 5   # faster than one call in 5 s and BGG answers 429 for minutes
    if (-not $x) { Write-Warning "BGG search failed for '$name': tried again next run"; continue }
    $hits = @($x.items.item | Where-Object { $_.id })
    $want = Get-GameMatchKey $q
    $same = @($hits | Where-Object { (Get-GameMatchKey $_.name.value) -eq $want -or (Get-GameMatchKey (($_.name.value -split ':')[0])) -eq $want } |
        Sort-Object { if ($_.type -eq 'boardgame') { 0 } else { 1 } }, { [int]$_.id })
    $item = $same | Select-Object -First 1
    $loose = $null
    if (-not $item) {
        $ranked = @($hits | Sort-Object { if ((Get-GameMatchKey $_.name.value).StartsWith($want)) { 0 } else { 1 } }, { if ($_.type -eq 'boardgame') { 0 } else { 1 } }, { [int]$_.id })
        $loose = @($ranked | Select-Object -First 3 | ForEach-Object { [ordered]@{ bggId = [int]$_.id; name = $_.name.value; year = $(if ($_.yearpublished) { [int]$_.yearpublished.value }) } })
        $store.candidates[$name] = $loose
    }
    $byQuery[$q] = @{ Id = $(if ($item) { [int]$item.id }); Candidates = $loose }
    if ($item) { $store.ids[$name] = [int]$item.id; $Ids += [int]$item.id } else { $store.ids[$name] = 0; Write-Warning "No confident BGG match for '$name'" }
}

$missing = @($Ids | Where-Object { $_ -and -not $store.games.ContainsKey("$_") } | Sort-Object -Unique)
for ($i = 0; $i -lt $missing.Count; $i += 20) {
    $batch = $missing[$i..([Math]::Min($i + 19, $missing.Count - 1))]
    $x = Get-Xml ('https://boardgamegeek.com/xmlapi2/thing?stats=1&id=' + ($batch -join ','))
    Start-Sleep -Seconds 5
    foreach ($t in @($x.items.item)) {
        $best = $t.poll | Where-Object name -EQ 'suggested_numplayers' | ForEach-Object { $_.results } |
            Sort-Object { [int](($_.result | Where-Object value -EQ 'Best').numvotes) } -Descending | Select-Object -First 1
        $bp = 0
        $hasBest = $best -and [int]::TryParse($best.numplayers, [ref]$bp)
        $store.games["$($t.id)"] = [ordered]@{
            bggId = [int]$t.id; name = (@($t.name) | Where-Object type -EQ 'primary').value; imageUrl = $t.image
            minPlayers = [int]$t.minplayers.value; maxPlayers = [int]$t.maxplayers.value; bestPlayers = $(if ($hasBest) { $bp } else { $null })
            playingTimeMinutes = [int]$t.playingtime.value
            weight = [math]::Round([decimal]$t.statistics.ratings.averageweight.value, 2)
            bggRating = [math]::Round([decimal]$t.statistics.ratings.average.value, 1)
        }
    }
}

New-Item -ItemType Directory -Force (Split-Path $Cache) | Out-Null
$store | ConvertTo-Json -Depth 6 | Set-Content $Cache -Encoding utf8
$store
