# テストとビルドをまとめて実行する。Unity Hub を起動してから使うこと（ライセンス取得のため）。
#   powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test|scene|build|build-il2cpp|check
#   check: ビルドした exe を実リレーにつないで自動操作し、画像と合否を TestResults\check に出す
param([ValidateSet('test', 'scene', 'build', 'build-il2cpp', 'check')][string]$Step = 'test', [string]$Exe)
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = ((Get-Content "$root\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion:') -split ':\s*')[1].Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
$results = "$root\TestResults"
New-Item -ItemType Directory -Force "$root\Logs", $results | Out-Null

if ($Step -eq 'check') {
  if (-not $Exe) { $Exe = "$root\Build\ChristmasNostrClient2026\ChristmasNostrClient2026.exe" }
  $p = Start-Process $Exe -PassThru -ArgumentList @('-capture', "`"$results\check`"", '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900', '-logFile', "`"$root\Logs\player.log`"")
  $null = $p.Handle
  if (-not $p.WaitForExit(80000)) { $p.Kill(); Write-Host 'TIMEOUT'; exit 1 }
  $report = Get-Content "$results\check\result.txt" -Encoding UTF8
  $report
  # 途中で窓を閉じると終了コードは 0 になるので、最後まで進んだことも確かめる
  if ($report -notcontains 'PASSED') { Write-Host 'NOT PASSED'; exit 1 }
  exit $p.ExitCode
}
$log = "$root\Logs\$Step.log"
$a = @('-batchmode', '-projectPath', "`"$root`"", '-logFile', "`"$log`"")
switch ($Step) {
  'test'  { $a += @('-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$results\editmode.xml`"") }
  'scene' { $a += @('-quit', '-executeMethod', 'XmasNostr.Editor.SceneBuilder.Build') }
  'build' { $a += @('-quit', '-executeMethod', 'XmasNostr.Editor.BuildScript.BuildWindows') }
  'build-il2cpp' { $a += @('-quit', '-executeMethod', 'XmasNostr.Editor.BuildScript.BuildIl2Cpp') }
}
$p = Start-Process $unity -PassThru -Wait -ArgumentList $a
Get-Content $log -Encoding UTF8 | Where-Object { $_ -match 'error CS\d+|\[\w*Builder\]|\[BuildScript\]|No valid Unity' } | Select-Object -Unique
if ($Step -eq 'test' -and (Test-Path "$results\editmode.xml")) {
  $r = ([xml](Get-Content "$results\editmode.xml" -Encoding UTF8)).'test-run'
  "total=$($r.total) passed=$($r.passed) failed=$($r.failed)"
}
exit $p.ExitCode