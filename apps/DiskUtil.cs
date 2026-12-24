// Disk Utility: drives and volumes, how full they are, and First Aid (Windows' chkdsk).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

[assembly: System.Reflection.AssemblyTitle("Disk Utility")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Disk Utility", x => { var w = new DiskWin(); App.Win = w; return w; }, dir => ((DiskWin)App.Win).Check(dir)); }
}

class DiskWin : MacWin
{
    [DllImport("shell32")] static extern uint SHFormatDrive(IntPtr h, uint drive, uint id, uint options);
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl body = new ContentControl(); readonly Dictionary<string, Button> tools = new Dictionary<string, Button>(); readonly Grid lead = new Grid { Margin = new Thickness(14, 8, 14, 0), Height = 50 }; List<Dictionary<string, string>> parts = new List<Dictionary<string, string>>(); DriveInfo cur; string diskOf = "", busOf = "", modelOf = "";

    public DiskWin() : base("Disk Utility", "diskutil.png", 960, 600, 230)
    {
        App.Win = this; MinWidth = 820; MinHeight = 420; var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg); LeftSide.Children.Add(side); body.Margin = new Thickness(26, 8, 26, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Action<string, string, string, Action> add = (sign, name, tip, a) => { var b = Tool(sign, tip, a); b.Width = 44; b.Height = 26; tools[name] = b; var p = new StackPanel { Width = 62 }; p.Children.Add(b); var t = U.T(name, 10.5, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(t); bar.Children.Add(p); };
        add("M8,3V13M3,8H13", "Volume", "Add or remove a volume (Disk Management)", () => U.Open("diskmgmt.msc")); add("M5,2V7A3,3,0,0,0,11,7V2M5,2H4M11,2H12M8,10V11A3,3,0,0,0,13.5,11V9M13.5,7.2A.9,.9,0,1,0,13.5,9A.9,.9,0,1,0,13.5,7.2Z", "First Aid", "Check the volume for errors", Aid); add("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,8V1.8M8,8L13.2,11.4", "Partition", "Partitions (Disk Management)", () => U.Open("diskmgmt.msc")); add("M2,5.5H14V11.5H2ZM5,8.5H8.5M11.3,8.5H11.4M3.5,5.5L5,3H11L12.5,5.5", "Erase", "Erase an external volume", Erase); add("M3.2,5.2A5.6,5.6,0,1,1,2.4,8.6M3,2.2V5.4H6.2M8,5V8.3L10.2,9.6", "Restore", "Backup and Restore of Windows", () => U.Open("sdclt.exe")); add("M8,3L13.5,9.2H2.5ZM2.5,11.6H13.5V13.2H2.5Z", "Eject", "Eject an external volume", Eject); add("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,7.2V11.2M8,4.9V5", "Info", "Everything known about this volume", Info);
        var ti = U.T("Disk Utility", 14, true); ti.HorizontalAlignment = HorizontalAlignment.Left; lead.Children.Add(ti); lead.Children.Add(bar); var strip = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = lead, Padding = new Thickness(0, 0, 0, 5) }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(strip, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, strip); RightSide.Children.Add(body);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag is DriveInfo) See((DriveInfo)i.Tag); }; PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.F5) { Load(); e.Handled = true; } }; Load();
    }
    // A hard disk drawn as macOS draws it: gray metal for the inside ones, orange for the ones that come and go.
    static FrameworkElement Disk(double size, bool outside, bool system)
    {
        var c = new Canvas { Width = 48, Height = 48 }; c.Children.Add(new Border { Width = 34, Height = 42, CornerRadius = new CornerRadius(4), Margin = new Thickness(7, 3, 0, 0), Background = new LinearGradientBrush(U.C(outside ? 0xF7B65Eu : 0xD9DADCu), U.C(outside ? 0xE0861Eu : 0x9FA1A5u), 80), BorderBrush = U.B(0, 60), BorderThickness = new Thickness(.8) }); c.Children.Add(new Border { Width = 32, Height = 7, CornerRadius = new CornerRadius(0, 0, 3, 3), Margin = new Thickness(8, 37, 0, 0), Background = U.B(0x000000, 60) }); c.Children.Add(new Ellipse { Width = 2.4, Height = 2.4, Fill = U.B(0x64E07A), Margin = new Thickness(35, 39.6, 0, 0) }); c.Children.Add(new Path { Data = Geometry.Parse("M18,15H23.4V20.4H18ZM24.6,15H30V20.4H24.6ZM18,21.6H23.4V27H18ZM24.6,21.6H30V27H24.6Z"), Fill = U.B(0xFFFFFF, (byte)(system ? 220 : 0)) }); return new Viewbox { Width = size, Height = size, Child = c };
    }
    static bool Outside(DriveInfo v) { return v.DriveType == DriveType.Removable || v.DriveType == DriveType.CDRom; }
    static bool System_(DriveInfo v) { return string.Equals(v.Name, System.IO.Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase); }
    void Load()
    {
        var keep = cur == null ? null : cur.Name; side.Items.Clear(); ListBoxItem pick = null; foreach (var kind in new[] { "Internal", "External", "Network" })
        {
            var vs = DriveInfo.GetDrives().Where(v => (kind == "Internal" ? v.DriveType == DriveType.Fixed : kind == "External" ? Outside(v) : v.DriveType == DriveType.Network) && v.IsReady).ToList(); if (vs.Count == 0) continue; side.Items.Add(SideHead(kind)); foreach (var v in vs) { var x = v; var d = new DockPanel(); if (Outside(v)) { var ej = Tool("M8,3L13.5,9.2H2.5ZM2.5,11.6H13.5V13.2H2.5Z", "Eject " + v.Name, () => { cur = x; Eject(); }); ej.Width = 24; DockPanel.SetDock(ej, System.Windows.Controls.Dock.Right); d.Children.Add(ej); } var ic = Disk(22, Outside(v), System_(v)); ic.Margin = new Thickness(0, 0, 8, 0); d.Children.Add(ic); d.Children.Add(U.T(Label(v))); var i = new ListBoxItem { Content = d, Tag = v, Height = 30, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, Label(v)); side.Items.Add(i); if (pick == null || v.Name == keep) pick = i; }
        }
        if (pick != null) side.SelectedItem = pick;
    }
    static string Label(DriveInfo v) { return (v.VolumeLabel == "" ? "Local Disk" : v.VolumeLabel) + " (" + v.Name.TrimEnd('\\') + ")"; }
    // Which physical disk a volume is on, and how that disk is connected.
    static string[] Where(string letter)
    {
        var a = X.Wmi("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition").FirstOrDefault(r => X.Get(r, "Dependent").Contains("\"" + letter + "\"")); if (a == null) return new[] { "", "", "", "" }; var m = System.Text.RegularExpressions.Regex.Match(X.Get(a, "Antecedent"), @"Disk #(\d+), Partition #(\d+)"); if (!m.Success) return new[] { "", "", "", "" }; var d = X.Wmi("SELECT Model, InterfaceType, Index FROM Win32_DiskDrive WHERE Index = " + m.Groups[1].Value).FirstOrDefault(); return new[] { "disk" + m.Groups[1].Value + "s" + (int.Parse(m.Groups[2].Value) + 1), X.Get(d, "InterfaceType"), X.Get(d, "Model"), m.Groups[1].Value };
    }
    void See(DriveInfo v)
    {
        cur = v; bool o = Outside(v); tools["Erase"].IsEnabled = tools["Eject"].IsEnabled = o; foreach (var t in new[] { "Erase", "Eject" }) tools[t].Opacity = o ? 1 : .35; diskOf = busOf = modelOf = ""; Draw(); if (App.Testing) { var w = Where(v.Name.TrimEnd('\\')); diskOf = w[0]; busOf = w[1]; modelOf = w[2]; Draw(); return; } U.Async(() => Where(v.Name.TrimEnd('\\')), w => { if (cur != v) return; diskOf = w[0]; busOf = w[1]; modelOf = w[2]; Draw(); }, e => App.Log(e));
    }
    void Draw()
    {
        var v = cur; double all = v.TotalSize, free = v.TotalFreeSpace, used = all - free, f = all == 0 ? 0 : used / all; double whole = 0; try { whole = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Sum(d => (double)d.TotalSize); } catch (IOException) { }
        var p = new StackPanel(); var top = new DockPanel { Margin = new Thickness(0, 8, 0, 20) }; var cap = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var ct = U.T(Win.Size(all), 17, false, "Text2"); ct.HorizontalAlignment = HorizontalAlignment.Center; cap.Children.Add(U.Dyn(new Border { Width = 132, Height = 42, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1.5), Child = ct }, Border.BorderBrushProperty, "Caps")); ((Border)cap.Children[0]).BorderBrush = U.B(0x8E8E93); var cs = U.T(modelOf == "" ? "" : "ON " + modelOf.ToUpperInvariant(), 9.5, false, "Text2"); cs.MaxWidth = 150; cs.HorizontalAlignment = HorizontalAlignment.Center; cs.Margin = new Thickness(0, 4, 0, 0); cap.Children.Add(cs); DockPanel.SetDock(cap, System.Windows.Controls.Dock.Right); top.Children.Add(cap); top.Children.Add(Disk(76, Outside(v), System_(v)));
        var tt = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; tt.Children.Add(U.T(Label(v), 23, true)); tt.Children.Add(U.T(v.DriveFormat + " Volume • " + (Outside(v) ? "External" : v.DriveType == DriveType.Network ? "Network" : "Internal"), 13.5, false, "Text2")); if (System_(v)) tt.Children.Add(U.T("Windows " + Environment.OSVersion.Version, 12.5, false, "Text2")); top.Children.Add(tt); p.Children.Add(top); p.Children.Add(U.Dyn(new Border { Height = 1, Margin = new Thickness(0, 0, 0, 24) }, Border.BackgroundProperty, "Line"));
        var bar = new Grid { Height = 25 }; bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(f, .001), GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - f, .001), GridUnitType.Star) }); bar.Children.Add(new Border { Background = U.B(f > .9 ? 0xFF453Au : 0x55AAEFu), CornerRadius = new CornerRadius(4, 0, 0, 4) }); var bb = U.Dyn(new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Child = bar }, Border.BorderBrushProperty, "Caps"); bb.BorderBrush = U.B(0xB9B9BD); p.Children.Add(bb);
        var leg = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 10, 0, 24) }; Action<Brush, string, string> dot = (c, a, b) => { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(3), Background = c, BorderBrush = U.B(0xB9B9BD), BorderThickness = new Thickness(c == Brushes.Transparent ? 1 : 0), HorizontalAlignment = HorizontalAlignment.Left }); var n = U.T(a, 13, true); Grid.SetColumn(n, 1); g.Children.Add(n); var z = U.T(b, 13, false, "Text2"); z.Margin = new Thickness(0, 4, 0, 0); Grid.SetColumn(z, 1); Grid.SetRow(z, 1); g.Children.Add(z); leg.Children.Add(g); }; dot(U.B(f > .9 ? 0xFF453Au : 0x55AAEFu), "Used", Win.Size(used)); double other = v.DriveType == DriveType.Fixed ? whole - all : 0; dot(U.B(0x8E8E93), "Other Volumes", other < 1e6 ? "--" : Win.Size(other)); dot(Brushes.Transparent, "Free", Win.Size(free)); p.Children.Add(leg);
        var t2 = new Grid(); t2.ColumnDefinitions.Add(new ColumnDefinition()); t2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) }); t2.ColumnDefinitions.Add(new ColumnDefinition()); Func<string[], StackPanel> half = a => { var q = new StackPanel(); for (int i = 0; i < a.Length; i += 2) { if (i > 0) q.Children.Add(U.Dyn(new Border { Height = 1 }, Border.BackgroundProperty, "Line")); var d = new DockPanel { Height = 34 }; d.Children.Add(U.T(a[i] + ":", 13)); var y = U.T(a[i + 1] == "" ? "--" : a[i + 1], 13); y.HorizontalAlignment = HorizontalAlignment.Right; y.ToolTip = y.Text; y.Margin = new Thickness(12, 0, 0, 0); d.Children.Add(y); q.Children.Add(d); } return q; };
        t2.Children.Add(half(new[] { "Mount Point", v.Name, "Capacity", Win.Size(all), "Available", Win.Size(v.AvailableFreeSpace), "Used", Win.Size(used) + " (" + (f * 100).ToString("0") + "%)" })); var mid = U.Dyn(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Center }, Border.BackgroundProperty, "Line"); Grid.SetColumn(mid, 1); t2.Children.Add(mid); var rh = half(new[] { "Type", v.DriveFormat + " Volume", "Owners", v.DriveFormat == "NTFS" || v.DriveFormat == "ReFS" ? "Enabled" : "Disabled", "Connection", busOf == "SCSI" ? "NVMe / SATA" : busOf, "Device", diskOf }); Grid.SetColumn(rh, 2); t2.Children.Add(rh); p.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 2, 12, 2), Child = t2, Margin = new Thickness(0, 0, 0, 16) }, Border.BorderBrushProperty, "Line")); if (f > .9) p.Children.Add(U.Note("This volume is almost full. Empty the Bin or remove large files you no longer need.")); body.Content = X.Scroll(p);
    }
    void Info() { if (cur == null) return; var v = cur; Ask(Label(v), "", "Done", () => { }, X.Info("Volume name", v.VolumeLabel == "" ? "Local Disk" : v.VolumeLabel, "Volume type", v.DriveFormat, "BSD device node", diskOf, "Mount point", v.Name, "Physical disk", modelOf, "Connection", busOf == "SCSI" ? "NVMe / SATA" : busOf, "Capacity", v.TotalSize.ToString("N0", K.Loc) + " bytes", "Available", v.AvailableFreeSpace.ToString("N0", K.Loc) + " bytes", "Used", (v.TotalSize - v.TotalFreeSpace).ToString("N0", K.Loc) + " bytes", "Ejectable", Outside(v) ? "Yes" : "No", "System volume", System_(v) ? "Yes" : "No"), null, null, 440); }
    // Runs a check that changes nothing; Windows asks for permission first.
    void Aid()
    {
        if (cur == null) return; var d = cur.Name.TrimEnd('\\'); var ic = Disk(46, Outside(cur), System_(cur)); ic.HorizontalAlignment = HorizontalAlignment.Center;
        Ask("Run First Aid on \u201C" + Label(cur) + "\u201D?", "First Aid checks the volume for errors without changing it (chkdsk /scan). Windows asks for permission first.", "Run", () =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/k chkdsk " + d + " /scan") { UseShellExecute = true, Verb = "runas" }); }
            catch (System.ComponentModel.Win32Exception) { }   // Permission refused.
        }, ic);
    }
    // Only volumes that can be taken out. Windows' own window asks for the name and format, and once more before it erases.
    void Erase() { if (cur == null || !Outside(cur)) return; var v = cur; Ask("Erase \u201C" + Label(v) + "\u201D?", "Erasing permanently deletes all data stored on it. You can't undo this. Windows asks for the format and for confirmation next.", "Continue…", () => { SHFormatDrive(new System.Windows.Interop.WindowInteropHelper(this).Handle, (uint)(char.ToUpperInvariant(v.Name[0]) - 'A'), 0xFFFF, 0); Load(); }); }
    void Eject()
    {
        if (cur == null || !Outside(cur)) return; var n = cur.Name; U.Try(() => { var sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); Func<object, string, object[], object> call = (o, m, a) => o.GetType().InvokeMember(m, System.Reflection.BindingFlags.InvokeMethod | System.Reflection.BindingFlags.GetProperty, null, o, a); var pc = call(sh, "NameSpace", new object[] { 17 }); var it = call(pc, "ParseName", new object[] { n }); call(it, "InvokeVerb", new object[] { "Eject" }); }); var t = X.Later(Load, 1800); t.Start();
    }

    public void Check(string dir)
    {
        K.Must(side.Items.OfType<ListBoxItem>().Any(i => i.Tag is DriveInfo && ((DriveInfo)i.Tag).Name == "C:\\"), "C:"); See(new DriveInfo("C")); K.Must(diskOf.StartsWith("disk") && modelOf != "", "physical disk of C: " + diskOf); K.Must(!tools["Erase"].IsEnabled, "the inside disk can't be erased"); App.Shot(dir + "/diskutil.png"); Aid(); App.Shot(dir + "/diskutil-aid.png"); Dismiss();
    }
}
