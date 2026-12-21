# Elevated: the dock, the minimize animation's source and all eight Mac apps from this folder. Log: %TEMP%\pasang3.log
$P = Split-Path $PSScriptRoot
$dst = 'C:\Program Files\Macam Mac'; $ngen = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\ngen.exe"
Start-Transcript "$env:TEMP\pasang3.log" -Force | Out-Null
try {
    $ErrorActionPreference = 'Stop'
    $apps = Get-ChildItem "$P\system-settings\out\*.exe"
    # Ask open copies to close by themselves, so that notes are saved first.
    Get-Process | Where-Object { $_.Path -like "$dst\*" } | ForEach-Object { [void]$_.CloseMainWindow(); [void]$_.WaitForExit(6000) }
    foreach ($a in $apps) { Copy-Item $a.FullName $dst -Force }
    $k = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods\local@macos-tahoe-dock'; $old = (Get-ItemProperty $k).LibraryFileName
    $name = "local@macos-tahoe-dock_1.0.0_$(Get-Random -Minimum 100000 -Maximum 999999).dll"
    Copy-Item "$P\mod.dll" "C:\ProgramData\Windhawk\Engine\Mods\64\$name"
    Set-ItemProperty $k LibraryFileName $name
    foreach ($d in 'ModsSource\local@macos-tahoe-dock.wh.cpp', 'EditorWorkspace\mod.wh.cpp') { Copy-Item "$P\macos-tahoe-dock.wh.cpp" "C:\ProgramData\Windhawk\$d" -Force }
    Copy-Item "$P\macos-minimize-animation.wh.cpp" 'C:\ProgramData\Windhawk\ModsSource\macos-minimize-animation.wh.cpp' -Force
    Stop-Process -Name explorer -Force
    "old=$old new=$name"
    foreach ($a in $apps) { & $ngen install "$dst\$($a.Name)" /nologo /silent | Out-Null; "$($a.Name) ngen $LASTEXITCODE" }
}
catch { "GAGAL: $_" }
Stop-Transcript | Out-Null
