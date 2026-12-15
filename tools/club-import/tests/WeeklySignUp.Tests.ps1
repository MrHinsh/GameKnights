# The weekly sign-up snapshots and how a past week becomes its history night, with made-up data only.
# Run: Invoke-Pester tools/club-import/tests
BeforeAll {
    . (Join-Path $PSScriptRoot '../ClubSignUp.ps1')
    $script:Save = Join-Path $PSScriptRoot '../Save-WeeklySignUp.ps1'
    $script:Convert = Join-Path $PSScriptRoot '../ConvertTo-ClubScenario.ps1'

    # A "Sign Up Here" tab as the gviz export writes it (16 columns), with invented people and games.
    function New-SignUpCsv([string]$Path, [int]$Attendees = 2, [int]$Voters = 1) {
        $rows = [System.Collections.Generic.List[string]]::new()
        function Row([string]$c2 = '', [string]$c3 = '', [string]$c6 = '', [string]$c7 = '') {
            $cells = @('', $c2, $c3, '', '', $c6, $c7) + @('') * 9
            $rows.Add((($cells | ForEach-Object { '"' + $_ + '"' }) -join ','))
        }
        Row 'Host 01: ' 'Quill Ambersmith' 'Attendee 01: ' 'Quill Ambersmith'
        Row 'Game 1: ' 'Game Eleven' '1st Choice: ' 'Game Eleven'
        Row 'Game 2: ' 'Game Twenty-Two' '2nd Choice: ' ''
        for ($i = 2; $i -le $Attendees; $i++) {
            Row '' '' ('Attendee {0:D2}: ' -f $i) "Invented Person $i"
            Row '' '' '1st Choice: ' $(if ($i -le $Voters) { 'Game Twenty-Two' } else { '' })
        }
        $rows | Set-Content $Path
    }
    $script:Monday = [datetime]'2030-01-14'   # a Monday
}

Describe 'One snapshot per week' {
    BeforeEach {
        $sources = Join-Path $TestDrive 'sources.json'
        [ordered]@{ club = [ordered]@{ meetingDay = 'Monday' }; signUp = [ordered]@{ sheetId = 'none'; tabs = [ordered]@{ signUp = 'Sign Up Here' } } } | ConvertTo-Json -Depth 4 | Set-Content $sources
        $weekly = Join-Path $TestDrive 'weekly'; $backups = Join-Path $TestDrive 'backups'
        Remove-Item $weekly, $backups -Recurse -ErrorAction SilentlyContinue
        $csv = Join-Path $TestDrive 'sheet.csv'
        function Invoke-Save([datetime]$Today, [hashtable]$More = @{}) {
            & $script:Save -Sources $sources -WeeklyDir $weekly -BackupDir $backups -SourceCsv $csv -Today $Today @More 6>$null
        }
    }

    It 'files the tab under the night it is for: the next meeting day, today included' {
        New-SignUpCsv $csv
        Invoke-Save ([datetime]'2030-01-09') | Should -Be 'written'
        Test-Path (Join-Path $weekly '2030-01-14/signup.csv') | Should -BeTrue
        Invoke-Save $script:Monday | Should -Be 'unchanged'
        @(Get-ChildItem $weekly -Recurse -File).Count | Should -Be 1
    }

    It 'replaces the week''s snapshot with the latest sheet, backing up the copy it replaces' {
        New-SignUpCsv $csv -Attendees 2 -Voters 1
        Invoke-Save ([datetime]'2030-01-10') | Should -Be 'written'
        New-SignUpCsv $csv -Attendees 3 -Voters 3
        Invoke-Save ([datetime]'2030-01-12') | Should -Be 'replaced'
        @(Get-ChildItem (Join-Path $weekly '2030-01-14') -File).Count | Should -Be 1
        (Get-Content (Join-Path $weekly '2030-01-14/signup.csv') -Raw) | Should -Match 'Invented Person 3'
        @(Get-ChildItem (Join-Path $backups '2030-01-14') -Filter 'signup.*.csv').Count | Should -Be 1
    }

    It 'keeps a snapshot the sheet would shrink, unless forced' {
        New-SignUpCsv $csv -Attendees 3 -Voters 3
        Invoke-Save ([datetime]'2030-01-10') | Should -Be 'written'
        $kept = Get-Content (Join-Path $weekly '2030-01-14/signup.csv') -Raw
        New-SignUpCsv $csv -Attendees 1 -Voters 1
        Invoke-Save ([datetime]'2030-01-11') | Should -Be 'kept'
        Get-Content (Join-Path $weekly '2030-01-14/signup.csv') -Raw | Should -BeExactly $kept
        Invoke-Save ([datetime]'2030-01-11') @{ Force = $true } | Should -Be 'replaced'
        @(Get-ChildItem (Join-Path $backups '2030-01-14') -File).Count | Should -Be 1
    }

    It 'never writes a week other than the one the sheet shows, so a past week''s snapshot is final' {
        New-SignUpCsv $csv
        Invoke-Save ([datetime]'2030-01-10') | Should -Be 'written'
        $final = Get-Content (Join-Path $weekly '2030-01-14/signup.csv') -Raw
        New-SignUpCsv $csv -Attendees 4 -Voters 4
        Invoke-Save ([datetime]'2030-01-16') @{ NightDate = '2030-01-14' } | Should -Be 'refused'
        Invoke-Save ([datetime]'2030-01-16') | Should -Be 'written'
        Get-Content (Join-Path $weekly '2030-01-14/signup.csv') -Raw | Should -BeExactly $final
        Test-Path (Join-Path $weekly '2030-01-21/signup.csv') | Should -BeTrue
    }

    It 'refuses a second snapshot for a week that already has one as JSON' {
        New-Item -ItemType Directory -Force (Join-Path $weekly '2030-01-14') | Out-Null
        '{}' | Set-Content (Join-Path $weekly '2030-01-14/signup.json')
        New-SignUpCsv $csv
        Invoke-Save $script:Monday | Should -Be 'refused'
        Test-Path (Join-Path $weekly '2030-01-14/signup.csv') | Should -BeFalse
    }
}

