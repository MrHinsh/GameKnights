<#
.SYNOPSIS
    Gives a scenario's "Person NN" placeholders made-up names, so demos read like a real club.
.DESCRIPTION
    Each Person NN gets a fixed made-up name (same number, same name on every run). -Keep names
    people who appear as themselves, such as @{ 'Person 08' = 'MrHinsh' }. Run it last: the other
    scripts work on Person NN placeholders.
#>
param(
    [Parameter(Mandatory)][string]$Path,
    [hashtable]$Keep = @{ 'Person 08' = 'MrHinsh'; 'Person 51' = 'Jordan' }
)
$ErrorActionPreference = 'Stop'

$first = 'Alex','Bella','Callum','Daisy','Ethan','Freya','George','Hannah','Isaac','Jasmine','Kieran','Lily',
         'Mason','Nina','Oscar','Poppy','Quinn','Rosie','Samuel','Tara','Umar','Violet','William','Yasmin',
         'Zach','Amber','Ben','Chloe','Dylan','Eve','Finn','Grace','Harvey','Isla','Jack','Katie','Leo',
         'Maya','Noah','Olivia','Priya','Rory','Sophie','Theo','Una','Vince','Willow','Xander','Zara'
$last  = 'Archer','Baker','Carter','Dawson','Ellis','Fletcher','Grant','Hughes','Irving','Jennings',
         'Kemp','Lawson','Marsh','Norris','Owens','Palmer','Reid','Shaw','Turner','Vaughan','Walsh','Young'

function Get-FakeName([int]$n) {
    $i = $n - 1
    '{0} {1}' -f $first[$i % $first.Count], $last[([math]::Floor($i / $first.Count) * 7 + $i) % $last.Count]
}

$text = Get-Content $Path -Raw
$used = @{}
$text = [regex]::Replace($text, '"Person (\d+)"', {
    param($m)
    $p = "Person $($m.Groups[1].Value)"
    $name = if ($Keep.ContainsKey($p)) { $Keep[$p] } else { Get-FakeName ([int]$m.Groups[1].Value) }
    if ($used.ContainsKey($name) -and $used[$name] -ne $p) { throw "Two people would both be '$name'" }
    $used[$name] = $p
    '"' + $name + '"'
})
Set-Content $Path $text -NoNewline
"$($used.Count) people renamed in $Path"
