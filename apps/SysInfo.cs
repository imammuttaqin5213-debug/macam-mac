// System Information: what this computer is made of, read from Windows (WMI).
using System;
using System.Windows.Media;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

[assembly: System.Reflection.AssemblyTitle("System Information")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideMark = 1; return App.Run(a, "System Information", x => { var w = new InfoWin(); App.Win = w; return w; }, dir => ((InfoWin)App.Win).Check(dir)); }
}

class InfoWin : MacWin
{
    // The list on the left: a heading, then its parts. The first name of each is the overview.
    static readonly string[] Tree = { "Hardware|Hardware Overview", "Audio", "Bluetooth", "Camera", "Graphics/Displays", "Memory", "NVMExpress / SATA", "PCI", "Power", "Printers", "Processor", "Storage", "USB", "Network|Locations", "Ethernet", "Firewall", "Volumes", "Wi-Fi", "Software|Software", "Accessibility", "Applications", "Extensions", "Fonts", "Installations", "Language & Region", "Printer Software", "Startup Items" };
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl body = new ContentControl(); readonly Dictionary<string, FrameworkElement> seen = new Dictionary<string, FrameworkElement>(); readonly StackPanel path = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock title = U.T("", 14, true); readonly Grid lead = new Grid { Margin = new Thickness(16, 9, 14, 7), Height = 34 }; readonly HashSet<string> shut = new HashSet<string>();

