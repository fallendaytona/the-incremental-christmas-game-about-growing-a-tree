param([string]$log, [Parameter(ValueFromRemainingArguments=$true)][string[]]$rest)
$proj = (Resolve-Path "$PSScriptRoot\..\..").Path
$a = @('-batchmode','-projectPath',"`"$proj`"",'-logFile',"`"$proj\Logs\$log.log`"") + $rest
$p = Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe' -ArgumentList $a -Wait -PassThru -WindowStyle Hidden
"exit $($p.ExitCode)"
Select-String -Path "$proj\Logs\$log.log" -Pattern 'error CS|warning CS|Compilation failed|Shader error|^Build |Setup done|InvalidOperationException' | Select-Object -First 25 -ExpandProperty Line | Sort-Object -Unique
if (Test-Path "$proj\test-results.xml") { $x=[xml](Get-Content "$proj\test-results.xml"); $r=$x.'test-run'; "tests total $($r.total) passed $($r.passed) failed $($r.failed)"; $x.SelectNodes('//test-case[@result="Failed"]') | % { $_.name; $_.failure.message.'#cdata-section' } ; $x.SelectNodes('//test-case/output') | % { $_.'#cdata-section' } }
