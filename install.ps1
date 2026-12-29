# Macam Mac installer: Windhawk (if missing), the dock mod, the 37 Mac apps, the Finder
# file picker, the pop-up colours and the two patched catalog mods. Double-click Install.cmd, or run in PowerShell:
#   irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/install.ps1 | iex
# It asks for administrator permission once. Running it again updates and keeps your settings.
param([string]$Src, [switch]$Quiet)
$ErrorActionPreference = 'Stop'
$raw = 'https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main'
if (-not $Src -and $PSScriptRoot -and (Test-Path "$PSScriptRoot\apps\build.ps1")) { $Src = $PSScriptRoot }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    $me = "$env:TEMP\macam-mac-install.ps1"
    if ($PSCommandPath) { Copy-Item $PSCommandPath $me -Force } else { Invoke-WebRequest "$raw/install.ps1" -OutFile $me -UseBasicParsing }
    $arg = "-NoProfile -ExecutionPolicy Bypass -File `"$me`""; if ($Src) { $arg += " -Src `"$Src`"" }
    Write-Host 'Macam Mac: Windows asks for permission. Click Yes.'
    Start-Process powershell.exe -Verb RunAs -ArgumentList $arg
    return
}

function Step($t) { Write-Host "`n== $t" -ForegroundColor Cyan }
try {
    # 1. Windhawk
    $wh = "$env:ProgramFiles\Windhawk"
    if (-not (Test-Path "$wh\windhawk.exe")) {
        Step 'Installing Windhawk (windhawk.net)'
        winget install --id RamenSoftware.Windhawk -e --silent --accept-source-agreements --accept-package-agreements
        if (-not (Test-Path "$wh\windhawk.exe")) { throw 'Windhawk did not install. Install it from https://windhawk.net, then run this again.' }
    }
    $E = Get-ChildItem "$wh\Engine" -Directory | Where-Object { Test-Path "$($_.FullName)\64\windhawk.lib" } | Sort-Object LastWriteTime | Select-Object -Last 1
    $cc = "$wh\Compiler\bin\clang++.exe"
    if (-not $E -or -not (Test-Path $cc)) { throw 'Windhawk has no compiler here. Open Windhawk once, then run this again.' }
    $E = $E.FullName; $data = "$env:ProgramData\Windhawk"; $reg = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods'

    # 2. The source
    if (-not $Src) {
        Step 'Downloading Macam Mac'
        $tmp = "$env:TEMP\macam-mac-src"; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
        Invoke-WebRequest 'https://github.com/imammuttaqin5213-debug/macam-mac/archive/refs/heads/main.zip' -OutFile "$tmp.zip" -UseBasicParsing
        Expand-Archive "$tmp.zip" $tmp -Force; $Src = (Get-ChildItem $tmp -Directory | Select-Object -First 1).FullName
    }
    $out = "$Src\build"; New-Item -ItemType Directory -Force $out | Out-Null

    function Build-Mod($id, $file, $bits) {
        $s = Get-Content $file -Raw
        $ver = [regex]::Match($s, '@version +(\S+)').Groups[1].Value
        $libs = [regex]::Match($s, '@compilerOptions +([^\r\n]+)').Groups[1].Value -split ' ' | Where-Object { $_ }
        $jobs = foreach ($b in $bits) {
            $cpu = if ($b -eq '64') { 'x86_64' } else { 'i686' }
            $a = @('-std=c++23', '-O2', '-shared', '-Wl,--export-all-symbols', '-target', "$cpu-w64-mingw32", '-DUNICODE', '-D_UNICODE', '-DWINVER=0x0A00', '-D_WIN32_WINNT=0x0A00',
                '-D_WIN32_IE=0x0A00', '-DNTDDI_VERSION=0x0A000008', '-D__USE_MINGW_ANSI_STDIO=0', '-DWH_MOD', "-DWH_MOD_ID=L\`"$id\`"", "-DWH_MOD_VERSION=L\`"$ver\`"",
                '-include', 'windhawk_api.h', "`"$file`"", "`"$E\$b\windhawk.lib`"") + $libs + @('-o', "`"$out\$id-$b.dll`"")
            Remove-Item "$out\$id-$b.dll" -ErrorAction SilentlyContinue
            Start-Process $cc -ArgumentList $a -NoNewWindow -PassThru -RedirectStandardError "$out\$id-$b.log"
        }
        $jobs | Wait-Process
        foreach ($b in $bits) { if (-not (Test-Path "$out\$id-$b.dll")) { Get-Content "$out\$id-$b.log" | Select-Object -First 15; throw "Building $id failed" } }
        return $ver
    }

    # Installs a built mod. A key that already exists keeps its include, exclude and settings.
    function Register-Mod($id, $file, $bits, $ver, $arch, $extra, $settings) {
        $s = Get-Content $file -Raw
        $k = "$reg\$id"; $new = -not (Test-Path $k)
        $name = "${id}_${ver}_$(Get-Random -Minimum 100000 -Maximum 999999).dll"
        foreach ($b in $bits) {
            New-Item -ItemType Directory -Force "$data\Engine\Mods\$b" | Out-Null
            Get-ChildItem "$data\Engine\Mods\$b\${id}_*.dll" -ErrorAction SilentlyContinue | Remove-Item -ErrorAction SilentlyContinue
            Copy-Item "$out\$id-$b.dll" "$data\Engine\Mods\$b\$name"
        }
        New-Item -ItemType Directory -Force "$data\ModsSource" | Out-Null; Copy-Item $file "$data\ModsSource\$id.wh.cpp" -Force
        New-Item $k -Force:$new -ErrorAction SilentlyContinue | Out-Null
        if ($new) {
            $inc = ([regex]::Matches($s, '// @include +(\S+)') | ForEach-Object { $_.Groups[1].Value }) -join '|'
            $exc = ([regex]::Matches($s, '// @exclude +(\S+)') | ForEach-Object { $_.Groups[1].Value }) -join '|'
            $v = @{ Include = $inc; Exclude = $exc; Architecture = $arch; LoggingEnabled = 0 } + $extra
            foreach ($n in $v.Keys) { New-ItemProperty $k $n -Value $v[$n] -PropertyType ($(if ($v[$n] -is [int]) { 'DWord' } else { 'String' })) -Force | Out-Null }
        }
        New-ItemProperty $k Version -Value $ver -PropertyType String -Force | Out-Null
        New-ItemProperty $k Disabled -Value 0 -PropertyType DWord -Force | Out-Null
        New-ItemProperty $k LibraryFileName -Value $name -PropertyType String -Force | Out-Null
        if (-not (Test-Path "$k\Settings")) { New-Item "$k\Settings" | Out-Null }
        $have = (Get-Item "$k\Settings").GetValueNames()
        foreach ($n in $settings.Keys) { if ($have -notcontains $n) { New-ItemProperty "$k\Settings" $n -Value $settings[$n] -PropertyType ($(if ($settings[$n] -is [int]) { 'DWord' } else { 'String' })) | Out-Null } }
        Write-Host "   $id $ver installed"
    }

    # 3. The apps
    Step 'Building the Mac apps'
    & "$Src\apps\build.ps1" | Where-Object { $_ -notmatch 'CS0618' }
    $dst = "$env:ProgramFiles\Macam Mac"; New-Item -ItemType Directory -Force "$dst\icons" | Out-Null
    $apps = Get-ChildItem "$Src\apps\out\*.exe"; if ($apps.Count -lt 37) { throw "Building the apps failed: $($apps.Count) of 37" }
    Get-Process | Where-Object { $_.Path -like "$dst\*" } | ForEach-Object { [void]$_.CloseMainWindow(); [void]$_.WaitForExit(6000) }
    $apps | Copy-Item -Destination $dst -Force
    Copy-Item "$Src\apps\out\*.dll" $dst -Force   # Microsoft's web view, for Safari and for YouTube Music in Music.
    New-Item -ItemType Directory -Force "$dst\face" | Out-Null; Copy-Item "$Src\apps\out\face\*.onnx" "$dst\face" -Force   # The two models of Face ID.
    Copy-Item "$Src\icons\*.png", "$Src\icons\map.txt" "$dst\icons" -Force
    foreach ($d in 'dark', 'clear', 'tinted') { Copy-Item "$Src\icons\$d" "$dst\icons" -Recurse -Force }
    # Shortcuts, so that Start, search and Launchpad find them.
    $menu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Macam Mac"; New-Item -ItemType Directory -Force $menu | Out-Null; $sh = New-Object -ComObject WScript.Shell
    foreach ($a in $apps) { $l = $sh.CreateShortcut("$menu\$($a.BaseName).lnk"); $l.TargetPath = "$dst\$($a.Name)"; $l.WorkingDirectory = $dst; $l.Save() }
    # File types, for "Open with" and Settings > Apps > Default apps. Nothing becomes the default by itself.
    $types = @{
        'Calendar' = '.ics'; 'Preview' = '.pdf .jpg .jpeg .png .gif .bmp .tif .tiff .heic .webp .jfif .ico'; 'Photos' = '.jpg .jpeg .png .heic'
        'QuickTime Player' = '.mp4 .m4v .mov .wmv .avi .mkv .webm .3gp .mpg .mpeg'; 'Music' = '.mp3 .m4a .aac .wav .wma .flac .ogg .opus'
        'TextEdit' = '.txt .rtf .log .md'; 'Contacts' = '.vcf'; 'Font Book' = '.ttf .otf'; 'Script Editor' = '.ps1 .vbs .js .cmd .bat'
    }
    $soft = 'HKLM:\SOFTWARE'
    foreach ($a in $types.Keys) {
        $id = 'MacamMac.' + ($a -replace ' ', ''); $cap = "$soft\MacamMac\Capabilities\$a"
        # -Force on a key that exists would empty it, so a key is only made when it is missing.
        foreach ($k in "$soft\Classes\$id\shell\open\command", "$soft\Classes\$id\DefaultIcon", "$cap\FileAssociations") { if (-not (Test-Path $k)) { New-Item $k -Force | Out-Null } }
        Set-ItemProperty "$soft\Classes\$id" '(default)' "$a document"; Set-ItemProperty "$soft\Classes\$id\DefaultIcon" '(default)' "`"$dst\$a.exe`",0"
        Set-ItemProperty "$soft\Classes\$id\shell\open\command" '(default)' "`"$dst\$a.exe`" `"%1`""
        Set-ItemProperty $cap ApplicationName $a; Set-ItemProperty $cap ApplicationDescription "Macam Mac $a"
        foreach ($x in $types[$a] -split ' ') {
            Set-ItemProperty "$cap\FileAssociations" $x $id; $k = "$soft\Classes\$x\OpenWithProgids"; if (-not (Test-Path $k)) { New-Item $k -Force | Out-Null }
            New-ItemProperty $k $id -Value '' -PropertyType String -Force | Out-Null
        }
        Set-ItemProperty "$soft\RegisteredApplications" "Macam Mac $a" "Software\MacamMac\Capabilities\$a"
    }
    Write-Host "   $($apps.Count) apps in $dst"

    # 4. The dock mod
    Step 'Building the dock mod'
    $f = "$Src\mods\macos-tahoe-dock.wh.cpp"; $ver = Build-Mod 'local@macos-tahoe-dock' $f @('64')
    Register-Mod 'local@macos-tahoe-dock' $f @('64') $ver 'x86-64' @{} @{}

    # Open and upload dialogs show our Finder.
    Step 'Building the Finder file picker'
    $f = "$Src\mods\finder-file-picker.wh.cpp"; $ver = Build-Mod 'local@finder-file-picker' $f @('64', '32')
    Register-Mod 'local@finder-file-picker' $f @('64', '32') $ver '' @{} @{}

    # 5. The two catalog mods with our changes (needs Python; skipped without it)
    $py = Get-Command python, py -ErrorAction SilentlyContinue | Where-Object { $_.Source -notlike '*WindowsApps*' } | Select-Object -First 1
    if ($py) {
        Step 'Building the genie animation and translucent windows'
        foreach ($m in 'macos-minimize-animation', 'translucent-windows') {
            $o = "$out\$m.official.wh.cpp"; $p = "$out\$m-macam.wh.cpp"; $id = "local@$m-macam"
            Invoke-WebRequest "https://raw.githubusercontent.com/ramensoftware/windhawk-mods/main/mods/$m.wh.cpp" -OutFile $o -UseBasicParsing
            & $py.Source -I "$Src\mods\third-party\tambalan.py" $m $o $p | Out-Null
            if ($LASTEXITCODE) { Write-Host "   $m changed upstream; skipped" -ForegroundColor Yellow; continue }
            $ver = Build-Mod $id $p @('64', '32')
            $extra = if ($m -eq 'translucent-windows') { @{ ExcludeCustom = "$env:ProgramFiles\Macam Mac\*" } } else { @{} }
            $set = if ($m -eq 'macos-minimize-animation') { @{ launch_animation = 1; close_animation = 1 } } else { @{} }
            Register-Mod $id $p @('64', '32') $ver '' $extra $set
            if (Test-Path "$reg\$m") { Set-ItemProperty "$reg\$m" Disabled 1 }  # The catalog copy would play twice.
        }
    } else { Write-Host "`nPython is not installed, so the genie animation and translucent windows were skipped. Install Python from python.org and run this again to add them." -ForegroundColor Yellow }

    # 6. Windows' own pop-ups (volume, quick settings, notifications, menus) in the colours of our widgets. The two styler
    # mods by m417z come from a fixed commit of the official catalog, because our small change must fit the source.
    Step 'Building the pop-up colours'
    . "$Src\mods\popup-colors.ps1"
    foreach ($m in 'windows-11-taskbar-styler', 'windows-11-notification-center-styler') {
        if ((Test-Path "$reg\$m") -and (Get-ItemProperty "$reg\$m").Disabled -ne 1) { Write-Host "   You already use $m; yours stays as it is." -ForegroundColor Yellow; continue }
        $id = "local@$m-macam"; $p = "$out\$m-macam.wh.cpp"
        Invoke-WebRequest "https://raw.githubusercontent.com/ramensoftware/windhawk-mods/91c4955075753f2e2020f8d9928b10ffb0f38ed6/mods/$m.wh.cpp" -OutFile $p -UseBasicParsing
        if ($m -like '*taskbar*') {
            # EnumWindows leaves out the volume and brightness window; FindWindowEx returns it.
            $t = [IO.File]::ReadAllText($p) -replace "`r`n", "`n"; $at = "    return hWnds;`n}`n`nHWND FindCurrentProcessTaskbarWnd() {"
            if (-not $t.Contains($at)) { throw "$m does not have the expected source" }
            [IO.File]::WriteAllText($p, $t.Replace($at, [IO.File]::ReadAllText("$Src\mods\third-party\volume-window.txt").Replace("`r`n", "`n") + "`n" + $at))
        }
        [IO.File]::WriteAllText($p, (Add-ThemeColors ([IO.File]::ReadAllText($p)) ([IO.File]::ReadAllText("$Src\mods\third-party\theme-colors.txt"))))
        if (Test-Path "$reg\$id\Settings") { Remove-Item "$reg\$id\Settings" -Recurse }  # Our own styles of an older version.
        $ver = Build-Mod $id $p @('64'); Register-Mod $id $p @('64') $ver 'x86-64' @{} (Get-PopupSettings $m)
    }

    # 7. Done
    Step 'Restarting the desktop'
    Stop-Process -Name explorer -Force
    $ngen = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\ngen.exe"
    foreach ($a in $apps) { & $ngen install "$dst\$($a.Name)" /nologo /silent | Out-Null }
    Write-Host "`nMacam Mac is installed. To remove it: irm $raw/uninstall.ps1 | iex" -ForegroundColor Green
}
catch { Write-Host "`nFAILED: $_" -ForegroundColor Red }
if (-not $Quiet) { Read-Host "Press Enter to close" }
