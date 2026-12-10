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
    [string]$Cache = (Join-Path $PSScriptRoot '../../private/club-import/bgg-cache.json')
)
$ErrorActionPreference = 'Stop'
if (-not $env:BGG_API_KEY) { throw 'Set $env:BGG_API_KEY to call the BGG XML API.' }
$headers = @{ Authorization = "Bearer $env:BGG_API_KEY" }

$store = if (Test-Path $Cache) { Get-Content $Cache -Raw | ConvertFrom-Json -AsHashtable } else { @{ ids = @{}; games = @{} } }

function Get-Xml([string]$Url) {
    for ($i = 0; $i -lt 6; $i++) {
        try {
            $r = Invoke-WebRequest $Url -Headers $headers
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
foreach ($name in $Names | Where-Object { $_ -and -not $store.ids[$_] } | Sort-Object -Unique) {
    $q = Get-SearchName $name
    $x = Get-Xml ('https://boardgamegeek.com/xmlapi2/search?type=boardgame&exact=1&query=' + [uri]::EscapeDataString($q))
    Start-Sleep -Milliseconds 1500
    $item = @($x.items.item) | Where-Object { $_.id } | Select-Object -First 1
    if (-not $item) {
        $x = Get-Xml ('https://boardgamegeek.com/xmlapi2/search?type=boardgame&query=' + [uri]::EscapeDataString($q))
        Start-Sleep -Milliseconds 1500
        $hits = @($x.items.item | Where-Object { $_.id })
        $item = $hits | Where-Object { $_.name.value -like "$q*" } | Sort-Object { [int]$_.id } | Select-Object -First 1
        if (-not $item) { $item = $hits | Select-Object -First 1 }
    }
    if ($item) { $store.ids[$name] = [int]$item.id; $Ids += [int]$item.id } else { Write-Warning "No BGG match for '$name'" }
}

$missing = @($Ids | Where-Object { $_ -and -not $store.games.ContainsKey("$_") } | Sort-Object -Unique)
for ($i = 0; $i -lt $missing.Count; $i += 20) {
    $batch = $missing[$i..([Math]::Min($i + 19, $missing.Count - 1))]
    $x = Get-Xml ('https://boardgamegeek.com/xmlapi2/thing?stats=1&id=' + ($batch -join ','))
    Start-Sleep -Seconds 2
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
