# Finds Retimed's Windows folder in any Steam library.
function Find-Retimed {
  $libs = @()
  foreach ($k in "HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam") {
    try {
      $p = (Get-ItemProperty $k -ErrorAction Stop)
      if ($p.SteamPath) { $libs += $p.SteamPath }
      if ($p.InstallPath) { $libs += $p.InstallPath }
    } catch {}
  }
  foreach ($s in @($libs)) {
    $vdf = Join-Path $s "steamapps\libraryfolders.vdf"
    if (Test-Path $vdf) {
      foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += $m.Groups[1].Value.Replace("\\", "\") }
    }
  }
  foreach ($l in ($libs | Select-Object -Unique)) {
    $g = Join-Path $l "steamapps\common\Retimed\Windows"
    if (Test-Path (Join-Path $g "Retimed_Data\Managed\Assembly-CSharp.dll")) { return $g }
  }
  return ""
}
