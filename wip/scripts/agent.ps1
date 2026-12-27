param([string]$proj, [string]$log, [Parameter(ValueFromRemainingArguments=$true)][string[]]$rest)
New-Item -ItemType Directory -Force "$proj\Logs" | Out-Null
$a = @('-batchmode','-projectPath',"`"$proj`"",'-logFile',"`"$proj\Logs\$log.log`"") + $rest
$p = Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe' -ArgumentList $a -Wait -PassThru -WindowStyle Hidden
"exit $($p.ExitCode)"
Select-String -Path "$proj\Logs\$log.log" -Pattern 'error CS|warning CS|Shader error|^Build |InvalidOperationException' | Select-Object -ExpandProperty Line | Sort-Object -Unique | Select-Object -First 25
