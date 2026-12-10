BeforeAll {
    . (Join-Path $PSScriptRoot '../ClubSignUp.ps1')
    function New-Row([string]$c2 = '', [string]$c3 = '', [string]$c6 = '', [string]$c7 = '') { [pscustomobject]@{ c2 = $c2; c3 = $c3; c6 = $c6; c7 = $c7 } }
    $rows = @(
        New-Row 'Host 01: ' 'Alpha' 'Attendee 01: ' 'Alpha'
        New-Row 'Game 1: ' 'Game One' '1st Choice: ' 'Game Two'
        New-Row 'Game 2: ' 'Game Two + Expansion' '2nd Choice: ' 'Game One'
        New-Row 'Game 3: ' 'Nameless Game' '3rd Choice: ' ''
        New-Row 'Comments:' '' 'Comments:' ''
        New-Row '' '' 'game three, something else' ''
        New-Row 'Host 02: ' 'Bravo' 'Attendee 02: ' 'Bravo'
        New-Row 'Game 1: ' 'Game Three' '1st Choice: ' ''
        New-Row 'Comments:' '' 'Comments:' ''
        New-Row 'Host 03: ' '' 'Attendee 03: ' 'Charlie'
        New-Row 'Game 1: ' '' '1st Choice: ' 'Game Three'
        New-Row '' '' 'Attendee 04 ' 'Delta'
        New-Row '' '' 'Attendee 05: ' ''
        New-Row '' '' 'Reserves List ' ''
        New-Row '' '' 'Reserve 1: ' 'Echo'
        New-Row '' '' 'Reserve 2: ' ''
    )
    $ids = @{ 'game one' = 101; 'game two + expansion' = 102; 'game three' = 103 }
    $resolve = { param($g) $ids[$g.ToLowerInvariant()] }.GetNewClosure()
}

Describe 'Sign-up sheet to this week' {
    It 'reads hosts, attendees and reserves as written' {
        $sheet = Read-SignUpSheet $rows
        $sheet.Hosts.Name | Should -Be @('Alpha', 'Bravo')
        $sheet.Hosts[0].Games | Should -Be @('Game One', 'Game Two + Expansion', 'Nameless Game')
        $sheet.Attendees.Name | Should -Be @('Alpha', 'Bravo', 'Charlie', 'Delta')
        $sheet.Attendees[0].Comment | Should -Be 'game three, something else'
        $sheet.Reserves | Should -Be @('Echo')
    }

    It 'builds a current section with hosts, ballots and empty ballots for sign-ups without votes' {
        $week = ConvertTo-CurrentWeek (Read-SignUpSheet $rows) 'Alpha' $resolve
        $c = $week.Current
        $c.organiser | Should -Be 'Alpha'
        $c.hosts.Count | Should -Be 2
        $c.hosts[0].name | Should -Be 'Alpha'
        $c.hosts[0].games | Should -Be @(101, 102)
        $c.hosts[1].games | Should -Be @(103)
        $c.ballots.Count | Should -Be 4
        $c.ballots[0].voter | Should -Be 'Alpha'
        $c.ballots[0].top | Should -Be @(102, 101)
        $c.ballots[0].happy | Should -Be @(103)
        $c.ballots[2].top | Should -Be @(103)
        $c.ballots[1].top.Count | Should -Be 0
        $c.ballots[3].happy.Count | Should -Be 0
        $week.Reserves | Should -Be @('Echo')
        $week.Skipped | Should -Contain "host Alpha: game 'Nameless Game' has no BGG id"
        $week.Skipped | Should -Contain "ballot Alpha: comment 'something else' matches no game offered this week"
    }
}
