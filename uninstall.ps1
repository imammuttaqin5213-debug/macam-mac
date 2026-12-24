# Removes Macam Mac: the six mods, the apps in Program Files\Macam Mac with their shortcuts and file types, and turns the
# catalog copies of the two mods back on if you have them. Windhawk itself stays.
#   irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/uninstall.ps1 | iex
$ErrorActionPreference = 'Stop'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    $me = "$env:TEMP\macam-mac-uninstall.ps1"
    if ($PSCommandPath) { Copy-Item $PSCommandPath $me -Force } else { Invoke-WebRequest 'https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/uninstall.ps1' -OutFile $me -UseBasicParsing }
    Write-Host 'Macam Mac: Windows asks for permission. Click Yes.'
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$me`""
    return
}
try {
    $reg = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods'; $data = "$env:ProgramData\Windhawk"
    foreach ($id in 'local@macos-tahoe-dock', 'local@finder-file-picker', 'local@macos-minimize-animation-macam', 'local@translucent-windows-macam', 'local@windows-11-taskbar-styler-macam', 'local@windows-11-notification-center-styler-macam') {
        if (Test-Path "$reg\$id") { Set-ItemProperty "$reg\$id" Disabled 1 }
    }
    Stop-Process -Name explorer -Force; Start-Sleep 3
    foreach ($id in 'local@macos-tahoe-dock', 'local@finder-file-picker', 'local@macos-minimize-animation-macam', 'local@translucent-windows-macam', 'local@windows-11-taskbar-styler-macam', 'local@windows-11-notification-center-styler-macam') {
        Remove-Item "$reg\$id" -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item "$data\ModsSource\$id.wh.cpp" -Force -ErrorAction SilentlyContinue
        foreach ($b in '64', '32') { Get-ChildItem "$data\Engine\Mods\$b\${id}_*.dll" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue }
    }
    foreach ($m in 'macos-minimize-animation', 'translucent-windows') { if (Test-Path "$reg\$m") { Set-ItemProperty "$reg\$m" Disabled 0 } }
    $dst = "$env:ProgramFiles\Macam Mac"
    Get-Process | Where-Object { $_.Path -like "$dst\*" } | ForEach-Object { [void]$_.CloseMainWindow(); [void]$_.WaitForExit(6000) }
    Remove-Item $dst -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Macam Mac" -Recurse -Force -ErrorAction SilentlyContinue
    $cap = 'HKLM:\SOFTWARE\MacamMac\Capabilities'
    foreach ($a in Get-ChildItem $cap -ErrorAction SilentlyContinue) {
        $n = $a.PSChildName; $id = 'MacamMac.' + ($n -replace ' ', '')
        foreach ($x in (Get-Item "$cap\$n\FileAssociations").Property) { Remove-ItemProperty "HKLM:\SOFTWARE\Classes\$x\OpenWithProgids" $id -ErrorAction SilentlyContinue }
        Remove-Item "HKLM:\SOFTWARE\Classes\$id" -Recurse -Force -ErrorAction SilentlyContinue; Remove-ItemProperty 'HKLM:\SOFTWARE\RegisteredApplications' "Macam Mac $n" -ErrorAction SilentlyContinue
    }
    Remove-Item 'HKLM:\SOFTWARE\MacamMac' -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "`nMacam Mac is removed. A DLL still in use goes away after a restart. Your Mac app settings stay in HKCU\Software\MacamMac." -ForegroundColor Green
}
catch { Write-Host "`nFAILED: $_" -ForegroundColor Red }
Read-Host 'Press Enter to close'
