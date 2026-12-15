# Last adoption changes to the guarded workflow settings, run by the operator from the repo root:
#   pwsh -NoProfile -File .specify/adopt/finish-adoption.ps1
# 1. directToMain off: every change goes through a pull request (the main ruleset now requires one).
# 2. A 'conflict:' line in the Principles check refuses the gate unless an 'Exception approved:' line follows it.
$ErrorActionPreference = 'Stop'
$p = '.specify/memory/workflow.json'
$j = Get-Content $p -Raw | ConvertFrom-Json -AsHashtable
$j.directToMain.allowed = $false
$rx = '^(?![\s\S]*(?im:^[ \t]*-?[ \t]*[^\r\n]*:[ \t]*conflict\b)(?![\s\S]*(?m:^Exception approved:[ \t]*\S)))'
$msg = "the Principles check has a conflict with no 'Exception approved:' line with the operator's words after it: change the item, or record his exception"
foreach ($k in 'Refining>Refined', 'Specifying>Specified') {
    $checks = @($j.shifts[$k].checks)
    if (-not ($checks | Where-Object { $_.type -eq 'pattern' -and $_.pattern -eq $rx })) {
        $j.shifts[$k].checks = $checks + @(@{ type = 'pattern'; pattern = $rx; message = $msg })
    }
}
$j | ConvertTo-Json -Depth 30 | Set-Content $p -Encoding utf8
Import-Module ./.specify/extensions/engineering-checks/workflow/Workflow.psm1 -Force
$null = Get-WorkflowConfig
git commit -m "Workflow: directToMain off; a principles conflict refuses the gate without an approved exception" -- $p
