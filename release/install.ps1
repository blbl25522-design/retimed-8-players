# Retimed 8 Players - installer. Backs up the original DLLs once, then copies the mod in.
param([string]$Game = "")
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "find-retimed.ps1")
if (-not $Game) { $Game = Find-Retimed }
$managed = Join-Path $Game "Retimed_Data\Managed"
if (-not (Test-Path (Join-Path $managed "Assembly-CSharp.dll"))) { throw "Retimed not found at $Game  (use: .\install.ps1 -Game 'path\to\Retimed\Windows')" }
if (-not (Test-Path (Join-Path $PSScriptRoot "files\Assembly-CSharp.dll"))) { throw "Mod DLLs not built yet: run build.ps1 first." }
$backup = Join-Path $managed "RT8_backup"
$files = "Assembly-CSharp.dll", "quantum.state.dll", "quantum.systems.dll"
if (-not (Test-Path $backup)) {
  New-Item -ItemType Directory $backup | Out-Null
  foreach ($f in $files) { Copy-Item (Join-Path $managed $f) $backup }
  "Original DLLs backed up to $backup"
}
foreach ($f in $files) { Copy-Item (Join-Path $PSScriptRoot "files\$f") $managed -Force }
"Retimed 8 Players installed."