Describe 'A past week as its history night' {
    BeforeAll {
        $ids = @{ 'game eleven' = 11; 'game twenty-two' = 22 }
        $script:Resolve = { param($g) $ids[$g.ToLowerInvariant()] }.GetNewClosure()
    }

    It 'gives the night its nominations and only the ballots that have votes, from the sheet' {
        $csv = Join-Path $TestDrive 'past.csv'
        New-SignUpCsv $csv -Attendees 3 -Voters 2
        $sheet = Read-SignUpSheet @(Import-Csv $csv -Header (1..16 | ForEach-Object { "c$_" }))
        $week = ConvertTo-PastWeek ([pscustomobject]@{ Sheet = $sheet }) $script:Resolve
        $week.Nominations.Count | Should -Be 1
        $week.Nominations[0].host | Should -Be 'Quill Ambersmith'
        $week.Nominations[0].games | Should -Be @(11, 22)
        $week.Ballots.voter | Should -Be @('Quill Ambersmith', 'Invented Person 2')
        $week.Ballots[1].top | Should -Be @(22)
    }

    It 'reads a snapshot already in the file''s shape, people through the same naming' {
        $json = '{ "nominations": [ { "host": "rook vantablack", "games": [ 11 ] } ], "ballots": [ { "voter": "sorrel", "top": [ 11 ], "happy": [] }, { "voter": "nobody voted", "top": [], "happy": [] } ] }' | ConvertFrom-Json
        $week = ConvertTo-PastWeek ([pscustomobject]@{ Json = $json }) $script:Resolve -Person { param($n) "Made $n" }
        $week.Nominations[0].host | Should -Be 'Made rook vantablack'
        $week.Ballots.Count | Should -Be 1
        $week.Ballots[0].voter | Should -Be 'Made sorrel'
    }

    It 'carries a past night''s nominations and ballots into the scenario under made-up names only' {
        $real = Join-Path $TestDrive 'real.json'; $scenario = Join-Path $TestDrive 'scenario.json'; $map = Join-Path $TestDrive 'map.json'
        [ordered]@{
            club = [ordered]@{ name = 'Invented Club'; venue = 'Invented Hall'; meetingDay = 'Monday'; start = '18:30'; close = '22:30'; timeZone = 'Europe/London'; tables = 4 }
            members = @('Quill Ambersmith', 'Rook Vantablack')
            games = @([ordered]@{ bggId = 11; name = 'Game Eleven' })
            history = @([ordered]@{ date = '2030-01-07'; attendees = 2; cancelled = 0
                tables = @([ordered]@{ game = 'Game Eleven'; bggId = 11; host = 'Quill Ambersmith'; players = @('Quill Ambersmith', 'Rook Vantablack') })
                nominations = @([ordered]@{ host = 'Quill Ambersmith'; games = @(11) })
                ballots = @([ordered]@{ voter = 'Rook Vantablack'; top = @(11); happy = @() }) })
        } | ConvertTo-Json -Depth 8 | Set-Content $real
        & $script:Convert -Real $real -Scenario $scenario -Map $map -BackupDir (Join-Path $TestDrive 'b') 6>$null
        $text = Get-Content $scenario -Raw
        $text | Should -Not -Match 'Quill|Rook'
        $s = $text | ConvertFrom-Json
        . (Join-Path $PSScriptRoot '../ClubPeople.ps1')
        $s.history[0].nominations[0].host | Should -Be (Get-FakeName 1)
        $s.history[0].ballots[0].voter | Should -Be (Get-FakeName 2)
        $s.history[0].ballots[0].top | Should -Be @(11)
    }
}

