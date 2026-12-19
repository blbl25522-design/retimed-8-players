# Retimed 8 Players - restores the original DLLs from the backup made by install.ps1.
param([string]$Game = "")
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "find-retimed.ps1")
if (-not $Game) { $Game = Find-Retimed }
$managed = Join-Path $Game "Retimed_Data\Managed"
$backup = Join-Path $managed "RT8_backup"
if (-not (Test-Path $backup)) { throw "No backup found at $backup. Use Steam > Retimed > Properties > Installed Files > Verify integrity instead." }
$modded = Select-String -Path (Join-Path $managed "Assembly-CSharp.dll") -Pattern "RT8Overlay" -SimpleMatch -Quiet
# after a Steam update the game files are already original: only drop the stale backup
if ($modded) { Copy-Item (Join-Path $backup "*.dll") $managed -Force }
Remove-Item $backup -Recurse -Force
"Original game restored."
