# The people map and the anonymised scenario, with made-up data only. Run: Invoke-Pester tools/club-import/tests
BeforeAll {
    . (Join-Path $PSScriptRoot '../ClubPeople.ps1')
    $script:Convert = Join-Path $PSScriptRoot '../ConvertTo-ClubScenario.ps1'

    # A real-names file in the import's shape, with invented people.
    function New-RealFile([string[]]$Extra = @()) {
        [ordered]@{
            club = [ordered]@{ name = 'Invented Club'; venue = 'Invented Hall'; meetingDay = 'Monday'; start = '18:30'; close = '22:30'; timeZone = 'Europe/London'; tables = 4 }
            series = @([ordered]@{ name = 'Monday Night'; weekday = 'Monday'; start = '18:30'; close = '22:30'; venue = 'Invented Hall' })
            oneOffs = @([ordered]@{ name = 'Winter Day'; date = '2030-12-21'; start = '12:00'; close = '22:00'; venue = 'Invented Hall' })
            members = @('Quill Ambersmith', 'Rook Vantablack', 'Sorrel Pebbleworth') + $Extra
            games = @([ordered]@{ bggId = 11; name = 'Game Eleven' }, [ordered]@{ bggId = 22; name = 'Game Twenty-Two' })
            history = @([ordered]@{ date = '2030-01-07'; attendees = 3; cancelled = 0; tables = @(
                [ordered]@{ game = 'Game Eleven'; bggId = 11; host = 'Quill Ambersmith'; players = @('Quill Ambersmith', 'Rook Vantablack') }
                [ordered]@{ game = 'Mystery Night'; bggId = $null; host = $null; players = @('Sorrel Pebbleworth') }) })
            current = [ordered]@{ organiser = 'Rook Vantablack'; hosts = @([ordered]@{ name = 'Quill Ambersmith'; games = @(22) })
                ballots = @(@([ordered]@{ voter = 'Sorrel Pebbleworth'; top = @(22); happy = @() }) + @($Extra | ForEach-Object { [ordered]@{ voter = $_; top = @(); happy = @() } })); date = '2030-01-14' }
            bggUsernames = [ordered]@{ 'Quill Ambersmith' = 'quill_bgg' }
        } | ConvertTo-Json -Depth 8
    }
    function Invoke-Convert([string]$Real, [string]$Scenario, [string]$Map, [string]$SeedFrom) {
        $a = @{ Real = $Real; Scenario = $Scenario; Map = $Map; BackupDir = (Join-Path $TestDrive 'backups') }
        if ($SeedFrom) { $a.SeedFrom = $SeedFrom }
        & $script:Convert @a 6>$null
    }
}

Describe 'Made-up names' {
    It 'gives the same number the same name every time' {
        Get-FakeName 8 | Should -Be 'Hannah Hughes'
        Get-FakeName 51 | Should -Be 'Bella Norris'
        (1..300 | ForEach-Object { Get-FakeName $_ } | Sort-Object -Unique).Count | Should -Be 300
    }
}

Describe 'The people map' {
    It 'matches a person ignoring case, punctuation and spacing, and numbers someone new next' {
        $map = Read-PeopleMap (Join-Path $TestDrive 'none.json')
        $a = Get-PeopleMapEntry $map 'Quill Ambersmith'
        $again = Get-PeopleMapEntry $map '  quill   ambersmith.'
        $b = Get-PeopleMapEntry $map 'Rook Vantablack'
        $again.number | Should -Be $a.number
        $b.number | Should -Be ($a.number + 1)
        $b.name | Should -Be (Get-FakeName $b.number)
        $map.Count | Should -Be 2
    }

    It 'never reuses a number held by an entry with no real person' {
        $map = Read-PeopleMap (Join-Path $TestDrive 'none.json')
        $map.Add([pscustomobject]@{ number = 1; name = (Get-FakeName 1); real = $null; key = $null })
        (Get-PeopleMapEntry $map 'Quill Ambersmith').number | Should -Be 2
    }

    It 'refuses a map where two entries share a number' {
        $map = Read-PeopleMap (Join-Path $TestDrive 'none.json')
        $map.Add([pscustomobject]@{ number = 1; name = 'A'; real = 'X'; key = 'x' })
        $map.Add([pscustomobject]@{ number = 1; name = 'B'; real = 'Y'; key = 'y' })
        { ConvertTo-PeopleMapJson $map } | Should -Throw
    }
}

