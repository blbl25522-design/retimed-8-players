param([int]$Players = 8, [int]$CharSel = 1, [int]$Team = 0, [int]$Level = 1, [int]$MatchSeconds = 240, [string]$Tag = "a", [int]$NoRestart = 0)
taskkill /F /IM Retimed.exe 2>$null | Out-Null
$log = "D:\RT8\f_$Tag.log"
$env:RT8_AUTOTEST = "$Players"; $env:RT8_LEVEL = "$Level"; $env:RT8_TEAM = "$Team"; $env:RT8_CHARSELECT = "$CharSel"; $env:RT8_NORESTART = "$NoRestart"; $env:RT8_SHOWEND = "$NoRestart"
Remove-Item $log -ErrorAction SilentlyContinue
$p = Start-Process -FilePath "D:\RT8\game\Retimed.exe" -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile $log" -WorkingDirectory "D:\RT8\game" -PassThru
for ($i=0; $i -lt 90; $i++) { Start-Sleep 1; if (Select-String -Path $log -Pattern "to StartScreen" -Quiet -ErrorAction SilentlyContinue) { break } }
Start-Sleep 4; & powershell -ExecutionPolicy Bypass -File D:\RT8\tools\press.ps1
if ($CharSel -eq 1) {
  for ($i=0; $i -lt 90; $i++) { Start-Sleep 1; if (Select-String -Path $log -Pattern "AUTOTEST guests=" -Quiet -ErrorAction SilentlyContinue) { break } }
  Start-Sleep 2; & powershell -ExecutionPolicy Bypass -File D:\RT8\tools\shot2.ps1 -Out "D:\RT8\f_${Tag}_charselect.png"
}
for ($i=0; $i -lt 120; $i++) { Start-Sleep 1; if (Select-String -Path $log -Pattern "IngameUI expanded" -Quiet -ErrorAction SilentlyContinue) { break } }
Start-Sleep 25; & powershell -ExecutionPolicy Bypass -File D:\RT8\tools\shot2.ps1 -Out "D:\RT8\f_${Tag}_match.png"
$end = (Get-Date).AddSeconds($MatchSeconds); $shotEnd = $false
while ((Get-Date) -lt $end) {
  Start-Sleep 1
  if (-not $shotEnd -and (Select-String -Path $log -Pattern "Round is over" -Quiet -ErrorAction SilentlyContinue)) {
    foreach ($k in 1..4) { Start-Sleep 4; & powershell -ExecutionPolicy Bypass -File D:\RT8\tools\shot2.ps1 -Out "D:\RT8\f_${Tag}_end$k.png" }
    $shotEnd = $true
  }
}
"done; end shot=$shotEnd; exited=$($p.HasExited)"
