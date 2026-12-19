# Asks for an Anthropic API key and stores it as Anthropic:ApiKey in the git-ignored
# appsettings.Development.json of the ReportDesigner project, where poc/dx-benchmark.cs reads it.
$file = Join-Path $PSScriptRoot '..\XafAIReportDesigner\XafAIReportDesigner.ReportDesigner\appsettings.Development.json'
$file = (Resolve-Path $file).Path
$text = [IO.File]::ReadAllText($file)
$secure = Read-Host 'Anthropic API key (input is hidden)' -AsSecureString
$key = (New-Object Net.NetworkCredential('', $secure)).Password.Trim()
if ($key -notmatch '^sk-ant-[A-Za-z0-9_-]+$') { Write-Host 'That is not an Anthropic key (sk-ant-...). Nothing changed.'; exit 1 }

$pattern = '("Anthropic"\s*:\s*\{\s*"ApiKey"\s*:\s*")[^"]*(")'
if ($text -match $pattern) { $text = [regex]::Replace($text, $pattern, ('${1}' + $key + '${2}')) }
else { $text = ([regex]'\{').Replace($text, "{`r`n  `"Anthropic`": {`r`n    `"ApiKey`": `"$key`"`r`n  },", 1) }

$check = $text | ConvertFrom-Json
if ($check.Anthropic.ApiKey -ne $key -or -not $check.OpenAI.ApiKey) { Write-Host 'The result would not be valid. Nothing changed.'; exit 1 }
[IO.File]::WriteAllText($file, $text)
Write-Host "Saved in $file"
