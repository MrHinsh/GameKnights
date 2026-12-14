# This week from the "Sign Up Here" tab. Dot-source it; it reads nothing and calls nothing itself.
#
# The tab has three blocks side by side (columns c2..c3 and c6..c7 of a 16-column CSV):
#   Host NN: <name> / Game 1..3: <game> / Comments: / <comment>
#   Attendee NN: <name> / 1st..3rd Choice: <game> / Comments: / <other games they'd play, comma separated>
#   Reserves List / Reserve N: <name>

# The night the "Sign Up Here" tab is for: the next meeting day, today included (as Build-ClubData.ps1 takes it).
function Get-ClubNightDate([string]$MeetingDay, [datetime]$From = (Get-Date)) {
    $d = $From.Date
    while ($d.DayOfWeek.ToString() -ne $MeetingDay) { $d = $d.AddDays(1) }
    $d.ToString('yyyy-MM-dd')
}

# A past week's snapshot as its history night carries it: nominations ({ host, games }) and the ballots that have
# votes ({ voter, top, happy }). $Snapshot has .Sheet (the tab as read by Read-SignUpSheet, parsed as this week is)
# or .Json (already in the file's shape, BGG ids). Returns Nominations, Ballots and Skipped (entries left out).
function ConvertTo-PastWeek($Snapshot, [scriptblock]$ResolveGame, [scriptblock]$Person = { param($n) $n.Trim() }, [scriptblock]$OnMatch) {
    if ($Snapshot.Sheet) {
        $week = ConvertTo-CurrentWeek $Snapshot.Sheet '' $ResolveGame -Person $Person -OnMatch $OnMatch
        $skipped = $week.Skipped.Count
        $skippedList = @($week.Skipped)
        $hosts = @($week.Current.hosts | ForEach-Object { [pscustomobject]@{ host = $_.name; games = @($_.games) } })
        $votes = @($week.Current.ballots | ForEach-Object { [pscustomobject]@{ voter = $_.voter; top = @($_.top); happy = @($_.happy) } })
    } else {
        $skipped = 0; $skippedList = @()
        $hosts = @($Snapshot.Json.nominations | ForEach-Object { [pscustomobject]@{ host = $(if ($_.host) { & $Person $_.host }); games = @($_.games | ForEach-Object { [int]$_ }) } })
        $votes = @($Snapshot.Json.ballots | ForEach-Object { [pscustomobject]@{ voter = $(if ($_.voter) { & $Person $_.voter }); top = @($_.top | ForEach-Object { [int]$_ }); happy = @($_.happy | ForEach-Object { [int]$_ }) } })
    }
    [pscustomobject]@{
        Nominations = @($hosts | Where-Object { $_.host -and $_.games.Count } | ForEach-Object { [ordered]@{ host = $_.host; games = @($_.games) } })
        Ballots = @($votes | Where-Object { $_.voter -and ($_.top.Count -or $_.happy.Count) } | ForEach-Object { [ordered]@{ voter = $_.voter; top = @($_.top); happy = @($_.happy) } })
        Skipped = $skipped
        SkippedList = $skippedList
    }
}

# A week's week.json ({ week, hosts[{name,games[],comment}], attendees[{name,reserve?,votes[3],comment}], tables })
# in the shape Read-SignUpSheet gives. A host's comment is free text and is dropped; an attendee's comment is the
# games they'd also play (comma separated), as on the sheet. A reserve with no votes stays a reserve.
function ConvertFrom-WeekJson($Week) {
    $hosts = [System.Collections.Generic.List[object]]::new()
    $attendees = [System.Collections.Generic.List[object]]::new()
    $reserves = [System.Collections.Generic.List[string]]::new()
    foreach ($h in @($Week.hosts)) {
        $name = "$($h.name)".Trim()
        if (-not $name) { continue }
        $games = [System.Collections.Generic.List[string]]::new()
        foreach ($g in @($h.games)) { $t = "$g".Trim(); if ($t) { $games.Add($t) } }
        $hosts.Add([pscustomobject]@{ Name = $name; Games = $games })
    }
    foreach ($a in @($Week.attendees)) {
        $name = "$($a.name)".Trim()
        if (-not $name) { continue }
        $choices = [System.Collections.Generic.List[string]]::new()
        foreach ($v in @($a.votes)) { $t = "$v".Trim(); if ($t) { $choices.Add($t) } }
        $comment = "$($a.comment)".Trim()
        if ($a.PSObject.Properties['reserve'] -and $a.reserve -and -not $choices.Count -and -not $comment) { $reserves.Add($name); continue }
        $attendees.Add([pscustomobject]@{ Name = $name; Choices = $choices; Comment = $comment })
    }
    [pscustomobject]@{ Hosts = $hosts; Attendees = $attendees; Reserves = $reserves }
}

