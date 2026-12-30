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
    static int Main(string[] a) { U.SideMark = 1; return App.Run(a, "Disk Utility", x => { var w = new DiskWin(); App.Win = w; return w; }, dir => ((DiskWin)App.Win).Check(dir)); }
}

class DiskWin : MacWin
{
    [DllImport("shell32")] static extern uint SHFormatDrive(IntPtr h, uint drive, uint id, uint options);
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl body = new ContentControl(); readonly Dictionary<string, Button> tools = new Dictionary<string, Button>(); readonly Grid lead = new Grid { Margin = new Thickness(14, 8, 14, 0), Height = 52 }; List<Dictionary<string, string>> parts = new List<Dictionary<string, string>>(); DriveInfo cur; string diskOf = "", busOf = "", modelOf = "";

    public DiskWin() : base("Disk Utility", "diskutil.png", 960, 600, 230)
    {
        App.Win = this; MinWidth = 820; MinHeight = 420; LeftSide.Children.Add(side); body.Margin = new Thickness(26, 8, 26, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Action<string, string, string, Action> add = (sign, name, tip, a) => { var b = Tool(sign, tip, a); tools[name] = b; bar.Children.Add(Named(Caps(b), name)); };
        Func<string, string, Button> vol = (s, n) => { var b = Tool(s, n, () => U.Open("diskmgmt.msc")); b.Width = 28; return b; }; bar.Children.Add(Named(Caps(vol("M8,3V13M3,8H13", "Add a volume (Disk Management)"), U.Dyn(new Border { Width = 1, Height = 16 }, Border.BackgroundProperty, "Line"), vol("M3,8H13", "Remove a volume (Disk Management)")), "Volume")); add("M5,2V7A3,3,0,0,0,11,7V2M5,2H4M11,2H12M8,10V11A3,3,0,0,0,13.5,11V9M13.5,7.2A.9,.9,0,1,0,13.5,9A.9,.9,0,1,0,13.5,7.2Z", "First Aid", "Check the volume for errors", Aid); add("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,8V1.8M8,8L13.2,11.4", "Partition", "Partitions (Disk Management)", () => U.Open("diskmgmt.msc")); add("M2,5.5H14V11.5H2ZM5,8.5H8.5M11.3,8.5H11.4M3.5,5.5L5,3H11L12.5,5.5", "Erase", "Erase an external volume", Erase); add("M3.2,5.2A5.6,5.6,0,1,1,2.4,8.6M3,2.2V5.4H6.2M8,5V8.3L10.2,9.6", "Restore", "Backup and Restore of Windows", () => U.Open("sdclt.exe")); add("M8,3L13.5,9.2H2.5ZM2.5,11.6H13.5V13.2H2.5Z", "Eject", "Eject an external volume", Eject); add("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,7.2V11.2M8,4.9V5", "Info", "Everything known about this volume", Info);
        Button vw = null; vw = Tool(SideSign, "View", () => K.Drop(vw, K.Menu(K.Item(SideOff ? "Show Sidebar" : "Hide Sidebar", () => ToggleSide(lead)), new Separator(), K.Item("Show Only Volumes", () => Tree(false), null, !tree), K.Item("Show All Devices", () => Tree(true), null, tree)))); vw.Width = 44; var vs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var vi = (UIElement)vw.Content; vw.Content = null; vs.Children.Add(vi); var vc = U.Icon(0xE70D, 8, "Text"); vc.Margin = new Thickness(5, 0, 0, 0); vs.Children.Add(vc); vw.Content = vs; var ti = U.T("Disk Utility", 14, true); ti.Margin = new Thickness(8, 7, 0, 0); ti.VerticalAlignment = VerticalAlignment.Top; var tl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; tl.Children.Add(Named(Caps(vw), "View")); tl.Children.Add(ti); lead.Children.Add(tl); lead.Children.Add(bar); var strip = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = lead, Padding = new Thickness(0, 0, 0, 5) }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(strip, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, strip); RightSide.Children.Add(body);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag is DriveInfo) See((DriveInfo)i.Tag); else if (i != null && i.Tag is Dictionary<string, string>) SeeDisk((Dictionary<string, string>)i.Tag); }; PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.F5) { Load(); e.Handled = true; } }; Load();
    }
    // A hard disk drawn as macOS draws it: gray metal for the inside ones, orange for the ones that come and go.
    static FrameworkElement Disk(double size, bool outside, bool system)
    {
        var c = new Canvas { Width = 48, Height = 48 }; c.Children.Add(new Border { Width = 34, Height = 42, CornerRadius = new CornerRadius(4), Margin = new Thickness(7, 3, 0, 0), Background = new LinearGradientBrush(U.C(outside ? 0xF7B65Eu : 0xD9DADCu), U.C(outside ? 0xE0861Eu : 0x9FA1A5u), 80), BorderBrush = U.B(0, 60), BorderThickness = new Thickness(.8) }); c.Children.Add(new Border { Width = 32, Height = 7, CornerRadius = new CornerRadius(0, 0, 3, 3), Margin = new Thickness(8, 37, 0, 0), Background = U.B(0x000000, 60) }); c.Children.Add(new Ellipse { Width = 2.4, Height = 2.4, Fill = U.B(0x64E07A), Margin = new Thickness(35, 39.6, 0, 0) }); c.Children.Add(new Path { Data = Geometry.Parse("M18,15H23.4V20.4H18ZM24.6,15H30V20.4H24.6ZM18,21.6H23.4V27H18ZM24.6,21.6H30V27H24.6Z"), Fill = U.B(0xFFFFFF, (byte)(system ? 220 : 0)) }); return new Viewbox { Width = size, Height = size, Child = c };
    }
    // The signs of the list: a disk, and what is on it.
    const string DiskSign = "M2,9L4,4.2A1.4,1.4,0,0,1,5.2,3.4H10.8A1.4,1.4,0,0,1,12,4.2L14,9V11.4A1.2,1.2,0,0,1,12.8,12.6H3.2A1.2,1.2,0,0,1,2,11.4ZM2,9H14M11.4,10.8H11.6", BoxSign = "M8,1.8L13.4,4.8V11.2L8,14.2L2.6,11.2V4.8ZM2.6,4.8L8,7.8L13.4,4.8M8,7.8V14.2";
    static FrameworkElement Mark(string sign) { return U.Dyn(new Path { Data = Geometry.Parse(sign), StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0) }, Shape.StrokeProperty, "TintBlue"); }
    // Which volumes are on which disk. Asking Windows takes a moment, so the volumes stand alone until then.
    List<Dictionary<string, string>> disks = new List<Dictionary<string, string>>(); Dictionary<string, string> onDisk = new Dictionary<string, string>(), disk; readonly HashSet<string> shut = new HashSet<string>(); bool tree = App.Testing || Reg.Int(@"HKCU\Software\MacamMac", "diskTree", 1) != 0;
    void Tree(bool on) { tree = on; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "diskTree", on ? 1 : 0); Load(); }
    static object[] Map()
    {
        var d = X.Wmi("SELECT Index, Model, Size, InterfaceType, MediaType, Partitions, Status, BytesPerSector FROM Win32_DiskDrive").OrderBy(r => X.Num(X.Get(r, "Index"))).ToList(); var at = new Dictionary<string, string>(); foreach (var r in X.Wmi("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition")) { var m = System.Text.RegularExpressions.Regex.Match(X.Get(r, "Antecedent"), @"Disk #(\d+)"); var l = System.Text.RegularExpressions.Regex.Match(X.Get(r, "Dependent"), "([A-Z]:)"); if (m.Success && l.Success) at[l.Groups[1].Value] = m.Groups[1].Value; } return new object[] { d, at };
    }
    void Learn() { Action<object[]> take = o => { disks = (List<Dictionary<string, string>>)o[0]; onDisk = (Dictionary<string, string>)o[1]; Rows_(); if (cur != null && disk == null) Draw(); }; if (App.Testing) take(Map()); else U.Async(Map, take, e => App.Log(e)); }
    string DiskOf(DriveInfo v) { string s; return onDisk.TryGetValue(v.Name.TrimEnd('\\'), out s) ? s : ""; }
    static bool Outside(DriveInfo v) { return v.DriveType == DriveType.Removable || v.DriveType == DriveType.CDRom; }
    static bool System_(DriveInfo v) { return string.Equals(v.Name, System.IO.Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase); }
    void Load() { Rows_(); Learn(); }
    void Rows_()
    {
        var keep = cur == null ? null : cur.Name; var keepDisk = disk == null ? null : X.Get(disk, "Index"); side.Items.Clear(); ListBoxItem pick = null; Action<DriveInfo, int> row = (v, deep) =>
        {
            var x = v; var d = new DockPanel { Margin = new Thickness(deep * 14 + (deep > 0 ? 6 : 0), 0, 0, 0) }; if (Outside(v)) { var ej = Tool("M8,3L13.5,9.2H2.5ZM2.5,11.6H13.5V13.2H2.5Z", "Eject " + v.Name, () => { cur = x; Eject(); }); ej.Width = 24; DockPanel.SetDock(ej, System.Windows.Controls.Dock.Right); d.Children.Add(ej); } d.Children.Add(Mark(DiskSign)); d.Children.Add(U.T(Label(v))); var i = new ListBoxItem { Content = d, Tag = v, Height = 28, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, Label(v)); side.Items.Add(i); if (keepDisk == null && (pick == null || v.Name == keep)) pick = i;
        };
        foreach (var kind in new[] { "Internal", "External", "Network" })
        {
            var vs = DriveInfo.GetDrives().Where(v => (kind == "Internal" ? v.DriveType == DriveType.Fixed : kind == "External" ? Outside(v) : v.DriveType == DriveType.Network) && v.IsReady).ToList(); if (vs.Count == 0) continue; side.Items.Add(SideHead(kind)); foreach (var g in vs.GroupBy(v => tree ? DiskOf(v) : ""))
            {
                var hd = disks.FirstOrDefault(r => X.Get(r, "Index") == g.Key); if (hd == null) { foreach (var v in g) row(v, 0); continue; }
                var key = g.Key; bool open = !shut.Contains(key); var d = new DockPanel(); Func<Button> arrow = () => { var b = K.Bare(new Border { Width = 14, Height = 20, Background = Brushes.Transparent, Child = U.Icon(open ? 0xE70D : 0xE76C, 8, "TintBlue") }, open ? "Close" : "Open", () => { if (!shut.Remove(key)) shut.Add(key); Rows_(); }); b.Margin = new Thickness(-3, 0, 4, 0); return b; }; d.Children.Add(arrow()); d.Children.Add(Mark(DiskSign)); var nm = U.T(X.Get(hd, "Model")); nm.ToolTip = nm.Text; d.Children.Add(nm); var i = new ListBoxItem { Content = d, Tag = hd, Height = 28, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, nm.Text); side.Items.Add(i); if (key == keepDisk) pick = i; if (open) foreach (var v in g) row(v, 1);
            }
        }
        if (pick != null) side.SelectedItem = pick;
    }
    static readonly uint[] Tones = { 0x55AAEF, 0x30C552, 0xFF9500, 0xAF52DE, 0xFF2D55, 0x5E5CE6 };
    // The whole disk: how it is shared between its volumes.
    void SeeDisk(Dictionary<string, string> hd)
    {
        disk = hd; foreach (var t in new[] { "Erase", "Eject", "First Aid" }) { tools[t].IsEnabled = false; tools[t].Opacity = .35; } double all = X.Num(X.Get(hd, "Size")); var vs = DriveInfo.GetDrives().Where(v => v.IsReady && DiskOf(v) == X.Get(hd, "Index")).ToList(); bool o = vs.Any(Outside); double rest = Math.Max(0, all - vs.Sum(v => (double)v.TotalSize));
        var p = new StackPanel(); p.Children.Add(Top_(X.Get(hd, "Model"), (o ? "External" : "Internal") + " Physical Volume \u2022 " + Bus(X.Get(hd, "InterfaceType")), "", all, vs.Count + (vs.Count == 1 ? " VOLUME" : " VOLUMES"), o, false)); var seg = vs.Select((v, i) => Tuple.Create(Label(v), (double)v.TotalSize, U.B(Tones[i % Tones.Length]))).ToList(); if (rest > all * .001) seg.Add(Tuple.Create("System partitions", rest, U.B(0x8E8E93))); p.Children.Add(Bar_(seg)); p.Children.Add(Key_(seg)); p.Children.Add(Facts(new[] { "Location", o ? "External" : "Internal", "Connection", Bus(X.Get(hd, "InterfaceType")), "Capacity", Win.Size(all), "Partitions", X.Get(hd, "Partitions") }, new[] { "Device", "disk" + X.Get(hd, "Index"), "Child count", vs.Count.ToString(), "Block size", X.Get(hd, "BytesPerSector") + " bytes", "S.M.A.R.T. status", X.Get(hd, "Status") == "OK" ? "Verified" : X.Get(hd, "Status") })); body.Content = X.Scroll(p);
    }
    static string Bus(string b) { return b == "SCSI" ? "NVMe / SATA" : b == "IDE" ? "SATA" : b; }
    static FrameworkElement Top_(string name, string kind, string more, double all, string under, bool outside, bool system)
    {
        var top = new DockPanel { Margin = new Thickness(0, 8, 0, 20) }; var cap = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var ct = U.T(Win.Size(all), 17, false, "Text2"); ct.HorizontalAlignment = HorizontalAlignment.Center; cap.Children.Add(new Border { Width = 132, Height = 42, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1.5), Child = ct, BorderBrush = U.B(0x8E8E93) }); var cs = U.T(under, 9.5, false, "Text2"); cs.MaxWidth = 150; cs.HorizontalAlignment = HorizontalAlignment.Center; cs.Margin = new Thickness(0, 4, 0, 0); cap.Children.Add(cs); DockPanel.SetDock(cap, System.Windows.Controls.Dock.Right); top.Children.Add(cap); top.Children.Add(Disk(76, outside, system));
        var tt = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; tt.Children.Add(U.T(name, 23, true)); tt.Children.Add(U.T(kind, 13.5, false, "Text2")); if (more != "") tt.Children.Add(U.T(more, 12.5, false, "Text2")); top.Children.Add(tt); var p = new StackPanel(); p.Children.Add(top); p.Children.Add(U.Dyn(new Border { Height = 1, Margin = new Thickness(0, 0, 0, 24) }, Border.BackgroundProperty, "Line")); return p;
    }
    static FrameworkElement Bar_(List<Tuple<string, double, SolidColorBrush>> seg)
    {
        double all = Math.Max(1, seg.Sum(s => s.Item2)); var bar = new Grid { Height = 25 }; for (int i = 0; i < seg.Count; i++) { bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(seg[i].Item2 / all, .0005), GridUnitType.Star) }); var b = new Border { Background = seg[i].Item3, CornerRadius = new CornerRadius(i == 0 ? 4 : 0, i == seg.Count - 1 ? 4 : 0, i == seg.Count - 1 ? 4 : 0, i == 0 ? 4 : 0), ToolTip = seg[i].Item1 + ": " + Win.Size(seg[i].Item2) }; Grid.SetColumn(b, i); bar.Children.Add(b); } return new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Child = bar, BorderBrush = U.B(0xB9B9BD) };
    }
    static FrameworkElement Key_(List<Tuple<string, double, SolidColorBrush>> seg)
    {
        var leg = new System.Windows.Controls.Primitives.UniformGrid { Columns = Math.Min(3, seg.Count), Margin = new Thickness(0, 10, 0, 24) }; foreach (var s in seg) { var g = new Grid { Margin = new Thickness(0, 0, 8, 6) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(3), Background = s.Item3, BorderBrush = U.B(0xB9B9BD), BorderThickness = new Thickness(s.Item3 == Brushes.Transparent ? 1 : 0), HorizontalAlignment = HorizontalAlignment.Left }); var n = U.T(s.Item1, 13, true); Grid.SetColumn(n, 1); g.Children.Add(n); var z = U.T(s.Item2 < 1e6 ? "--" : Win.Size(s.Item2), 13, false, "Text2"); z.Margin = new Thickness(0, 4, 0, 0); Grid.SetColumn(z, 1); Grid.SetRow(z, 1); g.Children.Add(z); leg.Children.Add(g); } return leg;
    }
    static FrameworkElement Facts(string[] left, string[] right)
    {
        var t2 = new Grid(); t2.ColumnDefinitions.Add(new ColumnDefinition()); t2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) }); t2.ColumnDefinitions.Add(new ColumnDefinition()); Func<string[], StackPanel> half = a => { var q = new StackPanel(); for (int i = 0; i < a.Length; i += 2) { if (i > 0) q.Children.Add(U.Dyn(new Border { Height = 1 }, Border.BackgroundProperty, "Line")); var d = new DockPanel { Height = 34 }; d.Children.Add(U.T(a[i] + ":", 13)); var y = U.T(a[i + 1] == "" ? "--" : a[i + 1], 13); y.HorizontalAlignment = HorizontalAlignment.Right; y.ToolTip = y.Text; y.Margin = new Thickness(12, 0, 0, 0); d.Children.Add(y); q.Children.Add(d); } return q; };
        t2.Children.Add(half(left)); var mid = U.Dyn(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Center }, Border.BackgroundProperty, "Line"); Grid.SetColumn(mid, 1); t2.Children.Add(mid); var rh = half(right); Grid.SetColumn(rh, 2); t2.Children.Add(rh); return U.Dyn(new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 2, 12, 2), Child = t2, Margin = new Thickness(0, 0, 0, 16) }, Border.BorderBrushProperty, "Line");
    }
    static string Label(DriveInfo v) { return (v.VolumeLabel == "" ? "Local Disk" : v.VolumeLabel) + " (" + v.Name.TrimEnd('\\') + ")"; }
    // Which physical disk a volume is on, and how that disk is connected.
    static string[] Where(string letter)
    {
        var a = X.Wmi("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition").FirstOrDefault(r => X.Get(r, "Dependent").Contains("\"" + letter + "\"")); if (a == null) return new[] { "", "", "", "" }; var m = System.Text.RegularExpressions.Regex.Match(X.Get(a, "Antecedent"), @"Disk #(\d+), Partition #(\d+)"); if (!m.Success) return new[] { "", "", "", "" }; var d = X.Wmi("SELECT Model, InterfaceType, Index FROM Win32_DiskDrive WHERE Index = " + m.Groups[1].Value).FirstOrDefault(); return new[] { "disk" + m.Groups[1].Value + "s" + (int.Parse(m.Groups[2].Value) + 1), X.Get(d, "InterfaceType"), X.Get(d, "Model"), m.Groups[1].Value };
    }
    void See(DriveInfo v)
    {
        cur = v; disk = null; tools["First Aid"].IsEnabled = true; tools["First Aid"].Opacity = 1; bool o = Outside(v); tools["Erase"].IsEnabled = tools["Eject"].IsEnabled = o; foreach (var t in new[] { "Erase", "Eject" }) tools[t].Opacity = o ? 1 : .35; diskOf = busOf = modelOf = ""; Draw(); if (App.Testing) { var w = Where(v.Name.TrimEnd('\\')); diskOf = w[0]; busOf = w[1]; modelOf = w[2]; Draw(); return; } U.Async(() => Where(v.Name.TrimEnd('\\')), w => { if (cur != v) return; diskOf = w[0]; busOf = w[1]; modelOf = w[2]; Draw(); }, e => App.Log(e));
    }
    void Draw()
    {
        var v = cur; double all = v.TotalSize, free = v.TotalFreeSpace, used = all - free, f = all == 0 ? 0 : used / all; var mates = DriveInfo.GetDrives().Where(d => d.IsReady && DiskOf(d) != "" && DiskOf(d) == DiskOf(v) && d.Name != v.Name).ToList(); double other = mates.Sum(d => (double)(d.TotalSize - d.TotalFreeSpace));
        var p = new StackPanel(); p.Children.Add(Top_(Label(v), v.DriveFormat + " Volume \u2022 " + (Outside(v) ? "External" : v.DriveType == DriveType.Network ? "Network" : "Internal"), System_(v) ? "Windows " + Environment.OSVersion.Version : "", all, modelOf == "" ? "" : "ON " + modelOf.ToUpperInvariant(), Outside(v), System_(v))); var blue = U.B(f > .9 ? 0xFF453Au : 0x55AAEFu);
        // The bar is this volume alone, so the other volumes of the disk are only named under it.
        p.Children.Add(Bar_(new List<Tuple<string, double, SolidColorBrush>> { Tuple.Create("Used", used, blue), Tuple.Create("Free", free, Brushes.Transparent) })); p.Children.Add(Key_(new List<Tuple<string, double, SolidColorBrush>> { Tuple.Create("Used", used, blue), Tuple.Create("Used by Other Volumes", other, U.B(0x8E8E93)), Tuple.Create("Free", free, Brushes.Transparent) }));
        p.Children.Add(Facts(new[] { "Mount Point", v.Name, "Capacity", Win.Size(all), "Available", Win.Size(v.AvailableFreeSpace), "Used", Win.Size(used) + " (" + (f * 100).ToString("0") + "%)" }, new[] { "Type", v.DriveFormat + " Volume", "Owners", v.DriveFormat == "NTFS" || v.DriveFormat == "ReFS" ? "Enabled" : "Disabled", "Connection", Bus(busOf), "Device", diskOf })); if (f > .9) p.Children.Add(U.Note("This volume is almost full. Empty the Bin or remove large files you no longer need.")); body.Content = X.Scroll(p);
    }
    void Info() { if (disk != null) { var h = disk; Ask(X.Get(h, "Model"), "", "Done", () => { }, X.Info("Device", "disk" + X.Get(h, "Index"), "Connection", Bus(X.Get(h, "InterfaceType")), "Media", X.Get(h, "MediaType"), "Capacity", X.Num(X.Get(h, "Size")).ToString("N0", K.Loc) + " bytes", "Partitions", X.Get(h, "Partitions"), "Status", X.Get(h, "Status")), null, null, 440); return; } if (cur == null) return; var v = cur; Ask(Label(v), "", "Done", () => { }, X.Info("Volume name", v.VolumeLabel == "" ? "Local Disk" : v.VolumeLabel, "Volume type", v.DriveFormat, "BSD device node", diskOf, "Mount point", v.Name, "Physical disk", modelOf, "Connection", busOf == "SCSI" ? "NVMe / SATA" : busOf, "Capacity", v.TotalSize.ToString("N0", K.Loc) + " bytes", "Available", v.AvailableFreeSpace.ToString("N0", K.Loc) + " bytes", "Used", (v.TotalSize - v.TotalFreeSpace).ToString("N0", K.Loc) + " bytes", "Ejectable", Outside(v) ? "Yes" : "No", "System volume", System_(v) ? "Yes" : "No"), null, null, 440); }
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
        K.Must(side.Items.OfType<ListBoxItem>().Any(i => i.Tag is DriveInfo && ((DriveInfo)i.Tag).Name == "C:\\"), "C:"); See(new DriveInfo("C")); K.Must(diskOf.StartsWith("disk") && modelOf != "", "physical disk of C: " + diskOf); K.Must(!tools["Erase"].IsEnabled, "the inside disk can't be erased"); App.Shot(dir + "/diskutil.png"); var whole = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag is Dictionary<string, string>); K.Must(whole != null, "the disks"); side.SelectedItem = whole; App.Shot(dir + "/diskutil-disk.png"); K.Must(!tools["First Aid"].IsEnabled, "First Aid is for volumes"); Tree(false); K.Must(!side.Items.OfType<ListBoxItem>().Any(i => i.Tag is Dictionary<string, string>), "only volumes"); Tree(true); See(new DriveInfo("C")); Aid(); App.Shot(dir + "/diskutil-aid.png"); Dismiss();
    }
}
