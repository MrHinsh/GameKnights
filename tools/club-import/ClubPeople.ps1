# People in the club data: name keys, made-up names and the permanent people map. Dot-source it; it reads
# and writes nothing itself.
#
# The people map (private/club-import/people-map.json) pairs each real person with a fixed "Person NN" number
# and the made-up name that number gives. It only ever grows: a person keeps their number and made-up name on
# every rebuild, and someone new gets the next number. Entries whose real person is unknown ("real": null)
# hold their number so nobody else takes it.
#   { "people": [ { "number": 8, "name": "<made-up name>", "real": "<real name>", "key": "<name key>" } ] }

# The key a name is matched by: case, punctuation and spacing ignored (as Build-ClubData.ps1 matches people).
function Get-ClubNameKey([string]$Name) { ($Name -replace '[^\p{L}\p{N} ]', '' -replace '\s+', ' ').Trim().ToLowerInvariant() }

$script:FakeFirst = 'Alex','Bella','Callum','Daisy','Ethan','Freya','George','Hannah','Isaac','Jasmine','Kieran','Lily',
    'Mason','Nina','Oscar','Poppy','Quinn','Rosie','Samuel','Tara','Umar','Violet','William','Yasmin',
    'Zach','Amber','Ben','Chloe','Dylan','Eve','Finn','Grace','Harvey','Isla','Jack','Katie','Leo',
    'Maya','Noah','Olivia','Priya','Rory','Sophie','Theo','Una','Vince','Willow','Xander','Zara'
$script:FakeLast = 'Archer','Baker','Carter','Dawson','Ellis','Fletcher','Grant','Hughes','Irving','Jennings',
    'Kemp','Lawson','Marsh','Norris','Owens','Palmer','Reid','Shaw','Turner','Vaughan','Walsh','Young'

# Person NN's made-up name: the same number always gives the same name.
function Get-FakeName([int]$Number) {
    $i = $Number - 1
    '{0} {1}' -f $script:FakeFirst[$i % $script:FakeFirst.Count], $script:FakeLast[([math]::Floor($i / $script:FakeFirst.Count) * 7 + $i) % $script:FakeLast.Count]
}

function Read-PeopleMap([string]$Path) {
    $list = [System.Collections.Generic.List[object]]::new()
    if ($Path -and (Test-Path $Path)) {
        foreach ($p in (Get-Content $Path -Raw | ConvertFrom-Json).people) {
            $list.Add([pscustomobject]@{ number = [int]$p.number; name = [string]$p.name; real = $p.real; key = $p.key })
        }
    }
    , $list
}

# The map entry for a real name, adding the next number when the person is new. Returns the entry.
function Get-PeopleMapEntry($Map, [string]$RealName) {
    $key = Get-ClubNameKey $RealName
    $hit = $Map | Where-Object { $_.key -eq $key } | Select-Object -First 1
    if ($hit) { return $hit }
    $next = 1 + [int](@($Map | ForEach-Object number) + 0 | Measure-Object -Maximum).Maximum
    $entry = [pscustomobject]@{ number = $next; name = (Get-FakeName $next); real = $RealName.Trim(); key = $key }
    $Map.Add($entry)
    $entry
}

# The map as written: by number. Fails if two entries share a number, a name or a key.
function ConvertTo-PeopleMapJson($Map) {
    foreach ($field in 'number', 'name') {
        $dup = @($Map | Group-Object $field | Where-Object Count -gt 1)
        if ($dup) { throw "The people map has two entries with the same $field." }
    }
    if (@($Map | Where-Object key | Group-Object key | Where-Object Count -gt 1)) { throw 'The people map has two entries for one person.' }
    [ordered]@{ people = @($Map | Sort-Object number | ForEach-Object { [ordered]@{ number = $_.number; name = $_.name; real = $_.real; key = $_.key } }) } |
        ConvertTo-Json -Depth 4
}

# The username in a BoardGameGeek collection or profile link; null for anything else (a geeklist, another site).
function Get-BggUsernameFromLink([string]$Link) {
    if ($Link -notmatch 'boardgamegeek\.com/(?:collection/user|user|profile)/([^/?#\s]+)') { return $null }
    $u = [uri]::UnescapeDataString($Matches[1]).Trim()
    if ($u -and $u -match '^[\p{L}\p{N}_. -]{1,50}$') { $u } else { $null }
}

# Keep a dated copy of a private file before a tool changes it.
function Backup-PrivateFile([string]$Path, [string]$BackupDir) {
    if (-not (Test-Path $Path)) { return }
    New-Item -ItemType Directory -Force $BackupDir | Out-Null
    $leaf = Split-Path $Path -Leaf
    $copy = Join-Path $BackupDir ('{0}.{1}{2}' -f [IO.Path]::GetFileNameWithoutExtension($leaf), (Get-Date -Format 'yyyyMMdd-HHmmss-fff'), [IO.Path]::GetExtension($leaf))
    Copy-Item $Path $copy
}
