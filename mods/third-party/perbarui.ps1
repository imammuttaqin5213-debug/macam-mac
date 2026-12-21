# Updates our two copies of the catalog mods: takes the newest official source,
# puts our changes in again, builds for 64-bit and 32-bit apps and installs.
# Run it from this folder; the install step asks for administrator permission.
$ErrorActionPreference = 'Stop'; $H = $PSScriptRoot
$E = 'C:\Program Files\Windhawk\Engine\1.7.3_1'; $cc = 'C:\Program Files\Windhawk\Compiler\bin\clang++.exe'
$py = "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe"; if (-not (Test-Path $py)) { $py = 'python' }
New-Item -ItemType Directory -Force "$H\out" | Out-Null
foreach ($m in 'macos-minimize-animation', 'translucent-windows') {
    if (-not $args.Contains('--local')) {
        Invoke-WebRequest "https://raw.githubusercontent.com/ramensoftware/windhawk-mods/main/mods/$m.wh.cpp" -OutFile "$H\out\$m.official.wh.cpp" -UseBasicParsing
    }
    & $py "$H\tambalan.py" $m "$H\out\$m.official.wh.cpp" "$H\$m-macam.wh.cpp"; if ($LASTEXITCODE) { throw "patch failed for $m" }
}
$jobs = foreach ($m in 'macos-minimize-animation', 'translucent-windows') {
    $src = Get-Content "$H\$m-macam.wh.cpp" -Raw
    $ver = [regex]::Match($src, '@version +(\S+)').Groups[1].Value; $libs = [regex]::Match($src, '@compilerOptions +([^\r\n]+)').Groups[1].Value
    Set-Content "$H\out\$m.version" $ver
    foreach ($b in '64', '32') {
        $cpu = if ($b -eq '64') { 'x86_64' } else { 'i686' }; $dll = "$H\out\$m-$b.dll"; Remove-Item $dll -ErrorAction SilentlyContinue
        $a = "-std=c++23 -O2 -shared -target $cpu-w64-mingw32 -DUNICODE -D_UNICODE -DWINVER=0x0A00 -D_WIN32_WINNT=0x0A00 -D_WIN32_IE=0x0A00 -DNTDDI_VERSION=0x0A000008 -D__USE_MINGW_ANSI_STDIO=0 -DWH_MOD -DWH_MOD_ID=L\`"local@$m-macam\`" -DWH_MOD_VERSION=L\`"$ver\`" -I`"$E\include`" -include windhawk_api.h `"$H\$m-macam.wh.cpp`" `"$E\$b\windhawk.lib`" $libs -o `"$dll`""
        Start-Process $cc -ArgumentList $a -NoNewWindow -PassThru -RedirectStandardError "$dll.log"
    }
}
$jobs | Wait-Process
$bad = Get-ChildItem "$H\out\*.dll.log" | Where-Object { Select-String $_ -Pattern ' error' -Quiet }
if ($bad -or (Get-ChildItem "$H\out\*-??.dll").Count -ne 4) { Get-Content $bad | Select-Object -First 20; throw 'build failed: nothing was installed' }
if ($args.Contains('--build-only')) { 'built'; return }
$p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$H\pasang.ps1`""
Get-Content "$env:TEMP\pasang-mod-macam.log" | Where-Object { $_ -notmatch '^\*|^$|transcript|^Start time|^End time|^Username|^RunAs|^Configuration|^Machine|^Host Application|^Process ID|^PS|^Build|^CLR|^WSMan|^Serialization' }