Describe 'The anonymised scenario' {
    BeforeEach {
        $real = Join-Path $TestDrive 'real.json'; $scenario = Join-Path $TestDrive 'scenario.json'; $map = Join-Path $TestDrive 'map.json'
        Remove-Item $scenario, $map -ErrorAction SilentlyContinue
        New-RealFile | Set-Content $real
    }

    It 'holds no real name and no BGG username, and keeps series and one-offs at the test venue' {
        Invoke-Convert $real $scenario $map
        $text = Get-Content $scenario -Raw
        foreach ($n in 'Quill Ambersmith', 'Rook Vantablack', 'Sorrel Pebbleworth', 'quill_bgg', 'Invented') { $text | Should -Not -Match $n }
        $s = $text | ConvertFrom-Json
        $s.club.name | Should -Be 'Test Club'
        $s.series[0].venue | Should -Be 'Test Venue'
        $s.oneOffs[0].name | Should -Be 'Winter Day'
        $s.members | Should -Be @((Get-FakeName 1), (Get-FakeName 2), (Get-FakeName 3))
        $s.current.organiser | Should -Be (Get-FakeName 2)
    }

    It 'rebuilds byte for byte when nothing in the real file changed' {
        Invoke-Convert $real $scenario $map
        $first = Get-Content $scenario -Raw; $mapFirst = Get-Content $map -Raw
        Invoke-Convert $real $scenario $map
        Get-Content $scenario -Raw | Should -BeExactly $first
        Get-Content $map -Raw | Should -BeExactly $mapFirst
    }

    It 'keeps everyone''s made-up name when someone new joins, and gives the newcomer the next number' {
        Invoke-Convert $real $scenario $map
        $before = (Get-Content $scenario -Raw | ConvertFrom-Json).members
        New-RealFile -Extra 'Tansy Newcombe' | Set-Content $real
        Invoke-Convert $real $scenario $map
        $after = (Get-Content $scenario -Raw | ConvertFrom-Json)
        $after.members[0..2] | Should -Be $before
        $after.members[3] | Should -Be (Get-FakeName 4)
        $after.current.ballots[-1].voter | Should -Be (Get-FakeName 4)
    }

    It 'keeps a person, and a game, the real file no longer has' {
        Invoke-Convert $real $scenario $map
        $s = Get-Content $scenario -Raw | ConvertFrom-Json
        $s.games += [pscustomobject]@{ bggId = 99; name = 'Old Game' }
        $s | ConvertTo-Json -Depth 8 | Set-Content $scenario
        $r = Get-Content $real -Raw | ConvertFrom-Json
        $r.members = @($r.members | Where-Object { $_ -ne 'Sorrel Pebbleworth' })
        $r.history[0].tables = @($r.history[0].tables[0]); $r.current.ballots = @()
        $r | ConvertTo-Json -Depth 8 | Set-Content $real
        Invoke-Convert $real $scenario $map
        $s = Get-Content $scenario -Raw | ConvertFrom-Json
        $s.members.Count | Should -Be 3
        $s.games.bggId | Should -Contain 99
    }

    It 'seeds the map from an existing scenario so its names hold, an unpaired member included' {
        # An existing scenario whose people were numbered in another order, plus a member no table names.
        $s = (New-RealFile | ConvertFrom-Json)
        $s.PSObject.Properties.Remove('bggUsernames')
        $names = @{ 'Quill Ambersmith' = (Get-FakeName 3); 'Rook Vantablack' = (Get-FakeName 1); 'Sorrel Pebbleworth' = (Get-FakeName 4) }
        $s.club.name = 'Test Club'; $s.club.venue = 'Test Venue'; $s.series[0].venue = 'Test Venue'; $s.oneOffs[0].venue = 'Test Venue'
        $s.members = @((Get-FakeName 1), (Get-FakeName 2), (Get-FakeName 3), (Get-FakeName 4))
        foreach ($t in $s.history[0].tables) { if ($t.host) { $t.host = $names[$t.host] }; $t.players = @($t.players | ForEach-Object { $names[$_] }) }
        $s.current.organiser = $names[$s.current.organiser]
        $s.current.hosts[0].name = $names[$s.current.hosts[0].name]
        $s.current.ballots[0].voter = $names[$s.current.ballots[0].voter]
        $s.current = [ordered]@{ date = $s.current.date; organiser = $s.current.organiser; hosts = $s.current.hosts; ballots = $s.current.ballots }
        $s | ConvertTo-Json -Depth 8 | Set-Content $scenario
        $expected = Get-Content $scenario -Raw

        Invoke-Convert $real $scenario $map -SeedFrom $scenario
        Get-Content $scenario -Raw | Should -BeExactly $expected
        $m = (Get-Content $map -Raw | ConvertFrom-Json).people
        ($m | Where-Object number -eq 2).real | Should -BeNullOrEmpty
        ($m | Where-Object number -eq 3).key | Should -Be 'quill ambersmith'
    }
}

Describe 'BGG usernames from the BGG Lists tab' {
    It 'reads the username from a collection or profile link, and nothing from other links' {
        Get-BggUsernameFromLink 'boardgamegeek.com/collection/user/some_one' | Should -Be 'some_one'
        Get-BggUsernameFromLink 'https://boardgamegeek.com/collection/user/Two%20Words?own=1' | Should -Be 'Two Words'
        Get-BggUsernameFromLink 'https://boardgamegeek.com/profile/someone' | Should -Be 'someone'
        Get-BggUsernameFromLink 'boardgamegeek.com/geeklist/123/my-list' | Should -BeNullOrEmpty
        Get-BggUsernameFromLink 'https://example.com/?username=someone' | Should -BeNullOrEmpty
    }
}
