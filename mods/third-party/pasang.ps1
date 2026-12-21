# Elevated: installs the two built copies as their own mods (local@<id>-macam), with the
# settings of the catalog mods, and switches the catalog mods off. Log: %TEMP%\pasang-mod-macam.log
$H = $PSScriptRoot; $mods = 'C:\ProgramData\Windhawk\Engine\Mods'; $reg = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods'
Start-Transcript "$env:TEMP\pasang-mod-macam.log" -Force | Out-Null
try {
    $ErrorActionPreference = 'Stop'
    foreach ($m in 'macos-minimize-animation', 'translucent-windows') {
        $id = "local@$m-macam"; $k = "$reg\$id"; $ver = (Get-Content "$H\out\$m.version").Trim()
        if (-not (Test-Path $k)) {
            # First time: start from the catalog mod's settings and filters.
            & reg.exe copy "HKLM\SOFTWARE\Windhawk\Engine\Mods\$m" "HKLM\SOFTWARE\Windhawk\Engine\Mods\$id" /s /f | Out-Null; if ($LASTEXITCODE) { throw "reg copy $m" }
            Remove-ItemProperty $k LibraryFileName -ErrorAction SilentlyContinue
        }
        $old = (Get-ItemProperty $k -ErrorAction SilentlyContinue).LibraryFileName
        $name = "${id}_${ver}_$(Get-Random -Minimum 100000 -Maximum 999999).dll"
        foreach ($b in '64', '32') { Copy-Item "$H\out\$m-$b.dll" "$mods\$b\$name" }
        Copy-Item "$H\$m-macam.wh.cpp" "C:\ProgramData\Windhawk\ModsSource\$id.wh.cpp" -Force
        Set-ItemProperty $k Version $ver; Set-ItemProperty $k Disabled 0; Set-ItemProperty $k LibraryFileName $name
        if (Test-Path "$reg\$m") { Set-ItemProperty "$reg\$m" Disabled 1 }
        # The build before stays one round, for going back; older ones go.
        Get-ChildItem "$mods\64\${id}_*.dll", "$mods\32\${id}_*.dll" | Where-Object { $_.Name -ne $name -and $_.Name -ne $old } | ForEach-Object { try { Remove-Item $_.FullName -Force } catch { } }
        "$id $ver old=$old new=$name"
    }
}
catch { "GAGAL: $_" }
Stop-Transcript | Out-Null
