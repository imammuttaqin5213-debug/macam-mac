# Elevated: everything pasang3.ps1 installs, the patched third-party mods for 64-bit and
# 32-bit apps, open and close animations, new icons, and old dock DLLs removed. Log: %TEMP%\pasang4.log
$P = Split-Path $PSScriptRoot
& "$PSScriptRoot\pasang3.ps1"
Start-Transcript "$env:TEMP\pasang4.log" -Force | Out-Null
try {
    $ErrorActionPreference = 'Stop'
    foreach ($d in 'dark', 'clear', 'tinted') { Copy-Item "$P\system-settings\out\icons\$d\*.png" "C:\Program Files\Macam Mac\icons\$d" -Force }
    $mods = 'C:\ProgramData\Windhawk\Engine\Mods'; $reg = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods'
    foreach ($m in 'macos-minimize-animation', 'translucent-windows') {
        $old = (Get-ItemProperty "$reg\$m").LibraryFileName; $ver = (Get-ItemProperty "$reg\$m").Version
        $name = "${m}_${ver}_$(Get-Random -Minimum 100000 -Maximum 999999).dll"
        foreach ($b in '64', '32') { Copy-Item "$P\out-mod\$m-$b.dll" "$mods\$b\$name" }
        Copy-Item "$P\$m.wh.cpp" "C:\ProgramData\Windhawk\ModsSource\$m.wh.cpp" -Force
        if ($m -like '*animation') { foreach ($s in 'launch_animation', 'close_animation') { Set-ItemProperty "$reg\$m\Settings" $s 1 } }
        Set-ItemProperty "$reg\$m" LibraryFileName $name
        "$(Get-Date -Format s) $m $old -> $name" | Add-Content "$PSScriptRoot\dll-pihak-ketiga.txt" -Encoding utf8
        "$m old=$old new=$name"
    }
    # The dock's own old builds: keep the one in use, the newest three and the first one, for going back.
    $k = "$reg\local@macos-tahoe-dock"; $keep = @((Get-ItemProperty $k).LibraryFileName, (Get-Content "$PSScriptRoot\dll-lama.txt").Trim())
    $all = Get-ChildItem "$mods\64\local@macos-tahoe-dock_*.dll" | Sort-Object CreationTime -Descending
    $keep += $all | Select-Object -First 3 | ForEach-Object Name
    $n = 0; $mb = 0
    foreach ($f in $all | Where-Object { $keep -notcontains $_.Name }) { try { Remove-Item $f.FullName -Force; $n++; $mb += $f.Length / 1MB } catch { "in use: $($f.Name)" } }
    "deleted $n files, $([int]$mb) MB"
}
catch { "GAGAL: $_" }
Stop-Transcript | Out-Null
