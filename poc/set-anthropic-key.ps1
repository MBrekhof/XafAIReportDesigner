# Asks for an Anthropic API key and stores it as Anthropic:ApiKey in the git-ignored
# appsettings.Development.json of both hosts. A host without that file is skipped.
$files = 'ReportDesigner', 'Web' | ForEach-Object { Join-Path $PSScriptRoot "..\XafAIReportDesigner\XafAIReportDesigner.$_\appsettings.Development.json" } |
    Where-Object { Test-Path $_ } | ForEach-Object { (Resolve-Path $_).Path }
if (-not $files) { Write-Host 'No appsettings.Development.json found. Create it first, see README.md.'; exit 1 }
$secure = Read-Host 'Anthropic API key (input is hidden)' -AsSecureString
$key = (New-Object Net.NetworkCredential('', $secure)).Password.Trim()
if ($key -notmatch '^sk-ant-[A-Za-z0-9_-]+$') { Write-Host 'That is not an Anthropic key (sk-ant-...). Nothing changed.'; exit 1 }

$pattern = '("Anthropic"\s*:\s*\{\s*"ApiKey"\s*:\s*")[^"]*(")'
foreach ($file in $files) {
    $text = [IO.File]::ReadAllText($file)
    if ($text -match $pattern) { $text = [regex]::Replace($text, $pattern, ('${1}' + $key + '${2}')) }
    else { $text = ([regex]'\{').Replace($text, "{`r`n  `"Anthropic`": {`r`n    `"ApiKey`": `"$key`"`r`n  },", 1) }

    if (($text | ConvertFrom-Json).Anthropic.ApiKey -ne $key) { Write-Host "The result would not be valid. Not changed: $file"; continue }
    [IO.File]::WriteAllText($file, $text)
    Write-Host "Saved in $file"
}
