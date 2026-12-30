param([string[]]$Only)
# Builds the apps into .\out with Windows' own C# compiler; nothing to install.
$here = $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$gac = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL"
$refs = @("$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\WPF\UIAutomationTypes.dll", "$net\WPF\UIAutomationProvider.dll", 'System.Xaml.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'Microsoft.CSharp.dll', 'System.Web.Extensions.dll', "$net\WPF\System.Printing.dll", "$net\WPF\ReachFramework.dll", "$net\WPF\System.Speech.dll")
foreach ($n in 'System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime', 'System.Threading.Tasks') { $refs += (Get-ChildItem "$gac\$n\*\$n.dll" | Select-Object -First 1).FullName }
foreach ($n in 'Windows.Devices', 'Windows.Foundation', 'Windows.UI', 'Windows.Data', 'Windows.Media', 'Windows.Graphics', 'Windows.Storage', 'Windows.ApplicationModel', 'Windows.AI', 'Windows.Networking') { $refs += "$env:WINDIR\System32\WinMetadata\$n.winmd" }
$refs = $refs | ForEach-Object { "/r:$_" }
New-Item -ItemType Directory -Force "$here\out" | Out-Null
# Name, icon, sources.
$apps = @(
    @('System Settings', 'settings', 'App.cs', 'Pages.cs', 'PagesMore.cs', 'Widgets.cs'), @('Finder', 'finder', 'Kit.cs', 'Media.cs', 'Ai.cs', 'Finder.cs', 'FinderMore.cs'),
    @('Calculator', 'calculator', 'Kit.cs', 'Calculator.cs'), @('Notes', 'notes', 'Kit.cs', 'Ai.cs', 'Perfect.cs', 'Write.cs', 'Notes.cs', 'NotesMore.cs'), @('Reminders', 'reminders', 'Kit.cs', 'Phrase.cs', 'Reminders.cs'),
    @('Calendar', 'calendar', 'Kit.cs', 'Phrase.cs', 'Calendar.cs'), @('Clock', 'clock', 'Kit.cs', 'Map.cs', 'Clock.cs'), @('Activity Monitor', 'activity', 'Kit.cs', 'Extra.cs', 'Activity.cs'),
    @('Stickies', 'stickies', 'Kit.cs', 'Extra.cs', 'Stickies.cs'), @('TextEdit', 'textedit', 'Kit.cs', 'Extra.cs', 'Ai.cs', 'Write.cs', 'TextEdit.cs'), @('Chess', 'chess', 'Kit.cs', 'Extra.cs', 'Chess.cs'),
    @('Digital Color Meter', 'colormeter', 'Kit.cs', 'Extra.cs', 'ColorMeter.cs'), @('System Information', 'sysinfo', 'Kit.cs', 'Extra.cs', 'SysInfo.cs'), @('Disk Utility', 'diskutil', 'Kit.cs', 'Extra.cs', 'DiskUtil.cs'),
    @('Console', 'console', 'Kit.cs', 'Extra.cs', 'Console.cs'), @('Font Book', 'fontbook', 'Kit.cs', 'Extra.cs', 'FontBook.cs'), @('Grapher', 'grapher', 'Kit.cs', 'Extra.cs', 'Grapher.cs'),
    @('Contacts', 'contacts', 'Kit.cs', 'Extra.cs', 'Contacts.cs'), @('Journal', 'journal', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Map.cs', 'Journal.cs'), @('Screenshot', 'screenshot', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Capture.cs', 'Screenshot.cs'),
    @('Preview', 'preview', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Preview.cs'), @('Photos', 'photos', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Photos.cs', 'PhotosMore.cs'), @('QuickTime Player', 'quicktime', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Captions.cs', 'QuickTime.cs'), @('Music', 'music', 'Kit.cs', 'Extra.cs', 'Media.cs', 'MusicNet.cs', 'MusicArt.cs', 'Tube.cs', 'Music.cs'), @('Voice Memos', 'voicememos', 'Kit.cs', 'Extra.cs', 'Media.cs', 'VoiceMemos.cs'), @('Photo Booth', 'photobooth', 'Kit.cs', 'Extra.cs', 'Media.cs', 'PhotoBooth.cs'), @('Image Capture', 'imagecapture', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ImageCapture.cs'),
    @('Weather', 'weather', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Map.cs', 'Weather.cs'), @('Freeform', 'freeform', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Perfect.cs', 'Freeform.cs'), @('Print Center', 'printcenter', 'Kit.cs', 'Extra.cs', 'Media.cs', 'PrintCenter.cs'), @('Audio MIDI Setup', 'audiomidi', 'Kit.cs', 'Extra.cs', 'Media.cs', 'AudioMidi.cs'), @('Script Editor', 'scripteditor', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ScriptEditor.cs'), @('ColorSync Utility', 'colorsync', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ColorSync.cs'), @('Face ID', 'faceid', 'Kit.cs', 'Extra.cs', 'Media.cs', 'FaceEngine.cs', 'FaceID.cs'), @('Siri', 'siri', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Ai.cs', 'Act.cs', 'Talk.cs', 'Siri.cs'), @('Shortcuts', 'shortcuts', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Ai.cs', 'Act.cs', 'Shortcuts.cs', 'Watch.cs'), @('Safari', 'safari', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Ai.cs', 'Act.cs', 'Talk.cs', 'SafariJs.cs', 'SafariMore.cs','SafariBar.cs','SafariStart.cs','SafariSet.cs', 'SafariLogo.cs', 'Notify.cs', 'Safari.cs'))
foreach ($a in $apps | Where-Object { -not $Only -or $Only -contains $_[0] }) {
    $n = $a[0]; $src = @('Ui.cs', 'Emblem.cs', 'Sys.cs', 'Shell.cs') + $a[2..($a.Count - 1)] | ForEach-Object { "$here\$_" }
    if ($src | Where-Object { -not (Test-Path $_) }) { "missing sources for $n"; continue }
    $web = @()
    if ($n -in 'Music', 'Safari') {
        # Microsoft's web view library (BSD licence), a fixed version from nuget.org, for YouTube Music.
        $lib = "$here\lib"; $dlls = 'lib/net462/Microsoft.Web.WebView2.Core.dll', 'lib/net462/Microsoft.Web.WebView2.Wpf.dll', 'runtimes/win-x64/native/WebView2Loader.dll'
        if ($dlls | Where-Object { -not (Test-Path "$lib\$(Split-Path $_ -Leaf)") }) {
            New-Item -ItemType Directory -Force $lib | Out-Null; $z = "$lib\webview2.zip"; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
            Invoke-WebRequest 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/1.0.4443.33' -OutFile $z -UseBasicParsing
            if ((Get-FileHash $z).Hash -ne 'A570CB0767DB31C525040C4F889AA32CEDBD71FF92D5FC2E0E98B85F9530D44B') { Remove-Item $z; throw 'WebView2 download does not match' }
            Add-Type -AssemblyName System.IO.Compression.FileSystem; $a_ = [IO.Compression.ZipFile]::OpenRead($z)
            try { foreach ($d in $dlls) { [IO.Compression.ZipFileExtensions]::ExtractToFile($a_.GetEntry($d), "$lib\$(Split-Path $d -Leaf)", $true) } } finally { $a_.Dispose() }; Remove-Item $z
        }
        Copy-Item "$lib\*.dll" "$here\out" -Force; $web = "/r:$lib\Microsoft.Web.WebView2.Core.dll", "/r:$lib\Microsoft.Web.WebView2.Wpf.dll"
    }
    if ($n -eq 'Face ID') {
        # Two models, fixed versions: YuNet of the OpenCV Zoo (MIT) and AuraFace of fal (Apache 2.0, 261 MB).
        $zoo = 'https://github.com/opencv/opencv_zoo/raw/main/models'; New-Item -ItemType Directory -Force "$here\lib\face", "$here\out\face" | Out-Null; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
        foreach ($m in @('yunet', "$zoo/face_detection_yunet/face_detection_yunet_2023mar.onnx", '8F2383E4DD3CFBB4553EA8718107FC0423210DC964F9F4280604804ED2552FA4'), @('auraface', 'https://huggingface.co/fal/AuraFace-v1/resolve/af6d057c9b0ec4071d4c49c80e3539258798b609/glintr100.onnx', 'A7933EA5330113B01C9B60351D8F4C33003F145D8470AC5F0E52EE2EFFE25C60')) {
            $f = "$here\lib\face\$($m[0]).onnx"; if (-not (Test-Path $f)) { Invoke-WebRequest $m[1] -OutFile $f -UseBasicParsing }
            if ((Get-FileHash $f).Hash -ne $m[2]) { Remove-Item $f; throw "$($m[0]) does not match" }; Copy-Item $f "$here\out\face" -Force
        }
    }
    & "$net\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 /nowarn:0649,1701 "/win32icon:$here\ico\$($a[1]).ico" "/win32manifest:$here\app.manifest" "/out:$here\out\$n.exe" "/resource:$here\Theme.xaml,Theme.xaml" $refs $web $src
}