# The game map (private/club-import/game-map.json): every game text typed in the sign-up sheet, matched once and kept.
#   { "games": { "<text as typed>": { "bggId": 123, "expansions": [456], "auto": true } } }
# An entry without "auto" was set by hand and always wins. "bggId": null with "unresolved": true is a text no match was
# found for (settle it by hand); "bggId": null without it is a deliberate "no game" ("Party Night!"). The map only grows:
# a run adds entries for new texts and never changes one already there. A recurring offering that is not on BGG ("Random
# Games", "Team games (...)") is a club game: { "bggId": null, "notOnBgg": true, "name": "<one name for all its spellings>",
# "minPlayers"?, "maxPlayers"?, "playingTimeMinutes"? }; "noGame": true marks sheet text that is no game ("Any Game").
function Read-GameMap([string]$Path) {
    $games = [ordered]@{}
    if ($Path -and (Test-Path $Path)) {
        $doc = Get-Content $Path -Raw | ConvertFrom-Json -AsHashtable
        foreach ($k in $doc.games.Keys) { $games[$k] = $doc.games[$k] }
    }
    $games
}

# The map entry for a text not yet in it. $Resolve: { param($name) bggId or $null } (the automatic match). A
# "base + expansion" text is the base's id with each matched expansion's id.
function New-GameMapEntry([string]$Text, [scriptblock]$Resolve) {
    $id = & $Resolve $Text
    $parts = @($Text -split '\s+\+\s+' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $expansions = @()
    if ($parts.Count -gt 1) {
        if (-not $id) { $id = & $Resolve $parts[0] }
        $expansions = @($parts | Select-Object -Skip 1 | ForEach-Object { & $Resolve $_ } | Where-Object { $_ -and $_ -ne $id } | ForEach-Object { [int]$_ } | Select-Object -Unique)
    }
    if ($id) { [ordered]@{ bggId = [int]$id; expansions = $expansions; auto = $true } }
    else { [ordered]@{ bggId = $null; expansions = @(); unresolved = $true } }
}

# Writes the map with the entries added this run after the ones it had, each kept as it was.
function Save-GameMap($Games, [string]$Path) {
    [ordered]@{ games = $Games } | ConvertTo-Json -Depth 6 | Set-Content $Path -Encoding utf8
}

# How full a sign-up snapshot is: sign-ups (attendees named) and ballots (sign-ups with any vote).
function Measure-SignUpSheet($Sheet) {
    [pscustomobject]@{
        SignUps = @($Sheet.Attendees).Count
        Ballots = @($Sheet.Attendees | Where-Object { $_.Choices.Count -or $_.Comment }).Count
    }
}

# The key two game names are the same game by: case, accents, punctuation, spacing and a leading "The" ignored
# ("Import/Export" = "Import / Export", "Décorum" = "decorum", "Isle of Cats" = "The Isle of Cats").
function Get-GameMatchKey([string]$s) {
    $d = "$s".Normalize([Text.NormalizationForm]::FormD) -replace '\p{Mn}', ''
    ($d.ToLowerInvariant() -replace '&', ' and ' -replace '^\s*the\s+', '' -replace '[^\p{L}\p{N}]', '')
}

function Get-SignUpKey([string]$s) { ($s -replace '[^\p{L}\p{N} ]', ' ' -replace '\s+', ' ').Trim().ToLowerInvariant() }

# The sheet as written: names and game names, no ids.
function Read-SignUpSheet([object[]]$Rows) {
    $hosts = [System.Collections.Generic.List[object]]::new()
    $attendees = [System.Collections.Generic.List[object]]::new()
    $reserves = [System.Collections.Generic.List[string]]::new()
    $h = $null; $a = $null; $hComment = $false; $aComment = $false
    foreach ($r in $Rows) {
        $l = "$($r.c2)".Trim(); $lv = "$($r.c3)".Trim()
        if ($l -match '^Host \d+') { $h = $null; if ($lv) { $h = [pscustomobject]@{ Name = $lv; Games = [System.Collections.Generic.List[string]]::new() }; $hosts.Add($h) } }
        elseif ($h -and $l -match '^Game \d' -and $lv) { $h.Games.Add($lv) }
        $hComment = $l -match '^Comments'

        $m = "$($r.c6)".Trim(); $mv = "$($r.c7)".Trim()
        if ($aComment -and $a -and $m -and $m -notmatch '^(Attendee|Reserve)') { $a.Comment = $m }
        $aComment = $false
        if ($m -match '^Attendee \d+') { $a = $null; if ($mv) { $a = [pscustomobject]@{ Name = $mv; Choices = [System.Collections.Generic.List[string]]::new(); Comment = '' }; $attendees.Add($a) } }
        elseif ($m -match '^Reserve \d+') { $a = $null; if ($mv) { $reserves.Add($mv) } }
        elseif ($a -and $m -match '^\d(st|nd|rd) Choice' -and $mv) { $a.Choices.Add($mv) }
        elseif ($m -match '^Comments') { $aComment = $true }
    }
    [pscustomobject]@{ Hosts = $hosts; Attendees = $attendees; Reserves = $reserves }
}

# The contract's `current`, plus what could not be placed. $ResolveGame: { param($name) bggId or $null }.
# $Person: { param($name) the person's name as the file uses it }.
# $OnMatch (optional): { param($text, $bggId) } for each vote matched to a game offered, so the caller can keep the match.
function ConvertTo-CurrentWeek($Sheet, [string]$Organiser, [scriptblock]$ResolveGame, [scriptblock]$Person = { param($n) $n.Trim() }, [scriptblock]$OnMatch) {
    $skipped = [System.Collections.Generic.List[string]]::new()
    $offered = [ordered]@{}   # key of the name as hosted -> bggId
    $hosts = foreach ($h in $Sheet.Hosts) {
        $ids = foreach ($g in $h.Games) {
            $id = & $ResolveGame $g
            if ($id) { $offered[(Get-SignUpKey $g)] = [int]$id; [int]$id } else { $skipped.Add("host $($h.Name): game '$g' has no BGG id") }
        }
        [ordered]@{ name = (& $Person $h.Name); games = @($ids | Select-Object -Unique) }
    }
    $offeredIds = @($offered.Values | Select-Object -Unique)
    # A vote names a game in its own words: the hosted name, a shorter or longer form of it, or another id for it.
    function Find-Offered([string]$Name, [bool]$Loose) {
        $k = Get-SignUpKey $Name
        if (-not $k) { return $null }
        if ($offered.Contains($k)) { return $offered[$k] }
        $hits = @($offered.Keys | Where-Object { $_.StartsWith("$k ") -or $k.StartsWith("$_ ") -or ($Loose -and " $_ " -like "* $k *") } | ForEach-Object { $offered[$_] } | Select-Object -Unique)
        if ($hits.Count -eq 1) { return $hits[0] }
        $id = & $ResolveGame $Name
        if ($id -and [int]$id -in $offeredIds) { return [int]$id }
        $null
    }
    $ballots = foreach ($a in $Sheet.Attendees) {
        $top = [System.Collections.Generic.List[int]]::new()
        foreach ($c in $a.Choices) {
            $id = Find-Offered $c $false
            if ($id) { if ($OnMatch) { & $OnMatch $c $id }; if ($id -notin $top) { $top.Add($id) } } else { $skipped.Add("ballot $($a.Name): choice '$c' matches no game offered this week") }
        }
        $happy = [System.Collections.Generic.List[int]]::new()
        foreach ($c in ($a.Comment -split ',') | ForEach-Object { $_.Trim() } | Where-Object { $_ }) {
            $id = Find-Offered $c $true
            if ($id) { if ($id -notin $top -and $id -notin $happy) { $happy.Add($id) } } else { $skipped.Add("ballot $($a.Name): comment '$c' matches no game offered this week") }
        }
        [ordered]@{ voter = (& $Person $a.Name); top = @($top); happy = @($happy) }
    }
    $hostNames = @($hosts | ForEach-Object { $_.name })
    $voters = @($ballots | ForEach-Object { $_.voter })
    $notSignedUp = @($hostNames | Where-Object { $_ -notin $voters })
    [pscustomobject]@{
        Current = [ordered]@{ organiser = (& $Person $Organiser); hosts = @($hosts); ballots = @($ballots) }
        # The contract has no place for these: listed, not imported.
        Reserves = @($Sheet.Reserves | ForEach-Object { & $Person $_ })
        HostsWithoutSignUp = $notSignedUp
        Skipped = @($skipped)
    }
}