    public InfoWin() : base("System Information", "sysinfo.png", 920, 620, 220)
    {
        App.Win = this; MinWidth = 720; MinHeight = 420; var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null) See((string)i.Tag); };
        title.HorizontalAlignment = HorizontalAlignment.Left; lead.Children.Add(title); var bs = Caps(Tool(0xE72C, "Refresh (Ctrl+R)", Again, 13), Tool(0xE74E, "Save… (Ctrl+S)", SaveAll, 13), Tool(0xE8C8, "Copy (Ctrl+C)", Copy, 13)); bs.HorizontalAlignment = HorizontalAlignment.Right; lead.Children.Add(bs); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead);
        var pb = U.Dyn(new Border { Height = 26, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 0, 16, 0), Child = path }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(pb, System.Windows.Controls.Dock.Bottom); RightSide.Children.Add(pb); RightSide.Children.Add(body); Sides(); side.SelectedIndex = 0;
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.C) Copy(); else if (e.Key == Key.R) Again(); else if (e.Key == Key.S) SaveAll(); else return; e.Handled = true; };
    }
    void Sides()
    {
        side.Items.Clear(); string root = ""; foreach (var t in Tree)
        {
            var w = t.Split('|'); bool top = w.Length == 2; if (top) root = w[0]; else if (shut.Contains(root)) continue; var tag = w[w.Length - 1]; var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(top ? 0 : 20, 0, 0, 0) }; if (top) { var r = root; p.Children.Add(K.Bare(new Border { Background = Brushes.Transparent, Width = 20, Child = U.Icon(shut.Contains(r) ? 0xE76C : 0xE70D, 9) }, "Show or hide " + r, () => { if (!shut.Remove(r)) shut.Add(r); Sides(); })); } p.Children.Add(U.T(w[0], 13, top)); var i = new ListBoxItem { Content = p, Tag = tag, Height = 25 }; System.Windows.Automation.AutomationProperties.SetName(i, w[0]); side.Items.Add(i); if (tag == cur) side.SelectedItem = i;
        }
    }
    string cur; readonly Dictionary<string, string[]> text = new Dictionary<string, string[]>();
    void Again() { if (cur == null) return; seen.Remove(cur); See(cur); }
    void See(string p)
    {
        cur = p; var root = Tree.Take(Array.FindIndex(Tree, t => t.Split('|').Last() == p) + 1).Last(t => t.Contains('|')).Split('|'); title.Text = root[1] == p ? root[0] : p; path.Children.Clear(); var ic = U.Icon(0xE7F8, 12); ic.Margin = new Thickness(0, 0, 6, 0); path.Children.Add(ic); path.Children.Add(U.T(App.Testing ? "This Computer" : Environment.MachineName, 11.5)); foreach (var x in root[1] == p ? new[] { root[0] } : new[] { root[0], p }) { var c = U.Icon(0xE76C, 8); c.Margin = new Thickness(7, 1, 7, 0); path.Children.Add(c); path.Children.Add(U.T(x, 11.5)); }
        FrameworkElement f; if (seen.TryGetValue(p, out f)) { body.Content = f; return; }
        body.Content = X.Empty("Gathering information…"); U.Async(() => Read(p), pairs => { text[p] = pairs; seen[p] = Page_(p, pairs); if (cur == p) body.Content = seen[p]; }, e => { if (cur == p) body.Content = X.Empty("This can't be read: " + e.Message); });
    }
    // Pairs of label and value; a label starting with "#" begins the next thing.
    static List<List<string>> Groups(string[] pairs) { var all = new List<List<string>>(); for (int i = 0; i + 1 < pairs.Length; i += 2) { if (pairs[i] == "#" || all.Count == 0) all.Add(new List<string>()); if (pairs[i] != "#") { all[all.Count - 1].Add(pairs[i]); all[all.Count - 1].Add(pairs[i + 1]); } } return all.Where(g => g.Count > 0).ToList(); }
    static FrameworkElement Facts(string head, List<string> g)
    {
        var s = new StackPanel { Margin = new Thickness(18, 14, 18, 18) }; var h = U.T(head + ":", 13, true); h.Margin = new Thickness(0, 0, 0, 12); s.Children.Add(h); for (int i = 0; i + 1 < g.Count; i += 2) { if (g[i + 1] == "") continue; var d = new DockPanel { Margin = new Thickness(26, 0, 0, 3) }; var l = U.T(g[i] + ":", 12.5); l.Width = 210; l.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(l); d.Children.Add(U.T(g[i + 1], 12.5, false, "Text", true)); s.Children.Add(d); } return X.Scroll(s);
    }
    static FrameworkElement Page_(string p, string[] pairs)
    {
        var gs = Groups(pairs); if (gs.Count < 2) return Facts(p == "Software" ? "System Software Overview" : p, gs.Count == 0 ? new List<string> { "Nothing found", "—" } : gs[0]); var names = new List<string>(); for (int i = 0; i < gs[0].Count && names.Count < 3; i += 2) names.Add(gs[0][i]); var t = new Table(false, "", names.Select((n, i) => n + (i == 0 ? ":*" : ":170")).ToArray()); Func<List<string>, string, string> val = (g, n) => { int i = g.IndexOf(n); return i < 0 || i % 2 == 1 ? "" : g[i + 1]; }; int by = 0; bool up = true; var low = new ContentControl(); Action fill = () => { var q = up ? gs.OrderBy(g => val(g, names[by]), StringComparer.CurrentCultureIgnoreCase) : gs.OrderByDescending(g => val(g, names[by]), StringComparer.CurrentCultureIgnoreCase); t.Show(q.Select(g => new Row { Tag = g, C = names.Select(n => val(g, n)).ToArray() }).ToList()); t.Mark(by, up); t.List.SelectedIndex = 0; };
        t.Pick = r => { var g = (List<string>)r.Tag; low.Content = Facts(g[1] == "" ? p : g[1], g); }; t.Sort = i => { if (by == i) up = !up; else { by = i; up = true; } fill(); }; fill(); var o = new Grid(); o.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5, GridUnitType.Star) }); o.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4, GridUnitType.Star) }); o.Children.Add(t); var lb = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = low }, Border.BorderBrushProperty, "Line"); Grid.SetRow(lb, 1); o.Children.Add(lb); return o;
    }
    static string Gb(string bytes) { return Win.Size(X.Num(bytes)); }
    public static string[] Read(string p)
    {
        var o = new List<string>(); Action<string, string> add = (a, b) => { o.Add(a); o.Add(b); }; Func<string, List<Dictionary<string, string>>> q = s => X.Wmi(s);
        switch (p)
        {
            case "Hardware Overview":
                {
                    var cs = q("SELECT Manufacturer, Model, SystemType, TotalPhysicalMemory FROM Win32_ComputerSystem").FirstOrDefault(); var cpu = q("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor").FirstOrDefault();
                    var bios = q("SELECT SerialNumber, SMBIOSBIOSVersion FROM Win32_BIOS").FirstOrDefault(); var bb = q("SELECT Product, Manufacturer FROM Win32_BaseBoard").FirstOrDefault();
                    add("Model Name", X.Get(cs, "Manufacturer") + " " + X.Get(cs, "Model")); add("Chip", X.Get(cpu, "Name")); add("Total Number of Cores", X.Get(cpu, "NumberOfCores") + " (" + X.Get(cpu, "NumberOfLogicalProcessors") + " threads)");
                    add("Memory", Gb(X.Get(cs, "TotalPhysicalMemory"))); add("System Type", X.Get(cs, "SystemType")); add("Board", X.Get(bb, "Manufacturer") + " " + X.Get(bb, "Product")); add("Firmware Version", X.Get(bios, "SMBIOSBIOSVersion")); add("Serial Number", X.Get(bios, "SerialNumber")); add("Computer Name", Environment.MachineName); break;
                }
            case "Processor":
                foreach (var c in q("SELECT Name, Manufacturer, MaxClockSpeed, NumberOfCores, NumberOfLogicalProcessors, L2CacheSize, L3CacheSize, VirtualizationFirmwareEnabled FROM Win32_Processor"))
                { add("#", ""); add("Name", X.Get(c, "Name")); add("Manufacturer", X.Get(c, "Manufacturer")); add("Speed", (X.Num(X.Get(c, "MaxClockSpeed")) / 1000).ToString("0.00") + " GHz"); add("Cores", X.Get(c, "NumberOfCores")); add("Threads", X.Get(c, "NumberOfLogicalProcessors")); add("L2 Cache", X.Get(c, "L2CacheSize") + " KB"); add("L3 Cache", X.Get(c, "L3CacheSize") + " KB"); add("Virtualization", X.Get(c, "VirtualizationFirmwareEnabled") == "True" ? "On" : "Off"); }
                break;
            case "Memory":
                foreach (var m in q("SELECT BankLabel, DeviceLocator, Capacity, Speed, Manufacturer, PartNumber, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                { add("#", ""); add("Slot", (X.Get(m, "BankLabel") + " " + X.Get(m, "DeviceLocator")).Trim()); add("Size", Gb(X.Get(m, "Capacity"))); add("Speed", X.Get(m, "Speed") + " MT/s"); add("Manufacturer", X.Get(m, "Manufacturer")); add("Part Number", X.Get(m, "PartNumber")); }
                break;
            case "NVMExpress / SATA":
                foreach (var d in q("SELECT Model, Size, InterfaceType, MediaType, SerialNumber, Partitions FROM Win32_DiskDrive")) { add("#", ""); add("Drive", X.Get(d, "Model")); add("Capacity", Gb(X.Get(d, "Size"))); add("Interface", X.Get(d, "InterfaceType")); add("Media", X.Get(d, "MediaType")); add("Partitions", X.Get(d, "Partitions")); }
                break;
            case "Volumes":
            case "Storage":
                foreach (var v in System.IO.DriveInfo.GetDrives().Where(v => v.IsReady)) { add("#", ""); add("Volume", v.Name + " " + v.VolumeLabel); add("File System", v.DriveFormat); add("Capacity", Win.Size(v.TotalSize)); add("Available", Win.Size(v.AvailableFreeSpace)); }
                break;
            case "Graphics/Displays":
                foreach (var g in q("SELECT Name, AdapterRAM, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
                { add("#", ""); add("Chipset Model", X.Get(g, "Name")); add("Memory", Gb(X.Get(g, "AdapterRAM"))); add("Driver", X.Get(g, "DriverVersion")); add("Resolution", X.Get(g, "CurrentHorizontalResolution") == "" ? "" : X.Get(g, "CurrentHorizontalResolution") + " × " + X.Get(g, "CurrentVerticalResolution") + " @ " + X.Get(g, "CurrentRefreshRate") + " Hz"); }
                break;
            case "Ethernet":
            case "Wi-Fi":
            case "Locations":
                foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback && (p == "Locations" || p == "Wi-Fi" == (n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211))))
                {
                    add("#", ""); add("Name", n.Name); add("Type", n.NetworkInterfaceType.ToString()); add("Status", n.OperationalStatus.ToString()); add("Hardware (MAC) Address", string.Join(":", n.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))));
                    add("IP Address", string.Join(", ", n.GetIPProperties().UnicastAddresses.Select(u => u.Address.ToString()))); add("Speed", n.Speed > 0 ? (n.Speed / 1e6).ToString("0") + " Mb/s" : "");
                }
                break;
            case "Audio": foreach (var s in q("SELECT Name, Manufacturer, Status FROM Win32_SoundDevice")) { add("#", ""); add("Device", X.Get(s, "Name")); add("Manufacturer", X.Get(s, "Manufacturer")); add("Status", X.Get(s, "Status")); } break;
            case "USB": foreach (var s in q("SELECT Name, Manufacturer, Status FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%'")) { add("#", ""); add("Device", X.Get(s, "Name")); add("Manufacturer", X.Get(s, "Manufacturer")); add("Status", X.Get(s, "Status")); } break;
            case "Power":
                {
                    var b = q("SELECT Name, EstimatedChargeRemaining, BatteryStatus, DesignCapacity, FullChargeCapacity FROM Win32_Battery").FirstOrDefault(); if (b == null) { add("Battery", "No battery installed"); break; }
                    var full = X.Wmi("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", @"root\wmi").FirstOrDefault(); var design = X.Wmi("SELECT DesignedCapacity FROM BatteryStaticData", @"root\wmi").FirstOrDefault();
                    add("Name", X.Get(b, "Name")); add("Charge Remaining", X.Get(b, "EstimatedChargeRemaining") + "%"); add("Charging", X.Get(b, "BatteryStatus") == "2" ? "Yes (on power)" : "No");
                    double f = X.Num(X.Get(full, "FullChargedCapacity")), d = X.Num(X.Get(design, "DesignedCapacity")); add("Full Charge Capacity", f > 0 ? f.ToString("0") + " mWh" : ""); add("Design Capacity", d > 0 ? d.ToString("0") + " mWh" : ""); add("Condition", f > 0 && d > 0 ? (f / d * 100).ToString("0") + "% of new" + (f / d < .8 ? " (Service Recommended)" : " (Normal)") : ""); break;
                }
            case "Software":
                {
                    var os = q("SELECT Caption, Version, BuildNumber, InstallDate, LastBootUpTime, OSArchitecture FROM Win32_OperatingSystem").FirstOrDefault();
                    Func<string, string> dt = s => s.Length >= 14 ? s.Substring(0, 4) + "-" + s.Substring(4, 2) + "-" + s.Substring(6, 2) + " " + s.Substring(8, 2) + ":" + s.Substring(10, 2) : s;
                    add("System Version", X.Get(os, "Caption") + " (" + X.Get(os, "Version") + ")"); add("Architecture", X.Get(os, "OSArchitecture")); add("Installed", dt(X.Get(os, "InstallDate"))); add("Last Start", dt(X.Get(os, "LastBootUpTime")));
                    add("Time Since Boot", TimeSpan.FromMilliseconds(Environment.TickCount & int.MaxValue).ToString(@"d\d\ h\h\ m\m")); add("Computer Name", Environment.MachineName); add("User Name", Environment.UserName); break;
                }
            case "Bluetooth": foreach (var d in Bt.List()) { add("#", ""); add("Name", d.Name); add("Connected", d.Connected ? "Yes" : "No"); add("Address", string.Join(":", BitConverter.GetBytes(d.Addr).Take(6).Reverse().Select(x => x.ToString("X2")))); } break;
            case "Camera": foreach (var s in q("SELECT Name, Manufacturer, Status FROM Win32_PnPEntity WHERE PNPClass = 'Camera' OR PNPClass = 'Image'")) { add("#", ""); add("Name", X.Get(s, "Name")); add("Manufacturer", X.Get(s, "Manufacturer")); add("Status", X.Get(s, "Status")); } break;
            case "PCI": foreach (var s in q("SELECT Name, Manufacturer, PNPClass, Status FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'PCI%'")) { add("#", ""); add("Name", X.Get(s, "Name")); add("Type", X.Get(s, "PNPClass")); add("Manufacturer", X.Get(s, "Manufacturer")); add("Status", X.Get(s, "Status")); } break;
            case "Firewall": foreach (var f in new[] { "DomainProfile=Work", "StandardProfile=Private", "PublicProfile=Public" }) { var w = f.Split('='); add("#", ""); add("Network", w[1]); add("Firewall", Reg.Int(@"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\" + w[0], "EnableFirewall", 1) != 0 ? "On" : "Off"); } break;
            case "Accessibility": add("Text Size", Reg.Int(@"HKCU\Software\Microsoft\Accessibility", "TextScaleFactor", 100) + "%"); add("Contrast Theme", SystemParameters.HighContrast ? "On" : "Off"); add("Animations", SystemParameters.ClientAreaAnimation ? "On" : "Off"); add("Cursor Size", Reg.Int(@"HKCU\Software\Microsoft\Accessibility", "CursorSize", 1).ToString()); break;
            case "Applications":
                foreach (var root in new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall" }) using (var k = (root[2] == 'L' ? Microsoft.Win32.Registry.LocalMachine : Microsoft.Win32.Registry.CurrentUser).OpenSubKey(root.Substring(5))) if (k != null) foreach (var n in k.GetSubKeyNames()) using (var x = k.OpenSubKey(n))
                { if (x == null) continue; var name = x.GetValue("DisplayName") as string; if (string.IsNullOrEmpty(name) || Convert.ToString(x.GetValue("SystemComponent")) == "1") continue; add("#", ""); add("Application Name", name); add("Version", Convert.ToString(x.GetValue("DisplayVersion"))); add("Obtained from", Convert.ToString(x.GetValue("Publisher"))); add("Installed", Convert.ToString(x.GetValue("InstallDate"))); add("Location", Convert.ToString(x.GetValue("InstallLocation"))); }
                break;
            case "Extensions": foreach (var s in q("SELECT DisplayName, State, StartMode, PathName, Name FROM Win32_SystemDriver")) { add("#", ""); add("Extension Name", X.Get(s, "DisplayName")); add("State", X.Get(s, "State")); add("Starts", X.Get(s, "StartMode")); add("Short Name", X.Get(s, "Name")); add("Location", X.Get(s, "PathName")); } break;
            case "Fonts": using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts")) if (k != null) foreach (var n in k.GetValueNames().OrderBy(n => n)) { add("#", ""); add("Font Name", n.Contains(" (") ? n.Substring(0, n.IndexOf(" (")) : n); add("File", Convert.ToString(k.GetValue(n))); } break;
            case "Installations": foreach (var s in q("SELECT HotFixID, Description, InstalledOn FROM Win32_QuickFixEngineering")) { add("#", ""); add("Software Name", X.Get(s, "HotFixID")); add("Kind", X.Get(s, "Description")); add("Install Date", X.Get(s, "InstalledOn")); } break;
            case "Language & Region": { var c = System.Globalization.CultureInfo.CurrentCulture; add("Region", new System.Globalization.RegionInfo(c.Name).EnglishName); add("Format", c.EnglishName); add("Display Language", System.Globalization.CultureInfo.InstalledUICulture.EnglishName); add("Time Zone", TimeZoneInfo.Local.DisplayName); add("Currency", new System.Globalization.RegionInfo(c.Name).ISOCurrencySymbol); add("Keyboards", string.Join(", ", System.Windows.Forms.InputLanguage.InstalledInputLanguages.Cast<System.Windows.Forms.InputLanguage>().Select(l => l.LayoutName).Distinct())); break; }
            case "Printer Software": foreach (var s in q("SELECT Name, SupportedPlatform, InfName FROM Win32_PrinterDriver")) { add("#", ""); add("Driver", X.Get(s, "Name").Split(',')[0]); add("Platform", X.Get(s, "SupportedPlatform")); add("File", X.Get(s, "InfName")); } break;
            case "Startup Items": foreach (var s in q("SELECT Caption, Command, Location FROM Win32_StartupCommand")) { add("#", ""); add("Name", X.Get(s, "Caption")); add("Command", X.Get(s, "Command")); add("Where", X.Get(s, "Location")); } break;
            case "Printers": foreach (var s in q("SELECT Name, DriverName, Default, PortName FROM Win32_Printer")) { add("#", ""); add("Name", X.Get(s, "Name") + (X.Get(s, "Default") == "True" ? " (Default)" : "")); add("Driver", X.Get(s, "DriverName")); add("Port", X.Get(s, "PortName")); } break;
        }
        if (o.Count == 0) { o.Add("Nothing found"); o.Add("—"); }
        return o.ToArray();
    }
    static string Plain_(string p, string[] t) { var b = new System.Text.StringBuilder(p + ":\r\n"); for (int i = 0; i + 1 < t.Length; i += 2) if (t[i] == "#") b.Append("\r\n"); else if (t[i + 1] != "") b.Append("  " + t[i] + ": " + t[i + 1] + "\r\n"); return b.ToString(); }
    void Copy() { string[] t; if (cur == null || !text.TryGetValue(cur, out t)) return; try { Clipboard.SetText(Plain_(cur, t)); } catch (Exception e) { Tell("This can't be copied", e.Message); } }
    void SaveAll()
    {
        var d = new Microsoft.Win32.SaveFileDialog { FileName = "System Information.txt", Filter = "Text|*.txt" }; if (d.ShowDialog(this) != true) return; title.Text = "Saving…"; U.Async(() => { var b = new System.Text.StringBuilder(); foreach (var t in Tree) { var p = t.Split('|').Last(); try { b.Append(Plain_(p, Read(p)) + "\r\n"); } catch (Exception e) { b.Append(p + ": " + e.Message + "\r\n\r\n"); } } System.IO.File.WriteAllText(d.FileName, b.ToString(), System.Text.Encoding.UTF8); return 0; }, x => See(cur), e => { See(cur); Tell("The report can't be saved", e.Message); });
    }

    public void Check(string dir)
    {
        foreach (var t in Tree) { var p = t.Split('|').Last(); var r = Read(p); K.Must(r.Length >= 2 && r.Length % 2 == 0, "section " + p); K.Must(Page_(p, r) != null, "page " + p); }
        K.Must(Read("Hardware Overview")[3] != "", "chip"); K.Must(Groups(new[] { "#", "", "a", "1", "#", "", "a", "2" }).Count == 2, "groups"); App.Shot(dir + "/sysinfo.png"); cur = null; side.SelectedItem = side.Items.OfType<ListBoxItem>().First(i => (string)i.Tag == "Fonts"); App.Shot(dir + "/sysinfo-table.png");
    }
}
