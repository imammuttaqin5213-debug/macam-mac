param([string[]]$Only)
# Builds the apps into .\out with Windows' own C# compiler; nothing to install.
$here = $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$gac = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL"
$refs = @("$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\WPF\UIAutomationTypes.dll", "$net\WPF\UIAutomationProvider.dll", 'System.Xaml.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'Microsoft.CSharp.dll', 'System.Web.Extensions.dll', "$net\WPF\System.Printing.dll", "$net\WPF\ReachFramework.dll", "$net\WPF\System.Speech.dll")
foreach ($n in 'System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime', 'System.Threading.Tasks') { $refs += (Get-ChildItem "$gac\$n\*\$n.dll" | Select-Object -First 1).FullName }
foreach ($n in 'Windows.Devices', 'Windows.Foundation', 'Windows.UI', 'Windows.Data', 'Windows.Media', 'Windows.Graphics', 'Windows.Storage', 'Windows.ApplicationModel') { $refs += "$env:WINDIR\System32\WinMetadata\$n.winmd" }
$refs = $refs | ForEach-Object { "/r:$_" }
New-Item -ItemType Directory -Force "$here\out" | Out-Null
# Name, icon, sources.
$apps = @(
    @('System Settings', 'settings', 'App.cs', 'Pages.cs'), @('Finder', 'finder', 'Finder.cs'),
    @('Calculator', 'calculator', 'Kit.cs', 'Calculator.cs'), @('Notes', 'notes', 'Kit.cs', 'Notes.cs'), @('Reminders', 'reminders', 'Kit.cs', 'Reminders.cs'),
    @('Calendar', 'calendar', 'Kit.cs', 'Calendar.cs'), @('Clock', 'clock', 'Kit.cs', 'Map.cs', 'Clock.cs'), @('Activity Monitor', 'activity', 'Kit.cs', 'Extra.cs', 'Activity.cs'),
    @('Stickies', 'stickies', 'Kit.cs', 'Extra.cs', 'Stickies.cs'), @('TextEdit', 'textedit', 'Kit.cs', 'Extra.cs', 'TextEdit.cs'), @('Chess', 'chess', 'Kit.cs', 'Extra.cs', 'Chess.cs'),
    @('Digital Color Meter', 'colormeter', 'Kit.cs', 'Extra.cs', 'ColorMeter.cs'), @('System Information', 'sysinfo', 'Kit.cs', 'Extra.cs', 'SysInfo.cs'), @('Disk Utility', 'diskutil', 'Kit.cs', 'Extra.cs', 'DiskUtil.cs'),
    @('Console', 'console', 'Kit.cs', 'Extra.cs', 'Console.cs'), @('Font Book', 'fontbook', 'Kit.cs', 'Extra.cs', 'FontBook.cs'), @('Grapher', 'grapher', 'Kit.cs', 'Extra.cs', 'Grapher.cs'),
    @('Contacts', 'contacts', 'Kit.cs', 'Extra.cs', 'Contacts.cs'), @('Journal', 'journal', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Map.cs', 'Journal.cs'), @('Screenshot', 'screenshot', 'Kit.cs', 'Extra.cs', 'Screenshot.cs'),
    @('Preview', 'preview', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Preview.cs'), @('Photos', 'photos', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Photos.cs'), @('QuickTime Player', 'quicktime', 'Kit.cs', 'Extra.cs', 'Media.cs', 'QuickTime.cs'), @('Music', 'music', 'Kit.cs', 'Extra.cs', 'Media.cs', 'MusicNet.cs', 'Music.cs'), @('Voice Memos', 'voicememos', 'Kit.cs', 'Extra.cs', 'Media.cs', 'VoiceMemos.cs'), @('Photo Booth', 'photobooth', 'Kit.cs', 'Extra.cs', 'Media.cs', 'PhotoBooth.cs'), @('Image Capture', 'imagecapture', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ImageCapture.cs'),
    @('Weather', 'weather', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Map.cs', 'Weather.cs'), @('Freeform', 'freeform', 'Kit.cs', 'Extra.cs', 'Media.cs', 'Freeform.cs'), @('Print Center', 'printcenter', 'Kit.cs', 'Extra.cs', 'Media.cs', 'PrintCenter.cs'), @('Audio MIDI Setup', 'audiomidi', 'Kit.cs', 'Extra.cs', 'Media.cs', 'AudioMidi.cs'), @('Script Editor', 'scripteditor', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ScriptEditor.cs'), @('ColorSync Utility', 'colorsync', 'Kit.cs', 'Extra.cs', 'Media.cs', 'ColorSync.cs'))
foreach ($a in $apps | Where-Object { -not $Only -or $Only -contains $_[0] }) {
    $n = $a[0]; $src = @('Ui.cs', 'Sys.cs', 'Shell.cs') + $a[2..($a.Count - 1)] | ForEach-Object { "$here\$_" }
    if ($src | Where-Object { -not (Test-Path $_) }) { "missing sources for $n"; continue }
    & "$net\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 /nowarn:0649,1701 "/win32icon:$here\ico\$($a[1]).ico" "/win32manifest:$here\app.manifest" "/out:$here\out\$n.exe" "/resource:$here\Theme.xaml,Theme.xaml" $refs $src
}