Describe 'A week.json snapshot' {
    It 'reads hosts, votes and OK marks, keeps a reserve with no votes as a reserve, and drops the host comment' {
        $week = [pscustomobject]@{
            week = '2030-01-14'
            hosts = @([pscustomobject]@{ name = 'Quill Ambersmith '; games = @('Game Eleven', '', 'Game Twenty-Two'); comment = 'Ask Invented Person 9' })
            attendees = @(
                [pscustomobject]@{ name = 'Quill Ambersmith'; votes = @('Game Eleven', '', ''); comment = '' }
                [pscustomobject]@{ name = 'Invented Person 2'; votes = @('Game Twenty-Two', 'Game Eleven', ''); comment = 'Game Eleven, Game Ninety' }
                [pscustomobject]@{ name = 'Invented Person 3'; reserve = $true; votes = @('', '', ''); comment = '' }
            )
            tables = @()
        }
        $sheet = ConvertFrom-WeekJson $week
        $sheet.Hosts.Count | Should -Be 1
        $sheet.Hosts[0].Name | Should -Be 'Quill Ambersmith'
        @($sheet.Hosts[0].Games) | Should -Be @('Game Eleven', 'Game Twenty-Two')
        $sheet.Hosts[0].PSObject.Properties['Comment'] | Should -BeNullOrEmpty
        $sheet.Attendees.Count | Should -Be 2
        $sheet.Reserves | Should -Be @('Invented Person 3')

        $ids = @{ 'Game Eleven' = 11; 'Game Twenty-Two' = 22 }
        $past = ConvertTo-PastWeek ([pscustomobject]@{ Sheet = $sheet; Json = $null }) -ResolveGame { param($g) $ids[$g] }
        @($past.Nominations[0].games) | Should -Be @(11, 22)
        $past.Ballots.Count | Should -Be 2
        @($past.Ballots[1].top) | Should -Be @(22, 11)
        @($past.Ballots[1].happy).Count | Should -Be 0
        $past.Skipped | Should -Be 1
        $past.SkippedList[0] | Should -Match 'Game Ninety'
    }
}

Describe 'The game map' {
    It 'matches a base and its expansions, marks automatic matches, keeps an unresolved text, and keeps entries as they were' {
        $ids = @{ 'Game Eleven' = 11; 'Game Eleven: Twelve' = 12; 'Game Ninety' = 90 }
        $names = @{ 11 = 'Game Eleven'; 12 = 'Game Eleven: Twelve'; 90 = 'Game Ninety' }
        $resolve = { param($n) $ids[$n] }
        $name = { param($i) $names[[int]$i] }
        $e = New-GameMapEntry 'Game Eleven + Twelve Expansion' $resolve $name
        $e.bggId | Should -Be 11
        @($e.expansions) | Should -Be @(12)
        $e.auto | Should -BeTrue
        $two = New-GameMapEntry 'Game Eleven & Game Ninety' $resolve $name
        @($two.games) | Should -Be @(11, 90)
        @($two.expansions).Count | Should -Be 0
        (New-GameMapEntry 'Game Eleven & Nothing Known' $resolve $name).check | Should -BeTrue
        $u = New-GameMapEntry 'Nothing Like Any Game' $resolve
        $u.bggId | Should -BeNullOrEmpty
        $u.unresolved | Should -BeTrue

        $path = Join-Path $TestDrive 'game-map.json'
        '{ "games": { "Party Night!": { "bggId": null }, "Game Elevn": { "bggId": 11, "expansions": [] } } }' | Set-Content $path
        $map = Read-GameMap $path
        $map['Game Eleven + Expansion Twelve'] = $e
        Save-GameMap $map $path
        $again = Read-GameMap $path
        @($again.Keys) | Should -Be @('Party Night!', 'Game Elevn', 'Game Eleven + Expansion Twelve')
        $again['Game Elevn'].bggId | Should -Be 11
        $again['Game Elevn'].ContainsKey('auto') | Should -BeFalse
        $again['Party Night!'].bggId | Should -BeNullOrEmpty
    }
}

Describe 'Game names that are the same game' {
    It 'ignores case, accents, punctuation, spacing, "&" for "and" and a leading "The"' {
        Get-GameMatchKey 'Import/Export' | Should -Be (Get-GameMatchKey 'Import / Export')
        Get-GameMatchKey 'decorum' | Should -Be (Get-GameMatchKey 'Décorum')
        Get-GameMatchKey 'Isle of Cats' | Should -Be (Get-GameMatchKey 'The Isle of Cats')
        Get-GameMatchKey 'Oranges and Lemons' | Should -Be (Get-GameMatchKey 'Oranges & Lemons')
        Get-GameMatchKey 'Fate of the Fellowship' | Should -Not -Be (Get-GameMatchKey 'Fellowships of Fate')
    }
}
