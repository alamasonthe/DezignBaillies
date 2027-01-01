# Before a shell command: the styles, the architecture tests and the settings of Claude can only be read from a shell.
# The edit tool asks the user before each change of these files, and a shell command would avoid this question.
$ErrorActionPreference = 'Stop'

function Deny-Command([string]$reason) {
    [Console]::Error.WriteLine($reason)
    exit 2
}

# A check that cannot run must not let the command pass.
trap { Deny-Command "The check of the protected files failed: $_" }

$reader = New-Object System.IO.StreamReader([Console]::OpenStandardInput(), [System.Text.Encoding]::UTF8)
$call = $reader.ReadToEnd() | ConvertFrom-Json
$command = if ($call.tool_input.command) { [string]$call.tool_input.command } else { $call.tool_input | ConvertTo-Json -Compress -Depth 5 }

$protected = '(?i)test[\\/]+architecture|theming[\\/]+styles|(^|[\s"''\\/])styles[\\/]+[\w*.]+\.xaml|stylecatalog|themingtests\.cs|codelooks|\.claude([\\/]+(settings|hooks|\*)|[\\/]?(["''\s;]|$))'
if ("$command" -notmatch $protected -and "$($call.cwd)\" -notmatch $protected) { exit 0 }

$refusal = 'Refused: a shell command can only read test/Architecture, Theming/Styles and .claude. Use the edit tool, which asks the user. ' +
    'The answer to a new style is no: use an existing one, or stop and ask.'

# The content of a text is not a command, unless the shell runs a part of it.
$text = $command -replace '(?<=\bsed -n )([''"]?)[\d,$p;]+\1(?=\s)', 'lines'
if ($text -match '\$\(|`|<\(|<<') { Deny-Command $refusal }
$text = $text -replace "'[^']*'", 'text' -replace '"[^"]*"', 'text'
$text = $text -replace '\d?>&\d', '' -replace '[\d&*]?>\s*(/dev/null|\$null)', ''
if ($text -match '[>{}()]') { Deny-Command $refusal }

$readers = '^(cd|pwd|ls|dir|cat|head|tail|wc|grep|rg|cut|uniq|diff|echo|true|sed -n lines' +
    '|sort(?!.*\s(-o|--output))|find(?!.*\s-(exec|execdir|ok|okdir|delete|fprint|fprintf|fls)\b)' +
    '|git( -C \S+| --no-pager)*\s+(status|diff|log|show|ls-files|ls-tree|grep|blame|rev-parse)(?!.*\s--(output|ext-diff|open-files-in-pager)|.*\s-O)' +
    '|dotnet\s+(build|test|msbuild)' +
    '|Get-Content|Get-ChildItem|Get-Item|Select-String|Select-Object|Measure-Object|Sort-Object|Compare-Object|Test-Path|Resolve-Path|Set-Location|Out-String|Write-Output)(\s|$)'
foreach ($part in ($text -split '&&|\|\||[;|&\r\n]')) {
    if ($part.Trim() -and $part.Trim() -notmatch $readers) { Deny-Command $refusal }
}
exit 0
