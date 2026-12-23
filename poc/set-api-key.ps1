# Asks for an API key and stores it as Anthropic:ApiKey, OpenAI:ApiKey, Mistral:ApiKey or Google:ApiKey
# in the git-ignored appsettings.Development.json of both hosts. A host without that file is skipped.
param([ValidateSet('Anthropic', 'OpenAI', 'Mistral', 'Google')] [string]$Provider = 'Anthropic')
$files = 'ReportDesigner', 'Web' | ForEach-Object { Join-Path $PSScriptRoot "..\XafAIReportDesigner\XafAIReportDesigner.$_\appsettings.Development.json" } |
    Where-Object { Test-Path $_ } | ForEach-Object { (Resolve-Path $_).Path }
if (-not $files) { Write-Host 'No appsettings.Development.json found. Create it first, see README.md.'; exit 1 }
$secure = Read-Host "$Provider API key (input is hidden)" -AsSecureString
$key = (New-Object Net.NetworkCredential('', $secure)).Password.Trim()
$format = switch ($Provider) {
    'Anthropic' { '^sk-ant-[A-Za-z0-9_-]+$' }
    'OpenAI'    { '^sk-[A-Za-z0-9_-]{20,}$' }
    'Google'    { '^[A-Za-z0-9_.-]{20,}$' }
    default     { '^[A-Za-z0-9_-]{20,}$' }
}
if ($key -notmatch $format) { Write-Host "That does not look like a key of $Provider. Nothing changed."; exit 1 }

$pattern = '("' + $Provider + '"\s*:\s*\{\s*"ApiKey"\s*:\s*")[^"]*(")'
foreach ($file in $files) {
    $text = [IO.File]::ReadAllText($file)
    if ($text -match $pattern) { $text = [regex]::Replace($text, $pattern, { param($m) $m.Groups[1].Value + $key + $m.Groups[2].Value }) }
    else { $text = ([regex]'\{').Replace($text, "{`r`n  `"$Provider`": {`r`n    `"ApiKey`": `"$key`"`r`n  },", 1) }

    # The parser's error text holds the whole file, keys included: never let it reach the console.
    try { $saved = ($text | ConvertFrom-Json -ErrorAction Stop).$Provider.ApiKey } catch { $saved = $null }
    if ($saved -ne $key) { Write-Host "The result would not be valid. Not changed: $file"; continue }
    [IO.File]::WriteAllText($file, $text)
    Write-Host "Saved in $file"
}
