# Downloading a club sheet's tab. Dot-source it; it reads and writes nothing itself.

# The gviz CSV export of one tab, by tab name (a tab's gid in the sheet's own links can point at another tab).
function Get-SheetTabCsvUrl([string]$SheetId, [string]$Tab) {
    "https://docs.google.com/spreadsheets/d/$SheetId/gviz/tq?tqx=out:csv&headers=0&sheet=" + [uri]::EscapeDataString($Tab)
}

# Download a tab as CSV to a file; returns the file. The sheet must be readable by anyone with the link.
function Save-SheetTabCsv([string]$SheetId, [string]$Tab, [string]$OutFile) {
    Invoke-WebRequest (Get-SheetTabCsvUrl $SheetId $Tab) -OutFile $OutFile
    $OutFile
}
