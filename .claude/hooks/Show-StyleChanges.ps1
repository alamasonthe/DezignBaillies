# At the end of each answer: shows the user how the styles and the rules differ from the last commit.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

function Show-Message([string]$text) {
    @{ systemMessage = $text } | ConvertTo-Json -Compress
    exit 0
}

# The user must know when this check says nothing because it failed.
trap { Show-Message "The check of the styles failed: $_" }

function Get-Styles([string]$text) {
    foreach ($style in [regex]::Matches($text, '<Style\s[^>]*>')) {
        $values = foreach ($name in 'x:Key', 'TargetType', 'BasedOn') {
            $value = [regex]::Match($style.Value, "\b$name=""([^""]*)""").Groups[1].Value
            if ($value) { $value -replace '\{(x:Type|StaticResource)\s+|\}', '' -replace '^.*:', '' } else { '-' }
        }
        $values -join ' | '
    }
}

function Get-List([string]$title, $items) {
    $items = @($items | Where-Object { $_ })
    if ($items.Count -eq 0) { return }
    $more = if ($items.Count -gt 15) { ", and $($items.Count - 15) more" } else { '' }
    "$title ($($items.Count)): " + (($items | Select-Object -First 15) -join ', ') + $more
}

$root = Split-Path (Split-Path $PSScriptRoot)
Set-Location $root
$folder = 'Code/DezignBaillies/src/Interface/DezignBaillies/Theming/Styles'

$savedFiles = @(git ls-tree -r --name-only HEAD -- $folder | Where-Object { $_ -like '*.xaml' } | ForEach-Object { "HEAD:$_" })
if ($LASTEXITCODE -ne 0) { throw 'git cannot read the last commit.' }
$saved = @(if ($savedFiles) { Get-Styles ((git show $savedFiles) -join "`n") })
$present = @(if (Test-Path $folder) { Get-ChildItem $folder -Filter *.xaml -Recurse | ForEach-Object { Get-Styles ([System.IO.File]::ReadAllText($_.FullName)) } })
$files = @(git status --porcelain --untracked-files=all -- $folder Code/DezignBaillies/test/Architecture .claude AGENTS.md docs/Developpement/Architecture.md |
    ForEach-Object { "$($_.Substring(0, 2).Trim()) " + ($_.Substring(3).Trim('"') -replace '^.*/', '') })

if ($files.Count -eq 0) { exit 0 }
$lines = @("Styles and rules changed since the last commit. Styles, with the one inside Text.Code: $($saved.Count) before, $($present.Count) now.")
$lines += Get-List 'New or changed styles' ($present | Where-Object { $saved -notcontains $_ })
$lines += Get-List 'Removed or replaced styles' ($saved | Where-Object { $present -notcontains $_ })
$lines += Get-List 'Files' $files
Show-Message ($lines -join "`n")
