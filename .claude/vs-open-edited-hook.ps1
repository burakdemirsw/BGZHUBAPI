[Console]::InputEncoding = [System.Text.Encoding]::UTF8
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
$file = $payload.tool_input.file_pathif (-not $file -or -not (Test-Path -LiteralPath $file)) { exit 0 }

$devenv = Get-Process devenv -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Path
if (-not $devenv) { exit 0 }

Start-Process -FilePath $devenv -ArgumentList '/Edit', "`"$file`"" -WindowStyle Hidden
exit 0
