// Image Capture: cameras, phones and scanners Windows knows (WIA) and memory cards; what you import goes to a folder you choose.
using System;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Image Capture")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Image Capture", x => { var w = new CaptureWin(); App.Win = w; return w; }, dir => ((CaptureWin)App.Win).Check(dir)); }
}

class Dev { public string Id, Name, Kind; }   // Kind: Scanner, Camera (through WIA) or Card (a drive; Id is its folder).
class Shot { public string Name, Kind, Where; public DateTime? Made; public long Size; public int[] Way; public ImageSource Small; }   // Where: a file on a card. Way: the place inside a WIA device.

class CaptureWin : MacWin
{
    const string RegKey = @"HKCU\Software\MacamMac"; static readonly string[] Pages = { "A4", "US Letter", "A5", "Photo 4 × 6 in", "Whole Glass" }, Kinds = { "Black & White", "Color", "Text" }, Formats = { "JPEG", "PNG", "TIFF" }; static readonly int[] Dots = { 75, 100, 150, 200, 300, 600 };
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl body = new ContentControl(), foot = new ContentControl(); readonly TextBlock title = U.T("Image Capture", 14, true), sub = U.T("", 11, false, "Text2"); readonly Grid lead = new Grid { Margin = new Thickness(16, 9, 14, 7), Height = 36 }; List<Dev> devs = new List<Dev>(); Dev cur; List<Shot> shots = new List<Shot>(); readonly HashSet<Shot> picked = new HashSet<Shot>(); string to; bool grid, busy, remove; int kind = 1, dots = 4, page, format, sort, zoom = 110; BitmapSource scan; Rect part = Rect.Empty;

