param([int]$Players = 8, [int]$Level = 1, [int]$Team = 0, [int]$Seconds = 120, [int]$CharSel = 0, [string]$Log = "D:\RT8\t.log")
$env:RT8_AUTOTEST = "$Players"; $env:RT8_LEVEL = "$Level"; $env:RT8_TEAM = "$Team"; $env:RT8_CHARSELECT = "$CharSel"
Remove-Item $Log -ErrorAction SilentlyContinue
$p = Start-Process -FilePath "D:\RT8\game\Retimed.exe" -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile $Log" -WorkingDirectory "D:\RT8\game" -PassThru
Start-Sleep -Seconds $Seconds
"PID $($p.Id) exited=$($p.HasExited)"
