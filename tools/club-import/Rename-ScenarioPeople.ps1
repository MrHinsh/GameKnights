<#
.SYNOPSIS
    Gives a scenario's "Person NN" placeholders made-up names, so demos read like a real club.
.DESCRIPTION
    Each Person NN gets a fixed made-up name (same number, same name on every run; see ClubPeople.ps1). Nobody
    keeps a real name: the scenario never holds one. Update-ClubData.ps1 writes made-up names straight from the
    people map, so this is only for a scenario still holding Person NN placeholders.
#>
param(
    [Parameter(Mandatory)][string]$Path
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ClubPeople.ps1')

$text = Get-Content $Path -Raw
$used = @{}
$text = [regex]::Replace($text, '"Person (\d+)"', {
    param($m)
    $p = "Person $($m.Groups[1].Value)"
    $name = Get-FakeName ([int]$m.Groups[1].Value)
    if ($used.ContainsKey($name) -and $used[$name] -ne $p) { throw "Two people would both be '$name'" }
    $used[$name] = $p
    '"' + $name + '"'
})
Set-Content $Path $text -NoNewline
"$($used.Count) people renamed in $Path"