    public CaptureWin() : base("Image Capture", "imagecapture.png", 940, 620, 220)
    {
        App.Win = this; MinWidth = 760; MinHeight = 460; to = Reg.Str(RegKey, "captureFolder", Files.Folder(Environment.SpecialFolder.MyPictures)); if (App.Testing) to = Store.Dir; else if (!Directory.Exists(to)) to = Files.Folder(Environment.SpecialFolder.MyPictures); var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var tt = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }; tt.Children.Add(title); tt.Children.Add(sub); lead.Children.Add(tt); Button more = null; more = Tool(0xE712, "More", () => K.Drop(more, K.Menu(K.Item("Look for Devices", Find, "Ctrl+R"), K.Item("Delete After Import", () => remove = !remove, null, remove), new Separator(), K.Item("Add a Printer or Scanner…", () => U.Open("ms-settings:printers"))))); var bs = Caps(Tool(0xE72C, "Look for devices (Ctrl+R)", Find, 13), more); bs.HorizontalAlignment = HorizontalAlignment.Right; lead.Children.Add(bs); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead); DockPanel.SetDock(foot, System.Windows.Controls.Dock.Bottom); RightSide.Children.Add(foot); RightSide.Children.Add(body);
        LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag is Dev && i.Tag != cur) { cur = (Dev)i.Tag; Open_(); } }; PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R) { Find(); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.A && cur != null && cur.Kind != "Scanner") { foreach (var x in shots) picked.Add(x); See(); e.Handled = true; } };
        See(); if (!App.Testing) { Find(); SourceInitialized += (s, e) => System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle).AddHook(Hook); }
    }
    // Windows says when something is plugged in or taken out.
    System.Windows.Threading.DispatcherTimer soon; IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == 0x219 && !busy) { if (soon == null) { soon = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; soon.Tick += (s, e) => { soon.Stop(); Find(); }; } soon.Stop(); soon.Start(); } return IntPtr.Zero; }
    // WIA's automation layer (wiaaut.dll) comes with Windows.
    static dynamic Make(string id) { var t = Type.GetTypeFromProgID(id); if (t == null) throw new InvalidOperationException("Windows Image Acquisition is not available."); return Activator.CreateInstance(t); }
    static dynamic Link(string id) { dynamic dm = Make("WIA.DeviceManager"); foreach (dynamic d in dm.DeviceInfos) if (d.DeviceID == id) return d.Connect(); throw new InvalidOperationException("The device is not connected any more."); }
    static List<Dev> List()
    {
        var o = new List<Dev>(); try { dynamic dm = Make("WIA.DeviceManager"); foreach (dynamic d in dm.DeviceInfos) { int t = d.Type; if (t == 3) continue; string n = "Device"; try { n = d.Properties["Name"].get_Value(); } catch (Exception) { } o.Add(new Dev { Id = d.DeviceID, Name = n, Kind = t == 1 ? "Scanner" : "Camera" }); } } catch (System.Runtime.InteropServices.COMException) { }   // The service is off: cards still work.
        foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Removable && d.IsReady) o.Add(new Dev { Id = d.Name, Name = d.VolumeLabel == "" ? "Memory Card (" + d.Name.TrimEnd('\\') + ")" : d.VolumeLabel, Kind = "Card" }); } catch (IOException) { } return o;
    }
    void Find()
    {
        if (busy) return; U.Async(List, d =>
        {
            devs = d; var keep = cur == null ? null : cur.Id; side.Items.Clear(); foreach (var k in new[] { "Devices", "Scanners" }) { var ds = d.Where(x => x.Kind == "Scanner" == (k == "Scanners")).ToList(); if (ds.Count == 0) continue; side.Items.Add(SideHead(k)); foreach (var x in ds) side.Items.Add(SideRow(x.Kind == "Scanner" ? 0xE8FE : x.Kind == "Card" ? 0xE7F1 : 0xE8EA, x.Name, x)); }
            var all = side.Items.OfType<ListBoxItem>().Where(i => i.Tag is Dev).ToList(); var f = all.FirstOrDefault(i => ((Dev)i.Tag).Id == keep) ?? all.FirstOrDefault(); if (f == null) { cur = null; shots.Clear(); See(); } else { if (((Dev)f.Tag).Id == keep) cur = (Dev)f.Tag; side.SelectedItem = f; }
        }, e => { body.Content = X.Empty("Devices can't be listed: " + e.Message); });
    }
    void Open_()
    {
        shots = new List<Shot>(); picked.Clear(); scan = null; part = Rect.Empty; See(); if (cur.Kind == "Scanner") return; busy = true; var d = cur; body.Content = X.Empty("Reading " + d.Name + "…"); U.Async(() => d.Kind == "Card" ? Card(d.Id) : Camera(d.Id), l => { busy = false; if (cur != d) return; shots = l; See(); }, e => { busy = false; if (cur == d) body.Content = X.Empty(d.Name + " can't be read: " + e.Message + "\nUnlock the phone or camera and allow access to its photos."); });
    }
    static List<Shot> Card(string root) { return Files.Find(root, Files.Images.Concat(Files.Video).ToArray(), true).Select(f => { var i = new FileInfo(f); return new Shot { Where = f, Name = i.Name, Kind = i.Extension.TrimStart('.').ToUpperInvariant(), Made = i.LastWriteTime, Size = i.Length }; }).ToList(); }
    static List<Shot> Camera(string id)
    {
        var o = new List<Shot>(); Action<dynamic, List<int>> go = null; go = (items, way) => { int n = 0; foreach (dynamic it in items) { n++; var w = new List<int>(way) { n }; int c = 0; try { c = it.Items.Count; } catch (Exception) { } if (c > 0) { go(it.Items, w); continue; } var s = new Shot { Way = w.ToArray(), Name = "Item " + n, Kind = "" }; foreach (dynamic p in it.Properties) try { string k = p.Name; if (k == "Item Name") s.Name = p.get_Value(); else if (k == "Filename extension") s.Kind = ((string)p.get_Value()).ToUpperInvariant(); else if (k == "Item Size") s.Size = p.get_Value(); else if (k == "Item Time Stamp") s.Made = p.get_Value().Date; } catch (Exception) { } if (s.Kind != "" && !s.Name.Contains(".")) s.Name += "." + s.Kind; o.Add(s); } }; go(Link(id).Items, new List<int>()); return o;
    }
    static dynamic Reach(dynamic dev, int[] way) { dynamic items = dev.Items, it = null; foreach (var n in way) { it = items[n]; items = it.Items; } return it; }

    void See()
    {
        title.Text = cur == null ? "Image Capture" : cur.Name; sub.Text = cur == null ? "" : cur.Kind == "Scanner" ? "Scanner" : shots.Count + (shots.Count == 1 ? " item" : " items") + (picked.Count > 0 ? ", " + picked.Count + " selected" : ""); foot.Content = null; if (cur == null) { body.Content = X.Empty("No camera or scanner connected\nConnect a phone, camera, memory card or scanner and it appears here."); return; } if (cur.Kind == "Scanner") { Scanner(); return; }
        if (shots.Count == 0 && !busy) body.Content = X.Empty("No items"); else if (grid) Tiles(); else Rows(); var d = new DockPanel { Margin = new Thickness(14, 8, 14, 10), LastChildFill = false }; var v = Caps(Tool(0xE8FD, "Show items as a list", () => { grid = false; See(); }, 12), Tool(0xF0E2, "Show items as icons", () => { grid = true; See(); }, 12)); d.Children.Add(v); if (grid) { var z = U.Range(70, 200, zoom, x => { zoom = (int)x; foreach (var t in tiles) { t.Width = t.Height = zoom; } }, true, 90); z.Margin = new Thickness(12, 0, 0, 0); System.Windows.Automation.AutomationProperties.SetName(z, "Size"); d.Children.Add(z); } else if (picked.Count > 0 && cur.Kind == "Card") { var del = Tool(0xE74D, "Delete the selected items", Delete, 12); del.Margin = new Thickness(6, 0, 0, 0); d.Children.Add(del); }
        var im = U.Btn("Import All", () => Import(shots.ToList()), true); im.IsEnabled = shots.Count > 0 && !busy; var one = U.Btn("Import", () => Import(shots.Where(picked.Contains).ToList())); one.IsEnabled = picked.Count > 0 && !busy; one.Margin = new Thickness(8, 0, 8, 0); foreach (var b in new FrameworkElement[] { im, one, Into() }) { DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); d.Children.Add(b); } foot.Content = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = d }, Border.BorderBrushProperty, "Line");
    }
    FrameworkElement Into()
    {
        var fs = new List<string> { Files.Folder(Environment.SpecialFolder.MyPictures), Files.Folder(Environment.SpecialFolder.DesktopDirectory), Files.Folder(Environment.SpecialFolder.MyDocuments) }; if (!fs.Contains(to)) fs.Insert(0, to); var p = new StackPanel { Orientation = Orientation.Horizontal }; var l = U.T("Import To:", 12.5); l.Margin = new Thickness(0, 0, 6, 0); p.Children.Add(l); p.Children.Add(U.Pop(fs.Select(f => Path.GetFileName(f.TrimEnd('\\'))).Concat(new[] { "Other…" }), fs.IndexOf(to), i => { if (i < fs.Count) to = fs[i]; else using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = to }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) to = d.SelectedPath; if (!App.Testing) Reg.Set(RegKey, "captureFolder", to); Dispatcher.BeginInvoke((Action)See); })); return p;
    }
    void Rows()
    {
        var t = new Table(false, "", "Name:*", "Kind:70", "Date:150", "File Size:-90"); t.List.SelectionMode = SelectionMode.Extended; Func<Shot, IComparable>[] by = { x => x.Name, x => x.Kind, x => x.Made ?? DateTime.MinValue, x => x.Size }; int c = Math.Abs(sort) % 10; bool up = sort >= 0; var some = up ? shots.OrderBy(by[c]) : shots.OrderByDescending(by[c]); t.Show(some.Select(x => new Row { Tag = x, C = new[] { x.Name, x.Kind, x.Made == null ? "" : x.Made.Value.ToString("d MMM yyyy, HH:mm", K.En), x.Size == 0 ? "" : Win.Size(x.Size) } }).ToList()); t.Mark(c, up); t.Sort = i => { sort = c == i && up ? -(i + 10) : i; See(); }; foreach (Row r in t.List.Items) if (picked.Contains((Shot)r.Tag)) t.List.SelectedItems.Add(r);
        t.List.SelectionChanged += (s, e) => { bool had = picked.Count > 0; picked.Clear(); foreach (Row r in t.List.SelectedItems) picked.Add((Shot)r.Tag); sub.Text = shots.Count + " items" + (picked.Count > 0 ? ", " + picked.Count + " selected" : ""); if (had != picked.Count > 0) Dispatcher.BeginInvoke((Action)See); }; t.List.MouseDoubleClick += (s, e) => Look(picked.FirstOrDefault()); body.Content = t;
    }
    void Look(Shot x) { if (x != null && x.Where != null) U.Open(Path.Combine(App.Dir, Files.Is(x.Where, Files.Video) ? "QuickTime Player.exe" : "Preview.exe"), "\"" + x.Where + "\""); }
    readonly List<Border> tiles = new List<Border>();
    void Tiles()
    {
        // shortcut: only the newest 500 are drawn as icons, make the panel virtual when cards get bigger than that; the list shows all.
        tiles.Clear(); var w = new WrapPanel { Margin = new Thickness(12) }; foreach (var x in shots.Take(500))
        {
            var q = x; var pic = new Border { CornerRadius = new CornerRadius(5), Width = zoom, Height = zoom, Child = U.Icon(Files.Is("a." + x.Kind, Files.Video) ? 0xE714 : 0xE91B, 26) }; if (x.Small != null) { pic.Child = null; pic.Background = new ImageBrush(x.Small) { Stretch = Stretch.Uniform }; } tiles.Add(pic); var p = new StackPanel(); p.Children.Add(pic); var n = U.T(x.Name, 11); n.HorizontalAlignment = HorizontalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; n.MaxWidth = zoom; n.Margin = new Thickness(0, 5, 0, 0); p.Children.Add(n); var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(7), Background = Brushes.Transparent, Child = p }; if (picked.Contains(x)) { U.Dyn(b, Border.BackgroundProperty, "Track"); } var k = K.Bare(b, x.Name, () => { if (!picked.Remove(q)) picked.Add(q); if (picked.Contains(q)) U.Dyn(b, Border.BackgroundProperty, "Track"); else b.Background = Brushes.Transparent; Foot_(); }); k.MouseDoubleClick += (s, e) => Look(q); w.Children.Add(k);
        }
        body.Content = X.Scroll(w); var need = shots.Take(500).Where(x => x.Small == null && x.Where != null && Files.Is(x.Where, Files.Images)).ToList(); var mine = tiles.ToList(); var all = shots.Take(500).ToList(); System.Threading.ThreadPool.QueueUserWorkItem(o => { foreach (var x in need) { if (!grid) return; try { x.Small = Files.Load(x.Where, 220); } catch (Exception) { continue; } var z = x; Dispatcher.BeginInvoke((Action)(() => { var t = mine[all.IndexOf(z)]; t.Child = null; t.Background = new ImageBrush(z.Small) { Stretch = Stretch.Uniform }; }), System.Windows.Threading.DispatcherPriority.Background); } });
    }
    void Foot_() { sub.Text = shots.Count + " items" + (picked.Count > 0 ? ", " + picked.Count + " selected" : ""); var im = foot.Content as Border; if (im != null) foreach (var x in ((DockPanel)im.Child).Children.OfType<Button>()) if ("Import".Equals(System.Windows.Automation.AutomationProperties.GetName(x)) || "Import".Equals(x.Content)) x.IsEnabled = picked.Count > 0; }
    // Copies to a name of its own; the original stays unless "Delete After Import" is on, and then it goes only after its copy has the same size.
    static int Copy(Dev d, List<Shot> l, string to, bool remove, Action<int> say)
    {
        dynamic dev = d.Kind == "Card" ? null : Link(d.Id); int n = 0; foreach (var x in l) { var f = Files.Fresh(to, Path.GetFileNameWithoutExtension(x.Name), Path.GetExtension(x.Name)); if (x.Where != null) { File.Copy(x.Where, f); if (remove && new FileInfo(f).Length == x.Size) File.Delete(x.Where); } else { dynamic img = Reach(dev, x.Way).Transfer(); if (Path.GetExtension(f) == "") f += "." + img.FileExtension; img.SaveFile(f); } n++; say(n); } return n;
    }
    void Import(List<Shot> l)
    {
        if (l.Count == 0 || busy) return; var d = cur; busy = true; var dst = to; bool del = remove && d.Kind == "Card"; U.Async(() => { Directory.CreateDirectory(dst); return Copy(d, l, dst, del, n => Dispatcher.BeginInvoke((Action)(() => sub.Text = "Importing " + n + " of " + l.Count + "…"))); }, n => { busy = false; if (del) Open_(); else See(); sub.Text = n + (n == 1 ? " item" : " items") + " imported to " + Path.GetFileName(dst.TrimEnd('\\')); }, e => { busy = false; See(); Tell("The import stopped", e.Message); });
    }
    void Delete() { var l = shots.Where(picked.Contains).ToList(); if (l.Count == 0) return; Ask("Delete " + l.Count + (l.Count == 1 ? " item" : " items") + " from " + cur.Name + "?", "A memory card has no Bin, so this can't be undone.", "Delete", () => { try { foreach (var x in l) File.Delete(x.Where); } catch (Exception e) { Tell("Not everything could be deleted", e.Message); } Open_(); }); }

    // ---- Scanner
    void Scanner()
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); var glass = new Grid { Margin = new Thickness(20) }; if (scan == null) { var e = X.Empty("Overview\nPress Overview to see what lies on the glass, or scan straight away."); glass.Children.Add(e); } else { var img = new Image { Source = scan, Stretch = Stretch.Uniform }; glass.Children.Add(img); var cv = new Canvas(); var sel = new System.Windows.Shapes.Rectangle { Stroke = U.B(0x0A84FF), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = U.B(0x0A84FF, 25), Visibility = Visibility.Collapsed }; cv.Children.Add(sel); cv.Background = Brushes.Transparent; cv.Cursor = Cursors.Cross; glass.Children.Add(cv); Point? a = null; Func<Rect> box = () => { double k = Math.Min(cv.ActualWidth / scan.PixelWidth, cv.ActualHeight / scan.PixelHeight), w = scan.PixelWidth * k, h = scan.PixelHeight * k; return new Rect((cv.ActualWidth - w) / 2, (cv.ActualHeight - h) / 2, w, h); }; cv.MouseLeftButtonDown += (s, e) => { a = e.GetPosition(cv); cv.CaptureMouse(); }; cv.MouseMove += (s, e) => { if (a == null) return; var r = new Rect(a.Value, e.GetPosition(cv)); r.Intersect(box()); if (r.IsEmpty) return; Canvas.SetLeft(sel, r.X); Canvas.SetTop(sel, r.Y); sel.Width = r.Width; sel.Height = r.Height; sel.Visibility = Visibility.Visible; var b = box(); part = r.Width < 6 || r.Height < 6 ? Rect.Empty : new Rect((r.X - b.X) / b.Width, (r.Y - b.Y) / b.Height, r.Width / b.Width, r.Height / b.Height); }; cv.MouseLeftButtonUp += (s, e) => { a = null; cv.ReleaseMouseCapture(); if (part.IsEmpty) sel.Visibility = Visibility.Collapsed; }; } g.Children.Add(U.Dyn(new Border { Child = glass }, Border.BackgroundProperty, "Card"));
        var o = new StackPanel { Margin = new Thickness(14, 14, 14, 14) }; Action<string, FrameworkElement> row = (n, e) => { var d = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var l = U.T(n + ":", 12.5); l.Width = 82; d.Children.Add(l); e.HorizontalAlignment = HorizontalAlignment.Left; d.Children.Add(e); o.Children.Add(d); }; row("Kind", U.Pop(Kinds, kind, i => kind = i)); row("Resolution", U.Pop(Dots.Select(x => x + " dpi"), dots, i => dots = i)); row("Size", U.Pop(Pages, page, i => page = i)); row("Format", U.Pop(Formats, format, i => format = i)); var fs = Path.GetFileName(to.TrimEnd('\\')); row("Scan To", U.Btn(fs, () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = to }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { to = d.SelectedPath; Reg.Set(RegKey, "captureFolder", to); See(); } })); var nt = U.T(scan == null ? "" : "Drag over the overview to scan only a part.", 11.5, false, "Text2", true); o.Children.Add(nt); Grid.SetColumn(o, 1); g.Children.Add(o); body.Content = g;
        var ft = new DockPanel { Margin = new Thickness(14, 8, 14, 10), LastChildFill = false }; var go = U.Btn("Scan", () => Scan(false), true); var ov = U.Btn("Overview", () => Scan(true)); ov.Margin = new Thickness(0, 0, 8, 0); go.IsEnabled = ov.IsEnabled = !busy; DockPanel.SetDock(go, System.Windows.Controls.Dock.Right); DockPanel.SetDock(ov, System.Windows.Controls.Dock.Right); ft.Children.Add(go); ft.Children.Add(ov); foot.Content = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = ft }, Border.BorderBrushProperty, "Line");
    }
    // Width and height in inches; nothing for the whole glass.
    public static double[] Inches(int p) { return p == 0 ? new[] { 8.27, 11.69 } : p == 1 ? new[] { 8.5, 11 } : p == 2 ? new[] { 5.83, 8.27 } : p == 3 ? new[] { 4.0, 6 } : null; }
    static void Put(dynamic item, string id, int v) { try { item.Properties[id].set_Value(v); } catch (Exception) { } }   // Not every scanner knows every setting; it then keeps its own.
    static string Read(string id, int kind, int dpi, double[] page, Rect part, string file)
    {
        dynamic it = Link(id).Items[1]; Put(it, "6146", kind == 0 ? 2 : kind == 1 ? 1 : 4); Put(it, "6147", dpi); Put(it, "6148", dpi); if (page != null) { Put(it, "6149", (int)((part.IsEmpty ? 0 : part.X * page[0]) * dpi)); Put(it, "6150", (int)((part.IsEmpty ? 0 : part.Y * page[1]) * dpi)); Put(it, "6151", (int)((part.IsEmpty ? 1 : part.Width) * page[0] * dpi)); Put(it, "6152", (int)((part.IsEmpty ? 1 : part.Height) * page[1] * dpi)); }
        dynamic img = it.Transfer("{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}"); if (File.Exists(file)) File.Delete(file); img.SaveFile(file); return file;   // A plain bitmap: every scanner has to be able to give one.
    }
    void Scan(bool over)
    {
        if (busy) return; busy = true; var d = cur; See(); sub.Text = over ? "Making an overview…" : "Scanning…"; int k = kind, dpi = over ? 75 : Dots[dots], fm = format; var pg = Inches(page); var r = over ? Rect.Empty : part; var dst = to; U.Async(() => { var tmp = Path.Combine(Path.GetTempPath(), "macam-scan-" + Guid.NewGuid().ToString("N") + ".bmp"); try { var b = Files.Load(Read(d.Id, k, dpi, pg, r, tmp)); if (!over) { var f = Files.Fresh(dst, "Scan " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss"), new[] { ".jpg", ".png", ".tif" }[fm]); Files.Save(b, f); return new object[] { b, f }; } return new object[] { b, null }; } finally { if (File.Exists(tmp)) File.Delete(tmp); } }, x => { busy = false; if (cur != d) return; if (over || scan == null) { scan = (BitmapSource)x[0]; part = Rect.Empty; } See(); if (x[1] != null) { sub.Text = "Saved as " + Path.GetFileName((string)x[1]); U.Open(Path.Combine(App.Dir, "Preview.exe"), "\"" + x[1] + "\""); } }, e => { busy = false; See(); Tell("The scan didn't work", e.Message + "\nCheck that the scanner is on and its lid is closed."); });
    }

    public void Check(string dir)
    {
        K.Must(List() != null, "list"); var card = Directory.CreateDirectory(Path.Combine(Store.Dir, "card", "DCIM", "100MACAM")).FullName; for (int k = 0; k < 9; k++) { var px = new byte[80 * 60 * 4]; for (int i = 0; i < px.Length; i += 4) { int x = i / 4 % 80, y = i / 4 / 80; px[i] = (byte)(200 - y * 2 + k * 5); px[i + 1] = (byte)(120 + y + k * 9 % 90); px[i + 2] = (byte)(x * 2 + k * 11); px[i + 3] = 255; } Files.Save(BitmapSource.Create(80, 60, 96, 96, PixelFormats.Bgra32, null, px, 320), Path.Combine(card, "IMG_000" + (k + 1) + ".JPG")); }
        cur = new Dev { Id = Path.Combine(Store.Dir, "card"), Name = "EOS_DIGITAL", Kind = "Card" }; side.Items.Add(SideHead("Devices")); side.Items.Add(SideRow(0xE7F1, cur.Name, cur)); var sc = new Dev { Id = "x", Name = "Canon LiDE 300", Kind = "Scanner" }; side.Items.Add(SideHead("Scanners")); side.Items.Add(SideRow(0xE8FE, sc.Name, sc)); side.SelectedIndex = 1; shots = Card(cur.Id); K.Must(shots.Count == 9, "card"); picked.Add(shots[1]); picked.Add(shots[2]); See(); App.Shot(dir + "/imagecapture.png"); foreach (var x in shots) x.Small = Files.Load(x.Where, 220); grid = true; See(); App.Shot(dir + "/imagecapture-icons.png");
        var o = Directory.CreateDirectory(Path.Combine(Store.Dir, "in")).FullName; K.Must(Copy(cur, shots.Take(2).ToList(), o, false, n => { }) == 2 && Copy(cur, shots.Take(1).ToList(), o, true, n => { }) == 1 && Directory.GetFiles(o).Length == 3 && Directory.GetFiles(card).Length == 8, "import"); grid = false; cur = sc; scan = (BitmapSource)shots[3].Small; side.SelectedIndex = -1; See(); App.Shot(dir + "/imagecapture-scan.png"); Directory.Delete(Store.Dir, true);
    }
}
