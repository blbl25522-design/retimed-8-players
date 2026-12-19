# Retimed 8 Players - one-click setup (run through Install.bat).
# Downloads the build tools into .tools\ next to this file (nothing is installed system-wide), builds the
# mod from YOUR OWN copy of Retimed and installs it. Re-run it after a Steam update of the game.
#   Install.bat                                    # finds Retimed in your Steam libraries
#   Install.bat "E:\SteamLibrary\steamapps\common\Retimed\Windows"
param([string]$Game = "")
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = $PSScriptRoot
$t = Join-Path $root ".tools"
New-Item -ItemType Directory -Force $t | Out-Null
function Step($m) { Write-Host ""; Write-Host "== $m" -ForegroundColor Cyan }

# Pinned versions: the patch scripts expect the exact source text this ILSpy version produces.
$IlSpyVersion = "8.2.0.7535"
$PythonVersion = "3.12.10"

. (Join-Path $root "release\find-retimed.ps1")
if (-not $Game) { $Game = Find-Retimed }
if (-not $Game -or -not (Test-Path (Join-Path $Game "Retimed_Data\Managed\Assembly-CSharp.dll"))) {
  throw "Retimed was not found in your Steam libraries. Run it with the game folder, e.g.: Install.bat ""E:\SteamLibrary\steamapps\common\Retimed\Windows"""
}
if (Get-Process -Name Retimed -ErrorAction SilentlyContinue) { throw "Retimed is running. Close the game and run Install.bat again." }
Write-Host "Game: $Game"

# .NET SDK 8 (portable)
$dotnetDir = Join-Path $t "dotnet"
$dn = Join-Path $dotnetDir "dotnet.exe"
if (-not (Test-Path $dn)) {
  Step "Downloading .NET SDK 8 (one time, about 300 MB)"
  $s = Join-Path $t "dotnet-install.ps1"
  Invoke-WebRequest "https://dot.net/v1/dotnet-install.ps1" -OutFile $s -UseBasicParsing
  & $s -Channel 8.0 -InstallDir $dotnetDir -NoPath
  if (-not (Test-Path $dn)) { throw ".NET SDK download failed." }
}
$env:DOTNET_ROOT = $dotnetDir
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"

# ILSpy command line (decompiler)
$ilDir = Join-Path $t "ilspy"
$il = Join-Path $ilDir "ilspycmd.exe"
if (-not (Test-Path $il)) {
  Step "Downloading ILSpy $IlSpyVersion"
  & $dn tool install ilspycmd --version $IlSpyVersion --tool-path $ilDir | Out-Host
  if (-not (Test-Path $il)) { throw "ILSpy download failed." }
}

# Python (portable, embeddable package)
$pyDir = Join-Path $t "python"
$py = Join-Path $pyDir "python.exe"
if (-not (Test-Path $py)) {
  Step "Downloading Python $PythonVersion (portable)"
  $z = Join-Path $t "python.zip"
  Invoke-WebRequest "https://www.python.org/ftp/python/$PythonVersion/python-$PythonVersion-embed-amd64.zip" -OutFile $z -UseBasicParsing
  Expand-Archive $z $pyDir -Force
  Remove-Item $z
  if (-not (Test-Path $py)) { throw "Python download failed." }
}

Step "Building the mod from your copy of the game (takes a minute or two)"
& (Join-Path $root "build.ps1") -Game $Game -Dotnet $dn -IlSpy $il -Python $py

Step "Installing"
& (Join-Path $root "release\install.ps1") -Game $Game
Write-Host ""
Write-Host "Done! Start Retimed and go to Play > Local. Pads 5-8 press A (or X on PlayStation) to join once the 4 rooms are full." -ForegroundColor Green
