# Retimed 8 Players - builds the mod from YOUR OWN copy of Retimed.
# Decompiles the game's assemblies (ILSpy), applies the patch scripts, recompiles them and puts the
# three resulting DLLs in release\files. Nothing from the game is stored in this repository.
#
# Needs: .NET SDK 6+ (dotnet), ilspycmd (dotnet tool install -g ilspycmd), Python 3.
#   .\build.ps1                      # auto-detects the Steam install
#   .\build.ps1 -Game "E:\Steam\steamapps\common\Retimed\Windows"
#   .\build.ps1 -Vanilla             # recompile without patches (sanity check)
param([string]$Game = "", [string]$Dotnet = "dotnet", [string]$IlSpy = "ilspycmd", [string]$Python = "python", [switch]$Vanilla, [switch]$Redecompile)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
. (Join-Path $root "release\find-retimed.ps1")
if (-not $Game) { $Game = Find-Retimed }
$managed = Join-Path $Game "Retimed_Data\Managed"
if (-not (Test-Path (Join-Path $managed "Assembly-CSharp.dll"))) { throw "Retimed not found. Pass -Game 'path\to\Retimed\Windows'." }
# If the mod is already installed, decompile the original DLLs from the backup, not the modded ones.
# (After a Steam update the game DLLs are original again and the old backup is stale: use the game's own.)
$orig = $managed
$modded = Select-String -Path (Join-Path $managed "Assembly-CSharp.dll") -Pattern "RT8Overlay" -SimpleMatch -Quiet
if ($modded -and (Test-Path (Join-Path $managed "RT8_backup\Assembly-CSharp.dll"))) {
  # ILSpy needs the other game libraries next to each DLL, so stage a full copy with the originals put back.
  $orig = Join-Path $env:TEMP "rt8_managed_orig"
  if (Test-Path $orig) { Remove-Item $orig -Recurse -Force }
  New-Item -ItemType Directory $orig | Out-Null
  Copy-Item (Join-Path $managed "*.dll") $orig
  Copy-Item (Join-Path $managed "RT8_backup\*.dll") $orig -Force
}
"Game:      $Game"
"Decompile: $orig"

$env:DOTNET_ROLL_FORWARD = "Major"
$env:RETIMED_MANAGED = $managed
$names = @{ "quantum.state" = "qstate"; "quantum.systems" = "qsys"; "Assembly-CSharp" = "acs" }
$decomp = Join-Path $root "decomp"
# re-decompile when the game's DLLs changed (Steam update)
$hash = ($names.Keys | Sort-Object | ForEach-Object { (Get-FileHash (Join-Path $orig "$_.dll") -Algorithm SHA256).Hash }) -join ","
$hashFile = Join-Path $decomp "source.hash"
if ((Test-Path $hashFile) -and ((Get-Content $hashFile -Raw).Trim() -ne $hash)) { $Redecompile = $true }
foreach ($n in $names.Keys) {
  $out = Join-Path $decomp $n
  if ($Redecompile -and (Test-Path $out)) { Remove-Item $out -Recurse -Force }
  if (-not (Test-Path $out)) {
    "Decompiling $n ..."
    & $IlSpy -p -o $out (Join-Path $orig "$n.dll") | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "ilspycmd failed on $n" }
  }
}
Set-Content $hashFile $hash

$src = Join-Path $root "src"
$tools = Join-Path $root "tools"
New-Item -ItemType Directory -Force $src | Out-Null
Copy-Item (Join-Path $tools "Directory.Build.props") $src -Force
foreach ($n in $names.Keys) {
  $d = Join-Path $src $names[$n]
  if (Test-Path $d) { Remove-Item $d -Recurse -Force }
  Copy-Item (Join-Path $decomp $n) $d -Recurse
  Remove-Item (Join-Path $d "*.csproj")
  Copy-Item (Join-Path $tools "UnsafeShim.cs") $d
  Copy-Item (Join-Path $tools "$n.csproj") $d
}
& $Python (Join-Path $tools "fix_state.py") $src; if ($LASTEXITCODE) { throw "fix_state.py failed" }

& $Python (Join-Path $tools "fix_acs.py") (Join-Path $src "acs"); if ($LASTEXITCODE) { throw "fix_acs.py failed" }
if (-not $Vanilla) {
  & $Python (Join-Path $tools "patch_state.py") $src > (Join-Path $root "patch_state.log"); if ($LASTEXITCODE) { throw "patch_state.py failed (game version changed?)" }
  & $Python (Join-Path $tools "patch_acs.py") (Join-Path $src "acs") > (Join-Path $root "patch_acs.log"); if ($LASTEXITCODE) { throw "patch_acs.py failed (game version changed?)" }
}
"Building ..."
& $Dotnet build (Join-Path $src "acs") -c Release > (Join-Path $root "build.log")
if ($LASTEXITCODE) { Select-String (Join-Path $root "build.log") -Pattern "error" | Select-Object -First 20 | ForEach-Object { $_.Line }; throw "build failed (see build.log)" }

$files = Join-Path $root "release\files"
New-Item -ItemType Directory -Force $files | Out-Null
Copy-Item (Join-Path $src "qstate\bin\Release\net472\quantum.state.dll") $files -Force
Copy-Item (Join-Path $src "qsys\bin\Release\net472\quantum.systems.dll") $files -Force
Copy-Item (Join-Path $src "acs\bin\Release\net472\Assembly-CSharp.dll") $files -Force
"Done. Install with: powershell -ExecutionPolicy Bypass -File release\install.ps1"
