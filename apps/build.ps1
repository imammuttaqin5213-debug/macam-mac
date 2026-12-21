param([string[]]$Only)
# Builds the apps into .\out with Windows' own C# compiler; nothing to install.
$here = $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$gac = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL"
$refs = @("$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\WPF\UIAutomationTypes.dll", "$net\WPF\UIAutomationProvider.dll", 'System.Xaml.dll', 'System.Management.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'Microsoft.CSharp.dll')
foreach ($n in 'System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime', 'System.Threading.Tasks') { $refs += (Get-ChildItem "$gac\$n\*\$n.dll" | Select-Object -First 1).FullName }
foreach ($n in 'Windows.Devices', 'Windows.Foundation', 'Windows.UI', 'Windows.Data') { $refs += "$env:WINDIR\System32\WinMetadata\$n.winmd" }
$refs = $refs | ForEach-Object { "/r:$_" }
New-Item -ItemType Directory -Force "$here\out" | Out-Null
# Name, icon, sources.
$apps = @(
    @('System Settings', 'settings', 'App.cs', 'Pages.cs'), @('Finder', 'finder', 'Finder.cs'),
    @('Calculator', 'calculator', 'Kit.cs', 'Calculator.cs'), @('Notes', 'notes', 'Kit.cs', 'Notes.cs'), @('Reminders', 'reminders', 'Kit.cs', 'Reminders.cs'),
    @('Calendar', 'calendar', 'Kit.cs', 'Calendar.cs'), @('Clock', 'clock', 'Kit.cs', 'Clock.cs'), @('Activity Monitor', 'activity', 'Kit.cs', 'Activity.cs'))
foreach ($a in $apps | Where-Object { -not $Only -or $Only -contains $_[0] }) {
    $n = $a[0]; $src = @('Ui.cs', 'Sys.cs', 'Shell.cs') + $a[2..($a.Count - 1)] | ForEach-Object { "$here\$_" }
    if ($src | Where-Object { -not (Test-Path $_) }) { "missing sources for $n"; continue }
    & "$net\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 /nowarn:0649,1701 "/win32icon:$here\ico\$($a[1]).ico" "/win32manifest:$here\app.manifest" "/out:$here\out\$n.exe" "/resource:$here\Theme.xaml,Theme.xaml" $refs $src
}
